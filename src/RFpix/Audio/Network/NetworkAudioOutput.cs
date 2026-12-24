// NetworkAudioOutput.cs - sending RFpix's transmit sound to a radio over the network, as well as to sound cards.
//
// Dan, Dec 23, 2026: his FT-991A remote program (v0.7.1) takes a radio's transmit sound over a WebSocket, so RFpix can
// send from another computer: the sound by WebSocket, the keying by Hamlib (Settings > Radio, "Shared through rigctld"
// at the shack's address), and receiving through This PC's sound from the remote page in the browser. Any program that
// speaks the same WebSocket protocol works (see ShackAudioLink.cs).
//
// This output lists the sound cards of the computer's own output (WASAPI, Core Audio or PulseAudio) and one more
// choice, the network; picking it sends through ShackAudioLink with the address and password saved in Settings.

using RFpix.Settings;
using RFpix.Upload;

namespace RFpix.Audio.Network;

public sealed class NetworkAudioOutput : IAudioOutput
{
    /// <summary>The network choice's id in the Send list.</summary>
    public const string DeviceId = "network:websocket";
    public const string DeviceName = "Network: send to a remote radio (WebSocket)";

    private readonly IAudioOutput _cards;
    private ShackAudioLink? _ready;          // connected and logged in by PrepareAsync, for the PlayAsync that follows

    public NetworkAudioOutput(IAudioOutput cards) => _cards = cards;

    public static bool Is(string? deviceId) => deviceId == DeviceId;

    public IReadOnlyList<AudioDeviceInfo> GetDevices()
    {
        var devices = new List<AudioDeviceInfo>();
        try { devices.AddRange(_cards.GetDevices()); }
        catch (AudioException) { /* no sound cards here: the network still works */ }
        devices.Add(new AudioDeviceInfo(DeviceId, DeviceName));
        return devices;
    }

    /// <summary>The address and password saved in Settings (the password kept protected, as the FTP one is).</summary>
    public static (string Address, string Password) Saved()
    {
        string password = "";
        try { password = Secrets.Reveal(AppSettings.Current.NetworkAudioProtectedPassword); }
        catch (Exception) { /* can't be read on this computer: typed again in Settings */ }
        return ((AppSettings.Current.NetworkAudioAddress ?? "").Trim(), password);
    }

    public async Task PrepareAsync(string deviceId, int sampleRate, CancellationToken cancel)
    {
        if (!Is(deviceId)) { await _cards.PrepareAsync(deviceId, sampleRate, cancel); return; }
        _ready?.Dispose();
        _ready = null;
        var (address, password) = Saved();
        _ready = await ShackAudioLink.ConnectAsync(address, password, sampleRate, cancel);
    }

    public void Unprepare()
    {
        _ready?.Dispose();
        _ready = null;
        _cards.Unprepare();
    }

    public async Task PlayAsync(string deviceId, float[] samples, int sampleRate, Func<double>? level, IProgress<double>? progress,
                                CancellationToken cancel)
    {
        if (!Is(deviceId)) { await _cards.PlayAsync(deviceId, samples, sampleRate, level, progress, cancel); return; }
        var link = _ready;
        _ready = null;
        if (link is null || link.Rate != sampleRate)
        {
            link?.Dispose();
            var (address, password) = Saved();
            link = await ShackAudioLink.ConnectAsync(address, password, sampleRate, cancel);
        }
        // Away from the window's thread: a window busy for a second (a menu held open, a big picture opening) mustn't hold
        // the sound up and make a gap (code review, Dec 23, 2026).
        await Task.Run(async () => { using (link) await link.SendAsync(samples, level, progress, cancel); }, CancellationToken.None);
    }

    public Task MeasureClockAsync(string deviceId, TimeSpan duration, Action<double, long, int> reading, CancellationToken cancel) =>
        Is(deviceId)
            ? Task.FromException(new AudioException("The network output needs no calibration: the remote station's sound card sets the pace."))
            : _cards.MeasureClockAsync(deviceId, duration, reading, cancel);

    public void Dispose()
    {
        _ready?.Dispose();
        _cards.Dispose();
    }
}
