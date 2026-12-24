// WasapiAudioInput.cs - the Windows backend for sound coming in from the radio.
//
// It talks to WASAPI, Windows' own sound system, through NAudio's thin wrappers.
// Shared mode is used for receiving: Windows can still play other sounds, and
// nothing gets mixed INTO a recording, so it's safe.
//
// RFpix runs its own capture loop (rather than NAudio's WasapiCapture) for one
// reason: Windows numbers every sample it captures, and only the raw loop can see
// those numbers. When they jump, sound was lost, and GapDetector puts silence of
// the same length in its place so the decoder's timing stays right.
//
// The loop runs on its own high-priority thread and only converts and hands over;
// the decoding happens elsewhere (AudioPump), so this thread is never late.
//
// "This PC's sound" (PcSound.cs): the same loop on a loopback client, a copy of what an output plays (every
// program), or of one program's sound (Windows 11). Those differ in three ways: both channels are mixed (a program's
// sound may be stereo; a radio's is the same on both); Windows' sample numbers aren't used to find gaps (it sends
// nothing at all while nothing plays), PcSoundClock keeping time instead; and a whole output's copy is looked at
// every 10 ms rather than waiting for Windows' signal (which a loopback on an output may not give).
//
// Each start has its own Windows sound client, wake-up signal, gap counter and buffer, used
// only by its own loop thread, and that thread closes them when it finishes. (Closing them from
// Stop could free them while the loop was still using them; and a quick Stop and Start could
// leave the old loop running with the new start's.) Stop waits up to a second for the loop.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace RFpix.Audio.Wasapi;

[SupportedOSPlatform("windows")]
public sealed class WasapiAudioInput : IAudioInput
{
    private const int BufferMilliseconds = 200;   // Windows holds this much for us if we're late
    private const int PcSoundBufferMilliseconds = 500;   // a whole output's copy, looked at every 10 ms

    private readonly MMDeviceEnumerator _enumerator = new();

    /// <summary>One start: everything its loop thread uses, and closes when it finishes.</summary>
    private sealed class Session(AudioClient client, EventWaitHandle ready, GapDetector gaps)
    {
        public readonly AudioClient Client = client;
        public readonly EventWaitHandle Ready = ready;
        public readonly GapDetector Gaps = gaps;
        public volatile bool Running = true;
        /// <summary>This PC's sound (a loopback), not a sound input.</summary>
        public bool PcSound;
        /// <summary>Looked at every 10 ms instead of waiting for Windows' signal.</summary>
        public bool Polled;
    }

    private Session? _session;
    private Thread? _thread;
    private GapDetector? _gaps;   // the latest start's, for Gaps (still counted after Stop)

    public bool IsRunning => _session is { Running: true };
    public string FormatDescription { get; private set; } = "";
    public int Gaps => _gaps?.Gaps ?? 0;

    public event EventHandler<AudioSamplesEventArgs>? SamplesAvailable;
    public event EventHandler<string>? Failed;

    public IReadOnlyList<AudioDeviceInfo> GetDevices()
    {
        var devices = new List<AudioDeviceInfo>();
        foreach (var device in _enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
        {
            devices.Add(new AudioDeviceInfo(device.ID, device.FriendlyName));
        }
        // This PC's sound: each output, then (Windows 11) each program with sound open.
        try
        {
            foreach (var output in _enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                devices.Add(new AudioDeviceInfo(PcSound.DeviceId(output.ID), PcSound.NamePrefix + output.FriendlyName));
            if (PcSound.CanHearOneProgram(Environment.OSVersion.Version))
                foreach (var (name, title, _) in Programs())
                    devices.Add(new AudioDeviceInfo(PcSound.ProgramId(name), PcSound.NamePrefix + title));
        }
        catch (Exception) { /* the outputs couldn't be listed: the sound inputs still are */ }
        return devices;
    }

    /// <summary>The programs with sound open on any output (not RFpix itself, or Windows' own sounds): process name,
    /// name for the list, and the process playing (the one whose sound is heard: for a browser, its sound helper).</summary>
    private List<(string Name, string Title, int ProcessId)> Programs()
    {
        var found = new Dictionary<string, (string Name, string Title, int ProcessId, bool Active)>(StringComparer.OrdinalIgnoreCase);
        int self = Environment.ProcessId;
        foreach (var output in _enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            try
            {
                var manager = output.AudioSessionManager;
                manager.RefreshSessions();
                var sessions = manager.Sessions;
                for (int i = 0; i < sessions.Count; i++)
                {
                    var session = sessions[i];
                    if (session.IsSystemSoundsSession) continue;
                    int pid = (int)session.GetProcessID;
                    if (pid == 0 || pid == self) continue;
                    string name, description = "";
                    try
                    {
                        using var process = System.Diagnostics.Process.GetProcessById(pid);
                        name = process.ProcessName;
                        try { description = process.MainModule?.FileVersionInfo.FileDescription ?? ""; } catch (Exception) { }
                    }
                    catch (Exception) { continue; }   // it has just closed
                    bool active = session.State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateActive;
                    // One entry for each program; the one playing now is the one listened to.
                    if (!found.TryGetValue(name, out var had) || active && !had.Active)
                        found[name] = (name, PcSound.ProgramName(name, description), pid, active);
                }
            }
            catch (Exception) { /* that output's sessions couldn't be read */ }
        }
        return found.Values.OrderBy(p => p.Title, StringComparer.OrdinalIgnoreCase).Select(p => (p.Name, p.Title, p.ProcessId)).ToList();
    }

    public void Start(string deviceId)
    {
        // One program's sound: Windows hands its sound client over on one of its own (MTA) threads, and that client
        // can't be passed to the app's window (STA) thread: used there, it fails with "Specified cast is not valid"
        // (0x80004002). So it's set up on a pool thread (MTA); the loop's own thread is MTA too.
        if (PcSound.ProgramOf(deviceId) is not null && Thread.CurrentThread.GetApartmentState() != ApartmentState.MTA)
            Task.Run(() => StartHere(deviceId)).GetAwaiter().GetResult();
        else
            StartHere(deviceId);
    }

    private void StartHere(string deviceId)
    {
        Stop();
        AudioClient? client = null;
        EventWaitHandle? ready = null;
        try
        {
            WaveFormat format;
            bool polled = false;
            if (PcSound.OutputOf(deviceId) is { } outputId)
            {
                // A copy of everything an output plays: its own format, looked at every 10 ms (a longer buffer, so
                // nothing's lost if a look is late).
                client = _enumerator.GetDevice(outputId).AudioClient;
                format = client.MixFormat;
                client.Initialize(AudioClientShareMode.Shared, AudioClientStreamFlags.Loopback,
                                  PcSoundBufferMilliseconds * 10_000L, 0, format, Guid.Empty);
                ready = new EventWaitHandle(false, EventResetMode.AutoReset);   // never signaled: the loop looks every 10 ms
                polled = true;
            }
            else if (PcSound.ProgramOf(deviceId) is { } program)
            {
                // One program's sound (Windows 11): Windows converts it to the format asked for.
                var playing = Programs().FirstOrDefault(p => string.Equals(p.Name, program, StringComparison.OrdinalIgnoreCase));
                if (playing.Name is null)
                    throw new AudioException($"{program} isn't playing sound on this PC now. Start it playing, then click Start listening again.");
                client = ProcessLoopback.Activate(playing.ProcessId);
                format = new WaveFormat(48000, 16, 2);
                client.Initialize(AudioClientShareMode.Shared,
                                  AudioClientStreamFlags.Loopback | AudioClientStreamFlags.EventCallback | AudioClientStreamFlags.AutoConvertPcm,
                                  BufferMilliseconds * 10_000L, 0, format, Guid.Empty);
                ready = new EventWaitHandle(false, EventResetMode.AutoReset);
                client.SetEventHandle(ready.SafeWaitHandle.DangerousGetHandle());
            }
            else
            {
                var device = _enumerator.GetDevice(deviceId);
                client = device.AudioClient;
                format = client.MixFormat;   // Windows' own format for this device: no conversion inside Windows

                // Event-driven: Windows signals us whenever a chunk is ready (in shared mode the
                // period must be 0, meaning Windows' own, 10 ms).
                client.Initialize(AudioClientShareMode.Shared, AudioClientStreamFlags.EventCallback,
                                  BufferMilliseconds * 10_000L, 0, format, Guid.Empty);
                ready = new EventWaitHandle(false, EventResetMode.AutoReset);
                client.SetEventHandle(ready.SafeWaitHandle.DangerousGetHandle());
            }

            var session = new Session(client, ready, new GapDetector(format.SampleRate)) { PcSound = PcSound.Is(deviceId), Polled = polled };
            client.Start();
            FormatDescription = $"{format.SampleRate} Hz, {format.BitsPerSample}-bit, {format.Channels} channel(s)";
            _gaps = session.Gaps;
            _session = session;
            _thread = new Thread(() => Run(session, format))
            {
                IsBackground = true,
                Priority = ThreadPriority.Highest,
                Name = "RFpix sound input",
            };
            _thread.Start();
        }
        catch (Exception ex)
        {
            // No loop is using them yet: close them here.
            _session = null;
            try { client?.Stop(); } catch { /* not started */ }
            client?.Dispose();
            ready?.Dispose();
            FormatDescription = "";
            if (ex is AudioException) throw;
            throw new AudioException(AudioErrors.Explain(ex), ex);
        }
    }

    public void Stop()
    {
        if (Interlocked.Exchange(ref _session, null) is { } session)
        {
            session.Running = false;
            try { session.Ready.Set(); }   // wake the loop so it sees it should stop
            catch (ObjectDisposedException) { /* the loop has finished already */ }
        }
        // The loop finishes what it's doing, then closes the sound client itself.
        if (_thread is { } thread && thread != Thread.CurrentThread) thread.Join(1000);
        _thread = null;
        FormatDescription = "";
    }

    private void Run(Session session, WaveFormat format)
    {
        var client = session.Client;
        var ready = session.Ready;
        try
        {
            var capture = client.AudioCaptureClient;
            int bytesPerSample = format.BitsPerSample / 8;
            int frameSize = bytesPerSample * format.Channels;
            // Windows' shared-mode format is nearly always 32-bit floating point.
            // (Always floating point in shared mode, which RFpix uses; an "extensible" format says
            // which in its sub-type, so that's what's read rather than assumed.)
            bool isFloat = format.Encoding == WaveFormatEncoding.IeeeFloat
                        || (format is WaveFormatExtensible extensible ? extensible.SubFormat == IeeeFloatSubtype
                            : format.Encoding == WaveFormatEncoding.Extensible && format.BitsPerSample == 32);
            var bytes = Array.Empty<byte>();
            var buffer = Array.Empty<float>();
            // This PC's sound: Windows sends nothing while nothing plays, so the clock keeps time moving.
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var pcClock = session.PcSound ? new PcSoundClock(format.SampleRate) : null;
            double? quietSince = null;   // when this PC's sound went quiet (for the log)
            var losses = session.PcSound ? new PcSoundLosses() : null;

            while (session.Running)
            {
                ready.WaitOne(session.Polled ? 10 : BufferMilliseconds);
                bool heard = false;
                while (session.Running && capture.GetNextPacketSize() > 0)
                {
                    IntPtr data = capture.GetBuffer(out int frames, out var flags, out long position, out _);
                    heard = true;

                    // Lost sound: put the same length of silence in its place. (Not for this PC's sound: its numbering
                    // jumps over the times nothing played, which the clock has already filled.)
                    if (losses?.Heard((flags & AudioClientBufferFlags.DataDiscontinuity) != 0, quietSince is not null, clock.Elapsed.TotalSeconds) is { } lost)
                        RFpix.Diagnostics.AppLog.Info("Sound", lost);
                    bool positionValid = (flags & AudioClientBufferFlags.TimestampError) == 0;
                    long missing = pcClock is null ? session.Gaps.Missing(position, frames, positionValid) : 0;
                    if (missing > 0) Silence(missing, format.SampleRate);

                    if (bytes.Length < frames * frameSize) bytes = new byte[frames * frameSize];
                    if ((flags & AudioClientBufferFlags.Silent) != 0) Array.Clear(bytes, 0, frames * frameSize);
                    else Marshal.Copy(data, bytes, 0, frames * frameSize);
                    capture.ReleaseBuffer(frames);

                    Convert(bytes, frames, frameSize, bytesPerSample, isFloat, ref buffer, mix: session.PcSound ? format.Channels : 1);
                    SamplesAvailable?.Invoke(this, new AudioSamplesEventArgs(buffer, frames, format.SampleRate));
                }
                if (pcClock is not null)
                {
                    double now = clock.Elapsed.TotalSeconds;
                    if (heard)
                    {
                        // For the log (Dec 20, 2026): when this PC's sound stops and starts, so a picture that wasn't
                        // received can be told from one that never reached RFpix.
                        if (quietSince is double since)
                            RFpix.Diagnostics.AppLog.Info("Sound", $"This PC's sound: playing again, after {now - since:0} s with nothing.");
                        quietSince = null;
                        pcClock.Heard(now);
                    }
                    else if (pcClock.SilenceNeeded(now) is long quiet and > 0)
                    {
                        if (quietSince is null)
                        {
                            quietSince = now - quiet / (double)format.SampleRate;
                            RFpix.Diagnostics.AppLog.Info("Sound", "This PC's sound: nothing playing (silence filled in until it plays again).");
                        }
                        Silence(quiet, format.SampleRate);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            // Usually the radio was switched off or unplugged.
            if (session.Running)
            {
                session.Running = false;
                Failed?.Invoke(this, AudioErrors.Explain(ex));
            }
        }
        finally
        {
            // Only this loop uses them, so only it closes them.
            try { client.Stop(); } catch { /* already stopped, or the device is gone */ }
            try { client.Dispose(); } catch { /* the device is gone */ }
            ready.Dispose();
        }
    }

    private void Silence(long samples, int sampleRate)
    {
        int chunk = sampleRate / 100;
        var zeros = new float[chunk];
        for (long done = 0; done < samples; done += chunk)
        {
            int n = (int)Math.Min(chunk, samples - done);
            SamplesAvailable?.Invoke(this, new AudioSamplesEventArgs(zeros, n, sampleRate));
        }
    }

    // Windows hands us raw bytes. Convert them to one channel of numbers between
    // -1 and +1, whatever format the device happens to use.
    /// <summary>Windows' sub-type for floating-point sound (KSDATAFORMAT_SUBTYPE_IEEE_FLOAT).</summary>
    private static readonly Guid IeeeFloatSubtype = new("00000003-0000-0010-8000-00aa00389b71");

    /// <param name="mix">How many channels to average: 1 for a radio (the first channel, left, only: radios send the same
    /// audio on both), all of them for this PC's sound (a program's sound may differ left and right).</param>
    private static void Convert(byte[] bytes, int frames, int frameSize, int bytesPerSample, bool isFloat, ref float[] buffer, int mix = 1)
    {
        if (buffer.Length < frames) buffer = new float[frames];
        mix = Math.Clamp(mix, 1, Math.Max(1, frameSize / Math.Max(1, bytesPerSample)));
        for (int i = 0; i < frames; i++)
        {
            float sum = 0;
            for (int c = 0; c < mix; c++)
            {
                int o = i * frameSize + c * bytesPerSample;
                sum += bytesPerSample switch
                {
                    4 when isFloat => BitConverter.ToSingle(bytes, o),
                    4 => BitConverter.ToInt32(bytes, o) / 2147483648f,
                    3 => Read24Bit(bytes, o) / 8388608f,
                    2 => BitConverter.ToInt16(bytes, o) / 32768f,
                    _ => 0f
                };
            }
            buffer[i] = sum / mix;
        }
    }

    private static int Read24Bit(byte[] b, int o)
    {
        int value = b[o] | (b[o + 1] << 8) | (b[o + 2] << 16);
        if ((value & 0x800000) != 0) value |= unchecked((int)0xFF000000);   // keep the minus sign
        return value;
    }

    // ---- the device's own recording level (Windows' Sound settings > Recording > Levels) ----
    // Used from the screen's thread only (the Receive tab's slider).

    private string? _levelDeviceId;
    private MMDevice? _levelDevice;

    private AudioEndpointVolume LevelControl(string deviceId)
    {
        if (_levelDevice is null || _levelDeviceId != deviceId)
        {
            ForgetLevelDevice();
            _levelDevice = _enumerator.GetDevice(deviceId);
            _levelDeviceId = deviceId;
        }
        return _levelDevice.AudioEndpointVolume;
    }

    private void ForgetLevelDevice()
    {
        _levelDevice?.Dispose();
        _levelDevice = null;
        _levelDeviceId = null;
    }

    public double? GetRecordingLevel(string deviceId)
    {
        try { return LevelControl(deviceId).MasterVolumeLevelScalar; }
        catch (Exception) { ForgetLevelDevice(); return null; }   // unplugged, or no level control
    }

    public bool SetRecordingLevel(string deviceId, double level)
    {
        try
        {
            LevelControl(deviceId).MasterVolumeLevelScalar = (float)Math.Clamp(level, 0, 1);
            return true;
        }
        catch (Exception) { ForgetLevelDevice(); return false; }
    }

    public void Dispose()
    {
        Stop();
        ForgetLevelDevice();
        _enumerator.Dispose();
    }
}
