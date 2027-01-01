// ReceivePage.axaml.cs - the code half of the Receive tab (on the TX/RX page).
//
// What happens here:
//   1. The radio's sound input is the one chosen on the Settings page (a change there
//      switches over at once, if listening).
//   2. When you press Start listening, open that device through the audio layer.
//   3. Each chunk of audio is measured (how loud is it?) and handed to the
//      spectrum analyzer, all on the audio thread.
//   4. Twenty times a second a timer moves the level meter to match.
//   5. Each time the analyzer finishes a line, it's added to the waterfall.
//   6. "Play recording…" does the same with a WAV file instead of the radio:
//      a second input (_player) feeds the very same steps 3 to 5.
//   7. The same audio also goes to the HamDRM receiver, which says whether it
//      hears a HamDRM signal, in which mode, and (from the FAC) the transmission's
//      settings and the sender's callsign. The timer shows those too.
//   8. When the receiver finishes a file, it's saved to the received folder and,
//      if it's a picture (JPEG, JPEG 2000, PNG...), shown on the right.
//   9. "Record" saves what the radio hears to a WAV file (see Receive/AudioRecorder.cs),
//      starting with the 30 seconds before it was pressed.
//  11. The same sound goes to the analog SSTV receiver (Analog/SstvReceiver.cs) too, so Martin,
//      Scottie, Robot and PD pictures are received as well, with nothing to switch: each
//      appears line by line in the picture box, and is saved (as PNG) when it ends.
//  10. A picture that ends with pieces missing is listed under "Missing pieces": Ask for
//      them sends a request (BSR) to its sender. A request someone else sends is passed
//      to the TX/RX page (BsrHeard), which offers to answer it.
//  12. The same sound goes to the receiver for RFpix's own FM signal too
//      (FmSignal/FmSignalLiveReceiver.cs). While one arrives, the digital boxes show its speed and
//      quality; its pictures are saved and shown as HamDRM ones are.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.Input;
using Avalonia;
using Avalonia.VisualTree;
using RFpix.Audio;
using RFpix.Diagnostics;
using RFpix.Dsp;
using RFpix.FmSignal;
using RFpix.Gallery;
using RFpix.HamDrm;
using RFpix.Radio;
using RFpix.Imaging;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using RFpix.Receive;
using RFpix.Settings;

namespace RFpix.Views;

public partial class ReceivePage : UserControl, IDisposable
{
    private readonly IAudioInput _input = AudioSystem.CreateInput();
    private int _gapsAtLastReport;   // sound gaps counted up to the last transmission's end
    private readonly TestLog _testLog = new();   // test results, written to Test results.csv
    private readonly WavFileAudioInput _player = new();
    private readonly DispatcherTimer _meterTimer;
    private readonly SpectrumAnalyzer _analyzer = new(maxFrequency: 3000);
    private readonly HamDrmReceiver _receiver = new();
    private readonly FmSignalLiveReceiver _fm = new();   // RFpix's own FM signal
    private long _samplesHeard, _lastDigitalAt = long.MinValue / 2;   // for holding analog starts after digital
    private const int DigitalHoldSeconds = 10;
    private readonly RFpix.Analog.SstvReceiver _sstv = new();   // analog SSTV, alongside HamDRM
    private volatile int _analogLines;                         // lines of the analog picture so far
    private RFpix.Analog.SstvModeInfo? _analogMode;            // the analog picture shown in the boxes
    private string _analogFrom = "";                           // its sender, from the FSK ID
    private static readonly IBrush TooQuietBrush = new SolidColorBrush(Color.FromRgb(0xE0, 0xA8, 0x00));   // yellow
    // The kind of picture whose details the boxes show: the last one received, until the next starts
    // (see Receive/ReceiveBoxes.cs).
    private BoxesShow _boxes;
    private (string Folder, GalleryEntry Entry, DateTime Saved)? _lastAnalog;   // for the FSK ID that follows
    private string _analogCaption = "";
    private readonly WaterfallMarks _marks = new(AppSettings.Current.Mode);   // each kind of picture's own marks
    private (string Note, DateTime At)? _unkeptAnalog;   // a picture shown but not kept in the Gallery, for its FSK ID
    private readonly IAudioOutput _output = AudioSystem.CreateOutput();   // for BSR requests
    private CancellationTokenSource? _asking;          // a BSR request going out
    private readonly HashSet<int> _askedFor = new();   // pictures asked for (transport IDs)

    /// <summary>Raised (on the screen's thread) when a request for missing pieces (BSR) is heard.</summary>
    public event Action<HeardBsr>? BsrHeard;

    /// <summary>Another station asked for more pieces of a picture sent with RFpix's FM signal.</summary>
    public event Action<FmRequest>? FmRequestHeard;
    private readonly AudioRecorder _recorder = new();
    // Takes audio off the sound card's thread at once; the work happens on its own thread.
    private readonly AudioPump _pump;
    // Callsigns heard while recording, for the file's name.
    private readonly List<string> _recordingCallsigns = new();

    // The latest loudness measurement, written by the audio thread and read by the timer.
    private volatile float _latestRms;


    public ReceivePage()
    {
        InitializeComponent();

        _pump = new AudioPump(ProcessSamples);
        ErrorMessage.Acknowledged += HideError;
        _pump.Failed += ex => Dispatcher.UIThread.Post(() => ShowError($"Something went wrong decoding the audio: {ex.Message}"));

        _input.SamplesAvailable += OnSamples;
        _input.Failed += OnAudioFailed;
        RecordingLevelSlider.ValueChanged += OnRecordingLevelChanged;
        ShowRecordingLevel();

        // The recording player feeds the same handler as the radio.
        _player.SamplesAvailable += OnSamples;
        _player.Failed += OnAudioFailed;
        _player.Finished += (_, _) => _pump.Post(() =>
        {
            // The recording is over (and all its audio processed), so its transmission is
            // too: show any picture still waiting.
            _receiver.EndOfAudio();
            _fm.EndOfAudio();
            _hybrid.EndOfAudio();
            _sstv.End();
            Dispatcher.UIThread.Post(() =>
            {
                string name = _player.FileName ?? "the recording";
                StopPlayback();
                FormatText.Text = $"Finished playing {name}";
            });
        });

        // A finished file arrives on the audio thread; save and show it on the screen's thread.
        _receiver.FileReceived += file =>
        {
            string? callsign = _receiver.Callsign;
            double? quality = _receiver.QualityDb;
            Dispatcher.UIThread.Post(() => { ShowReceivedFile(file, callsign, quality); ShowIncomplete(); });
        };
        _receiver.BsrReceived += bsr => Dispatcher.UIThread.Post(() => BsrHeard?.Invoke(bsr));

        // RFpix's FM signal: a finished file is saved and shown the same way.
        _fm.FileReceived += (file, quality) =>
        {
            var received = FmFile(file);
            AppLog.Info("Receive", $"RF-FM+: \"{file.Name}\" complete from {file.PiecesReceived} pieces ({file.SourcePieces} needed)" +
                                   (quality is double q ? $", quality {q:0} dB" : "") + ".");
            Dispatcher.UIThread.Post(() => { ShowReceivedFile(received, file.Callsign, quality); ShowIncomplete(); });
        };
        WireLevelCheck();   // RF-FM+'s level check (ReceivePage.LevelCheck.cs)
        _fm.RequestHeard += request =>
        {
            AppLog.Info("Receive", $"RF-FM+: {(request.Callsign.Length > 0 ? request.Callsign : "a station")} asked for " +
                                   $"{request.Needed} more pieces of file {request.FileNumber}.");
            Dispatcher.UIThread.Post(() => FmRequestHeard?.Invoke(request));
        };

        // Analog SSTV (on the audio thread): show each picture as it arrives, and save it at the end.
        _sstv.Started += mode => { _analogLines = 0; Dispatcher.UIThread.Post(() => ShowAnalogStart(mode)); };
        _sstv.Progress += (picture, lines) => { _analogLines = lines; Dispatcher.UIThread.Post(() => ShowAnalogProgress(picture, lines)); };
        _sstv.Finished += picture => Dispatcher.UIThread.Post(() => ShowAnalogPicture(picture));
        _sstv.Faded += lines => Dispatcher.UIThread.Post(() => ShowAnalogFaded(lines));
        _sstv.Resumed += line => Dispatcher.UIThread.Post(() => ShowAnalogResumed(line));
        _sstv.IdReceived += call => Dispatcher.UIThread.Post(() => ShowAnalogId(call));
        WireHybrid();   // RF-Hybrid (ReceivePage.Hybrid.cs)
        SetUpAutoRecord();   // "Record each picture" (ReceivePage.AutoRecord.cs)
        SetUpWeakSignals();   // "Weak signals" and the recent analog pictures (ReceivePage.WeakSignals.cs)

        // When a transmission ends: if it was one of RFpix's test transmissions, say how it
        // came through and add it to the test log.
        _receiver.TransmissionReported += report =>
        {
            AppLog.Info("Receive", LogSummary.Transmission(report));
            Dispatcher.UIThread.Post(ShowIncomplete);
            ReportTest(report);
        };
        // The same for RFpix's FM signal: each file it carried, as HamDRM reports it.
        _fm.TransmissionEnded += reports =>
        {
            Dispatcher.UIThread.Post(ShowIncomplete);
            foreach (var r in reports)
            {
                AppLog.Info("Receive", $"RF-FM+ transmission ended: \"{r.Name ?? "(name not heard)"}\"" +
                                       (r.Callsign is { } c ? $" from {c}" : "") + $", {r.PiecesSeen.Count} pieces this time ({r.SourcePieces} needed), " +
                                       (r.File is null ? "not complete" : r.ReceivedEarlier ? "complete (the same file was received before, so it isn't saved again)" : "complete") +
                                       $"; {r.Details}.");
                var file = r.File is { } f ? FmFile(f) : null;
                ReportTest(new TransmissionReport(r.Ended, r.Name, file, r.File is not null ? r.SourcePieces : r.PiecesSeen.Count,
                                                  r.PiecesSent, r.Callsign, null, null, r.FrameQualities, 0, 0) { PiecesSeen = r.PiecesSeen });
            }
        };

        // A recording that stops by itself (too long, disk full): say so on the screen's thread.
        _recorder.StoppedByItself += (path, why) => Dispatcher.UIThread.Post(() =>
        {
            bool auto = _autoRecording;
            if (auto) AutoRecordingStopped(path);
            ShowRecordingSaved(path, why, auto: auto);
            UpdateStartButton();
        });

        _meterTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _meterTimer.Tick += (_, _) => { UpdateMeter(); ShowListening(); };
        SetUpListenChoice();   // the kind of picture, as on the Send tab (ReceivePage.Listen.cs)
        SetUpOtherSignals();   // a note when another kind is heard (ReceivePage.Others.cs)

        // The analyzer works on the audio thread; the waterfall must be updated
        // on the screen's thread, so each finished line is "posted" across.
        _analyzer.LineReady += (line, hzPerStep) =>
            Dispatcher.UIThread.Post(() => Waterfall.AddLine(line, hzPerStep));

        // Analog Auto slant: read by the analog receiver as each picture starts.
        AutoSlantBox.IsChecked = AppSettings.Current.AutoSlant;
        AutoSlantBox.IsCheckedChanged += (_, _) =>
        {
            AppSettings.Current.AutoSlant = AutoSlantBox.IsChecked != false;
            AppSettings.Current.Save();
        };

        AppSettings.SoundDevicesChanged += OnSoundDevicesChanged;
        MicrophoneAccess.Answered += OnMicrophoneAnswered;
        LayoutUpdated += OnLayoutUpdated;
        UpdateStartButton();
    }

    // ---- the sound device (chosen on the Settings page) ----

    /// <summary>The radio's sound input chosen on the Settings page, if it's plugged in.</summary>
    private AudioDeviceInfo? ChosenDevice()
    {
        var id = AppSettings.Current.InputDeviceId;
        if (id is null) return null;
        try { return _input.GetDevices().FirstOrDefault(d => d.Id == id); }
        catch (Exception) { return null; }
    }

    // The device was changed (or Refresh clicked, or the sound card calibrated) on the Settings page:
    // switch over if listening.
    private void OnSoundDevicesChanged()
    {
        double ppm = AppSettings.Correction(AppSettings.Current.InputClock, AppSettings.Current.InputDeviceId);
        bool correctionChanged = (_clockCorrector?.Ratio ?? 1) != (ppm != 0 ? ClockCorrector.InputRatio(ppm) : 1);
        if (_input.IsRunning && (_listeningTo != AppSettings.Current.InputDeviceId || correctionChanged))
        {
            _input.Stop();
            StartListening();
        }
        UpdateStartButton();
        ShowRecordingLevel();
    }

    // ---- the receive level slider: the radio's recording level in Windows (or the Mac) ----

    private bool _showingLevel;   // the slider is being set from the device, not moved by hand
    private DateTime _levelMovedAt = DateTime.MinValue;
    private int _levelTicks;

    /// <summary>Reads the radio's recording level into the slider (or says why there isn't one).</summary>
    private void ShowRecordingLevel()
    {
        string? id = AppSettings.Current.InputDeviceId;
        double? level = id is null ? null : _input.GetRecordingLevel(id);
        _showingLevel = true;
        try
        {
            RecordingLevelSlider.IsEnabled = level is not null;
            if (level is double l) RecordingLevelSlider.Value = Math.Round(l * 100);
            RecordingLevelText.Text = level is not null ? LevelHint(RecordingLevelSlider.Value)
                : id is null ? "Pick the radio's sound input in Settings (Radio tab) first."
                : "This sound input has no level control: use the radio's USB audio output level, in its menu.";
        }
        finally { _showingLevel = false; }
    }

    private static string LevelHint(double percent) => $"{percent:0}%  ·  adjust for best image reception";

    private void OnRecordingLevelChanged(object? sender, Avalonia.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_showingLevel || AppSettings.Current.InputDeviceId is not { } id) return;
        _levelMovedAt = DateTime.Now;
        if (_input.SetRecordingLevel(id, e.NewValue / 100)) RecordingLevelText.Text = LevelHint(e.NewValue);
        else ShowRecordingLevel();   // unplugged, or it can't be set after all
    }

    private string? _listeningTo;   // the device ID being listened to
    private string _deviceName = "";

    // The waterfall ends at the Record button's right edge; the picture takes the rest.
    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        if (RecordButton.TranslatePoint(new Avalonia.Point(RecordButton.Bounds.Width, 0), WaterfallRow) is not { } edge) return;
        double width = Math.Max(160, Math.Round(edge.X));
        if (Math.Abs(WaterfallRow.ColumnDefinitions[0].Width.Value - width) > 0.5)
            WaterfallRow.ColumnDefinitions[0].Width = new GridLength(width);
    }

    // ---- start / stop ----

    private void OnStartStopClick(object? sender, RoutedEventArgs e)
    {
        if (_input.IsRunning) StopListening();
        else StartListening();
    }

    private void StartListening()
    {
        if (ChosenDevice() is not { } device)
        {
            string? id = AppSettings.Current.InputDeviceId;
            ShowError(id is null
                ? "Pick the radio's sound input in Settings (Radio tab) first."
                : PcSound.ProgramOf(id) is { } program
                ? $"{program} isn't playing sound on this PC now. Start it playing, then click Start listening again."
                : "The sound input chosen in Settings (Radio tab) isn't connected. Switch on or plug in the radio, or pick another device there.");
            return;
        }

        StopPlayback();   // the radio and a recording can't both feed the waterfall

        try
        {
            double ppm = AppSettings.Correction(AppSettings.Current.InputClock, device.Id);
            _clockCorrector = ppm != 0 ? new ClockCorrector(ClockCorrector.InputRatio(ppm)) : null;
            _input.Start(device.Id);
            ShowRecordingLevel();
            _listeningTo = device.Id;
            _deviceName = device.Name;
            _gapsAtLastReport = 0;   // a new start counts gaps afresh
            HideError();
            FormatText.Text = $"{device.Name}  ·  {_input.FormatDescription}";
            AppLog.Info("Sound", $"Listening to {device.Name} ({_input.FormatDescription}" +
                                 (_clockCorrector is not null ? $", corrected {ppm:+0.0;-0.0} ppm" : "") +
                                 (_input.GetRecordingLevel(device.Id) is double level ? $", recording level {level:P0}" : "") + ").");
            _meterTimer.Start();
        }
        catch (AudioException ex) when (ex.AskingForPermission)
        {
            // The Mac is asking whether RFpix may listen: after Allow, it starts by itself (OnMicrophoneAnswered).
            _startWhenAllowed = true;
            ShowNote("The Mac is asking whether RFpix may listen to the radio (its sound input counts as a microphone). " +
                     "Click Allow: RFpix then starts listening by itself.");
        }
        catch (AudioException ex)
        {
            ShowError(ex.Message);
        }
        UpdateStartButton();
    }

    // Start listening was clicked while the Mac asked whether RFpix may use the microphone.
    private bool _startWhenAllowed;

    // The answer to that question (on a thread of the Mac's).
    private void OnMicrophoneAnswered(bool allowed) => Dispatcher.UIThread.Post(() =>
    {
        if (!_startWhenAllowed) return;
        _startWhenAllowed = false;
        if (!allowed)
        {
            ShowError("The Mac won't let RFpix listen (Don't Allow was clicked). To allow it: open System Settings > " +
                      "Privacy & Security > Microphone, turn RFpix on, then click Start listening.");
            return;
        }
        AppLog.Info("Sound", "The Mac now lets RFpix listen (Allow was clicked): starting.");
        if (!_input.IsRunning && !_player.IsRunning) StartListening();
    });

    private void StopListening()
    {
        if (_recorder.IsRecording) StopRecording();
        if (_input.IsRunning) AppLog.Info("Sound", "Stopped listening.");
        _input.Stop();
        _pump.Post(() => _recorder.Reset());   // forget the last 30 seconds: the next start is a fresh source
        if (!_player.IsRunning) ResetMeter();
        UpdateStartButton();
    }

    // Nothing is feeding the waterfall any more: empty the meter and clear the status line.
    private void ResetMeter()
    {
        _meterTimer.Stop();
        _latestRms = 0;
        LevelMeter.Value = 0;
        LevelMeter.ClearValue(ForegroundProperty);
        LevelText.Text = "Not listening";
        FormatText.Text = "";
        SignalText.Text = "";
        SignalText.IsVisible = false;
        _boxes = BoxesShow.Nothing;   // not listening: empty boxes
        ClearHeard();
        ShowSignal();
        ShowHeard();
        TransmissionText.Text = "";
        FileText.Text = "";
        LevelCheckText.Text = "";
        LevelCheckText.IsVisible = false;
        // Start fresh next time, so a signal from one source isn't carried over to another.
        // (Through the pump, so it happens after any audio still waiting.)
        _pump.Post(() =>
        {
            _receiver.Reset();
            _fm.Reset();
            _hybrid.Reset();
            _sstv.End();
            _others.Reset();
            Dispatcher.UIThread.Post(() => { ShowIncomplete(); HideOtherSignal(); });
        });
    }

    private void UpdateStartButton()
    {
        StartButton.Content = _input.IsRunning ? "Stop" : "Start listening";
        StartButton.IsEnabled = _input.IsRunning || AppSettings.Current.InputDeviceId is not null;
        PlayButton.Content = _player.IsRunning ? "Stop playback" : "Play recording…";
        RecordButton.IsEnabled = _input.IsRunning;   // records the radio only, not a recording playing
        RecordButton.Content = _recorder.IsRecording ? "Stop recording" : "Record";
    }

    // ---- audio arriving ----

    // Sound-card calibration: the radio's sound is re-timed to the input's true clock (set on
    // the sound card's thread at each start, used only there).
    private ClockCorrector? _clockCorrector;
    private readonly List<float> _corrected = new();
    private float[] _correctedArray = Array.Empty<float>();

    // The radio's sound taken in while RFpix was transmitting, with Settings > Misc "Decode while sending" unticked:
    // marked as it arrives, since the processing may run well behind (a slower computer, which the box is for).
    private readonly object _heardWhileSending = new();
    private float[] _silence = Array.Empty<float>();

    // On the sound card's (or player's) thread: just hand the chunk over and return.
    private void OnSamples(object? sender, AudioSamplesEventArgs e)
    {
        object? from = sender == _input && SendSupport.OnTheAir && !AppSettings.Current.DecodeWhileSending
            ? _heardWhileSending : sender;                     // (a recording played is always decoded)
        if (sender == _input && _clockCorrector is { } corrector)
        {
            _corrected.Clear();
            corrector.Process(e.Samples.AsSpan(0, e.Count), _corrected);
            if (_correctedArray.Length < _corrected.Count) _correctedArray = new float[_corrected.Count * 2];
            _corrected.CopyTo(_correctedArray);
            _pump.Add(_correctedArray, _corrected.Count, e.SampleRate, from);
        }
        else _pump.Add(e.Samples, e.Count, e.SampleRate, from);
    }

    // On the pump's worker thread, chunk by chunk, in order.
    // Sound at another rate (a card set to 44 100 Hz, as KF5KWO's SignaLink was on Dec 19, 2026), converted to the
    // 48 000 the receivers work at: before, analog, RF-FM+ and RF-Hybrid got nothing from it, and said nothing.
    // One for the radio's sound, one for a recording played (each keeps its own last few samples).
    private readonly RFpix.Dsp.RateConverter _toReceiverRate = new(), _toReceiverRatePlayed = new();
    private int _rateLogged;

    // For the log (Dec 20, 2026): when the sound processing falls more than 5 s behind, or sound is lost because it
    // fell 30 s behind; at most once every 30 s. With it, where the time went (SoundTiming.cs; Dec 31).
    private readonly SoundTiming _timing = new();
    private long _backlogNotedAt = long.MinValue / 2;
    private int _droppedNoted;

    private void NoteBacklog(int count, int sampleRate)
    {
        if (count <= 0 || sampleRate <= 0) return;
        double behind = _pump.Waiting * count / (double)sampleRate;
        int dropped = _pump.Dropped;
        if ((behind <= 5 && dropped == _droppedNoted) || Environment.TickCount64 - _backlogNotedAt < 30_000) return;
        _backlogNotedAt = Environment.TickCount64;
        AppLog.Info("Sound", $"The sound processing is about {behind:0} s behind"
                             + (dropped > _droppedNoted ? $", and {dropped - _droppedNoted} chunks of sound were lost (the computer is too busy)." : "."));
        _droppedNoted = dropped;
        if (_timing.Summary() is { } where) AppLog.Info("Sound", where);
    }

    private bool _badSamplesLogged;

    private void ProcessSamples(float[] samples, int count, int sampleRate, object? source)
    {
        long began = _timing.Begin();
        // The radio's sound all the same (waterfall, level, recording); only the receivers don't get it, below.
        bool notDecoded = source == _heardWhileSending;
        if (notDecoded) source = _input;
        _fromRecording = source == _player;
        if (CleanSound.Clean(samples, count) is > 0 and int bad && !_badSamplesLogged)
        {
            _badSamplesLogged = true;
            AppLog.Info("Sound", $"The sound held {bad} samples that can't be sound (not numbers, or far too large): made silence. Said once.");
        }
        if (sampleRate != RFpix.Dsp.RateConverter.OutputRate && sampleRate > 0)
        {
            if (sampleRate != _rateLogged)
            {
                _rateLogged = sampleRate;
                AppLog.Info("Sound", $"The sound comes at {sampleRate} Hz: RFpix converts it to {RFpix.Dsp.RateConverter.OutputRate} Hz for the receivers.");
            }
            (samples, count) = (source == _input ? _toReceiverRate : _toReceiverRatePlayed).Convert(samples, count, sampleRate);
            sampleRate = RFpix.Dsp.RateConverter.OutputRate;
        }
        NoteBacklog(count, sampleRate);
        var e = new AudioSamplesEventArgs(samples, count, sampleRate);
        // RMS ("root mean square") is the usual way to measure how loud audio is.
        double sum = 0;
        for (int i = 0; i < e.Count; i++)
        {
            float s = e.Samples[i];
            sum += s * s;
        }
        if (e.Count > 0) _latestRms = (float)Math.Sqrt(sum / e.Count);

        // Feed the same audio to the waterfall's spectrum analyzer...
        long at = _timing.Now();
        _analyzer.AddSamples(e.Samples, e.Count, e.SampleRate);
        at = _timing.Lap(SoundTiming.Part.Waterfall, at);
        // ...and to the receiver for the kind picked (ReceivePage.Listen.cs): DRM (HamDRM), RF-FM+, analog SSTV,
        // or RF-Hybrid. While sound isn't to be decoded they get nothing, which is what saves the work; only a picture
        // already arriving is given silence until it's finished, as when a signal stops (pieces of a file are kept).
        var heard = e.Samples;
        if (notDecoded)
        {
            if (_silence.Length < e.Count) _silence = new float[e.Count];
            heard = _silence;
        }
        var listen = ListenNow();
        if (listen == ListenFor.Drm && (!notDecoded || _receiver.Heard is not null)) _receiver.AddSamples(heard, e.Count, e.SampleRate);
        if (listen == ListenFor.Fm && (!notDecoded || _fm.Heard is not null)) _fm.AddSamples(heard, e.Count, e.SampleRate);
        if (listen == ListenFor.Hybrid && (!notDecoded || _hybrid.Heard is not null)) _hybrid.AddSamples(heard, e.Count, e.SampleRate);
        // While a digital transmission arrives (HamDRM with its settings read, RFpix's FM signal or RF-Hybrid),
        // and for 10 seconds after, no new analog picture starts: its sound can briefly look like one.
        _samplesHeard += e.Count;
        if (_receiver.Heard is { Fac: not null } || _fm.Heard is not null || _hybrid.Heard is not null) _lastDigitalAt = _samplesHeard;
        _sstv.HoldNewPictures = _samplesHeard - _lastDigitalAt < DigitalHoldSeconds * (long)e.SampleRate;
        _sstv.AutoSlant = AppSettings.Current.AutoSlant;
        _sstv.Drawing = AppSettings.Current.AnalogDrawing;
        if (notDecoded) _sstv.End();   // an analog picture part way through is finished as far as it got
        else if (listen == ListenFor.Analog && e.SampleRate == RFpix.Analog.SstvReceiver.InputRate) _sstv.AddSamples(e.Samples.AsSpan(0, e.Count));
        at = _timing.Lap(listen switch
        {
            ListenFor.Drm => SoundTiming.Part.HamDrm,
            ListenFor.Fm => SoundTiming.Part.RfFm,
            ListenFor.Hybrid => SoundTiming.Part.RfHybrid,
            _ => SoundTiming.Part.Analog,
        }, at);
        // ...and the other kinds, only to say they're heard (ReceivePage.Others.cs).
        if (!notDecoded) _others.AddSamples(e.Samples, e.Count, e.SampleRate, AppSettings.Current.Mode, _sstv.HoldNewPictures);
        at = _timing.Lap(SoundTiming.Part.OtherKinds, at);
        // The radio's sound is also kept for recording (the last 30 seconds, or all of it while recording).
        if (source == _input) _recorder.AddSamples(e.Samples, e.Count, e.SampleRate);
        _timing.Lap(SoundTiming.Part.Recording, at);
        _timing.Done(began, e.Count, e.SampleRate);
    }

    // Lost sound, logged as well as shown (Nov 27, 2026: N9UE's pictures stopped completing at a good signal
    // until he restarted, and the log couldn't say whether sound had been lost): at most every 10 seconds.
    private int _gapsLogged, _droppedLogged;
    private DateTime _lostLoggedAt;

    private void LogLostSound()
    {
        if (DateTime.Now - _lostLoggedAt < TimeSpan.FromSeconds(10)) return;
        int gaps = _input.Gaps, dropped = _pump.Dropped;
        if (gaps > _gapsLogged)
            AppLog.Info("Sound", $"Windows left {gaps - _gapsLogged} more gap{(gaps - _gapsLogged == 1 ? "" : "s")} in the sound (filled with silence; {gaps} since listening started).");
        if (dropped > _droppedLogged)
            AppLog.Error("Sound", $"{dropped - _droppedLogged} more chunks of sound lost: the computer is too busy, processing fell more than 30 seconds behind ({dropped} since listening started).");
        if (gaps > _gapsLogged || dropped > _droppedLogged) _lostLoggedAt = DateTime.Now;
        _gapsLogged = gaps;
        _droppedLogged = dropped;
    }

    /// <summary>If a transmission was one of RFpix's test transmissions, says how it came through and adds
    /// it to the test log (on the audio thread).</summary>
    private void ReportTest(TransmissionReport report)
    {
        int gaps = _input.Gaps - _gapsAtLastReport;
        _gapsAtLastReport = _input.Gaps;
        if (TestResults.Recognise(report, Math.Max(0, gaps)) is not { } result)
        {
            // Not a test: the last test's result goes, so it isn't taken for this picture's (Dec 12, 2026).
            Dispatcher.UIThread.Post(() => TestPanel.IsVisible = false);
            return;
        }
        string? problem = null;
        try { result = _testLog.Add(result); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            problem = $"Couldn't add it to the test log ({ex.Message}). Is the file open in Excel?";
        }
        Dispatcher.UIThread.Post(() =>
        {
            TestResultText.Text = $"{result.Text}  ·  at {DateTime.Now:HH:mm}";
            TestPanel.IsVisible = true;
            if (problem is not null) ShowError(problem);
        });
    }

    /// <summary>A file from RFpix's FM signal, as the rest of the Receive tab handles files.</summary>
    private static ReceivedFile FmFile(FmReceivedFile file) => new(file.Name, file.Data, file.FileNumber)
    {
        RepairCodePieces = file.SourcePieces,
        SentAs = file.Mode is { } m ? $"{m.Description}, fountain" : "RF-FM+, fountain",
    };

    // The radio was unplugged (or a recording couldn't be played): show why, on the screen's own thread.
    private void OnAudioFailed(object? sender, string message)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (sender == _player) StopPlayback();
            else StopListening();
            ShowError(message);
        });
    }

    // ---- the signal, in boxes ----

    private static readonly IBrush GoodBrush = new SolidColorBrush(Color.Parse("#2E7D32"));
    private static readonly IBrush BadBrush = new SolidColorBrush(Color.Parse("#C62828"));

    private void ShowSignal()
    {
        // Above the boxes: a problem; otherwise nothing.
        string line = _receiver.Problem ?? _hybrid.Problem ?? _fm.Problem ?? "";
        SignalText.Text = line;
        SignalText.IsVisible = line.Length > 0;

        // The boxes show the details of the picture arriving, or of the last one received until the
        // next one starts: an analog picture's boxes, or the digital ones. (The digital signal
        // readings, Offset to Quality, are live: they empty when the signal goes.)
        bool analogNow = _sstv.Receiving is not null;   // arriving, or waiting for its signal to come back
        var hybridNow = analogNow ? null : _hybrid.Heard;
        var heardNow = analogNow || hybridNow is not null ? null : _receiver.Heard;
        var fm = analogNow || hybridNow is not null ? null : _fm.Heard;
        _boxes = hybridNow is not null ? BoxesShow.Hybrid : fm is not null ? BoxesShow.Digital : ReceiveBoxes.Next(_boxes, analogNow, heardNow);
        bool analog = _boxes == BoxesShow.Analog;
        Show(DigitalBoxes, _boxes == BoxesShow.Digital);
        Show(AnalogBoxes, analog);
        Show(HybridBoxes, _boxes == BoxesShow.Hybrid);
        // Only the boxes a mode uses: RF-FM+ has no Offset, Clock or Strength (HamDRM's readings; Dan, Dec 10, 2026).
        bool fmBoxes = fm is not null || _listening == ListenFor.Fm;
        OffsetBox.IsVisible = ClockBox.IsVisible = StrengthBox.IsVisible = !fmBoxes;
        // The marks follow the kind last received (a HamDRM transmission counts once its FAC, the
        // settings it sends, has been read, so noise doesn't switch them), or the choice when it changes.
        PictureMode? arriving = analogNow ? PictureMode.Analog : hybridNow is not null ? PictureMode.Hybrid
                              : fm is not null ? PictureMode.Fm : heardNow is { Fac: not null } ? PictureMode.Drm : null;
        Waterfall.Marks = _marks.Update(AppSettings.Current.Mode, arriving);
        if (_boxes == BoxesShow.Hybrid)
        {
            ShowHybridBoxes(hybridNow);   // ReceivePage.Hybrid.cs
            return;
        }
        if (analog)
        {
            AnalogMode.Text = _analogMode?.Name ?? Empty;
            AnalogLine.Text = _analogMode is null ? Empty : _analogLines.ToString();
            AnalogOf.Text = _analogMode?.Height.ToString() ?? Empty;
            AnalogFrom.Text = _analogFrom.Length > 0 ? _analogFrom : Empty;
            return;
        }

        if (fm is not null)
        {
            // RFpix's FM signal: no offset to tune (it's FM) and no strength reading (those boxes are hidden); its quality.
            SignalOffset.Text = SignalClock.Text = SignalStrength.Text = Empty;
            SignalQuality.Text = $"{fm.QualityDb:0} dB ({fm.Mode.QualityNeededDb:0})";
            ShowQualityColour(fm.QualityDb >= fm.Mode.QualityNeededDb);
            return;
        }

        // The boxes stay, empty until there's a reading (a no-break space keeps each one's height).
        var s = _receiver.Signal;
        SignalOffset.Text = s?.OffsetHz is double hz ? $"{hz:+0.0;-0.0;0.0} Hz" : Empty;
        SignalClock.Text = s?.ClockPpm is double ppm ? $"{Math.Clamp(ppm, -999, 999):+0;-0;0} ppm" : Empty;
        SignalStrength.Text = s is not null ? $"{s.Strength:P0}" : Empty;
        SignalQuality.Text = s?.QualityDb is double q ? $"{q:0} dB" + (s.QualityNeededDb is double n ? $" ({n:0})" : "") : Empty;
        ShowQualityColour(s?.QualityGood);
    }

    private void ShowQualityColour(bool? good)
    {
        switch (good)
        {
            case true:
                QualityBox.Background = GoodBrush;
                SignalQuality.Foreground = QualityLabel.Foreground = Brushes.White;
                break;
            case false:
                QualityBox.Background = BadBrush;
                SignalQuality.Foreground = QualityLabel.Foreground = Brushes.White;
                break;
            default:
                QualityBox.ClearValue(Border.BackgroundProperty);
                SignalQuality.ClearValue(TextBlock.ForegroundProperty);
                QualityLabel.ClearValue(TextBlock.ForegroundProperty);
                break;
        }
    }

    // ---- the received transmission's settings, in boxes ----

    /// <summary>Shows or hides boxes, keeping their space either way (so nothing below them moves).</summary>
    private static void Show(Control boxes, bool show)
    {
        boxes.Opacity = show ? 1 : 0;
        boxes.IsHitTestVisible = show;
    }

    /// <summary>An empty box's text: a no-break space, so the box keeps its height.</summary>
    private const string Empty = "\u00A0";

    private void ShowHeard()
    {
        if (_boxes == BoxesShow.Digital && _fm.Heard is { } fm)
        {
            // RFpix's FM signal: its speed, in the boxes HamDRM's settings use.
            HeardMode.Text = fm.Mode.ShortName;
            HeardBandwidth.Text = "2.7 kHz";
            HeardQam.Text = (1 << fm.Mode.MidBits).ToString();
            HeardInterleave.Text = "3 s";
            var (top, bottom) = Ldpc.Rates[fm.Mode.RateIndex];
            HeardProtection.Text = $"{top}/{bottom}";
            ReedSolomonLabel.Text = "Repair";   // RF-FM+ always uses the fountain code, never Reed-Solomon
            HeardReedSolomon.Text = fm.RepairPercent > 0 ? $"Fountain {fm.RepairPercent}%" : "Fountain";
            HeardCallsign.Text = fm.Callsign ?? "…";
            TransmissionText.Text = $"RF-FM+  ·  {fm.Good} of {fm.Blocks} blocks came through in the last frame";
            return;
        }
        var heard = _receiver.Heard;
        if (ReceiveBoxes.ShowsNewSettings(_boxes, heard) && heard is not null)
        {
            var fac = heard.Fac;
            HeardMode.Text = heard.Mode.ToString();
            HeardBandwidth.Text = fac is null ? "…" : fac.Bandwidth == HamDrmBandwidth.Wide ? "2.5 kHz" : "2.2 kHz";
            HeardQam.Text = fac is null ? "…" : fac.Qam.ToString();
            HeardInterleave.Text = fac?.Interleave.ToString() ?? "…";
            HeardProtection.Text = fac?.Protection.ToString() ?? "…";
            ReedSolomonLabel.Text = "Reed-Solomon";
            HeardReedSolomon.Text = heard.RepairCode ? "Fountain" : heard.ReedSolomon switch { null => "…", 0 => "None", var rs => $"RS{rs}" };
            HeardCallsign.Text = heard.Callsign switch { null => "…", "" => "(none)", var c => c };
            int good = _receiver.FacGood, total = _receiver.FacGood + _receiver.FacFailed;
            TransmissionText.Text = fac is null ? _receiver.TransmissionText : $"Settings read from {good} of {total} frames";
        }
        else
        {
            // Between transmissions the boxes keep the last one's settings, until the next starts.
            TransmissionText.Text = "";
        }
    }

    private void ClearHeard()
    {
        HeardMode.Text = HeardBandwidth.Text = HeardQam.Text = HeardInterleave.Text =
            HeardProtection.Text = HeardReedSolomon.Text = HeardCallsign.Text = Empty;
        TransmissionText.Text = "";
    }

    // ---- level meter (runs on the screen's thread, 20 times a second) ----

    private void UpdateMeter()
    {
        // An unfinished test waits a little in case the signal only dropped out; then it's logged.
        try { _testLog.Flush(DateTime.Now); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { ShowError($"Couldn't add a test to the test log ({ex.Message}). Is the file open in Excel?"); }

        // Convert to decibels: 0 dB is the loudest possible, -60 dB is very quiet.
        double db = 20 * Math.Log10(Math.Max(_latestRms, 1e-6));

        // Show -60 dB .. 0 dB as an empty .. full bar.
        LevelMeter.Value = Math.Clamp((db + 60) / 60 * 100, 0, 100);
        LevelText.Text = $"{db:0} dB";

        if (db > -6)
            LevelMeter.Foreground = Brushes.OrangeRed;   // too loud
        else if (db < -30)
            LevelMeter.Foreground = TooQuietBrush;       // too quiet for pictures to decode
        else
            LevelMeter.ClearValue(ForegroundProperty);   // back to the theme's colour

        // Every 2 seconds, pick up a change made in Windows' Sound settings (unless the slider is being moved).
        if (++_levelTicks >= 40)
        {
            _levelTicks = 0;
            if (DateTime.Now - _levelMovedAt > TimeSpan.FromSeconds(3)) ShowRecordingLevel();
        }

        ShowSignal();
        ShowHeard();
        FileText.Text = _fm.Heard is { File: { } fmFile }
            ? $"{fmFile.Name ?? "A picture"}: {fmFile.PiecesReceived} of the {fmFile.SourcePieces} pieces needed"
            : _receiver.FileText;

        // While recording, show how long and how big, and note any callsign heard for the file's name.
        if (_recorder.IsRecording)
        {
            var (length, bytes) = _recorder.Progress;
            RecordText.Text = $"● Recording  ·  {length:h\\:mm\\:ss}  ·  {bytes / 1e6:0.0} MB  " +
                              (_autoRecording ? $"(this picture, from {AutoRecordPolicy.Lead.TotalSeconds:0} seconds before it)" : "(includes the 30 seconds before)");
            if ((_receiver.Callsign ?? _fm.Heard?.Callsign) is { Length: > 0 } call && !_recordingCallsigns.Contains(call)) _recordingCallsigns.Add(call);
        }
        UpdateAutoRecord();   // "Record each picture" (ReceivePage.AutoRecord.cs)
        UpdateKeptButtons();  // another picture may have taken a kept one's place (ReceivePage.WeakSignals.cs)
        if (_browsing is not null) UpdateBrowseText();

        // Sound Windows lost on the way in (each gap is filled with silence so the timing holds),
        // and audio lost because the computer fell far behind (should never happen): say so.
        if (_input.IsRunning)
        {
            string text = $"{_deviceName}  ·  {_input.FormatDescription}";
            if (_clockCorrector is not null)
                text += $"  ·  clock corrected {AppSettings.Correction(AppSettings.Current.InputClock, _listeningTo):+0.0;-0.0} ppm";
            if (_input.Gaps > 0) text += $"  ·  {_input.Gaps} gap{(_input.Gaps == 1 ? "" : "s")} in the sound from Windows (filled)";
            if (_pump.Dropped > 0) text += $"  ·  {_pump.Dropped} chunks of audio lost: the computer is too busy";
            FormatText.Text = text;
            LogLostSound();
        }

        // While a recording plays, show which one and how far along it is.
        if (_player.IsRunning)
            FormatText.Text = $"Playing {_player.FileName}  ·  {_player.Position:m\\:ss} / {_player.Duration:m\\:ss}";
    }

    // ---- frequency readout when pointing at the waterfall ----

    private void OnWaterfallPointerMoved(object? sender, PointerEventArgs e)
    {
        double x = e.GetPosition(Waterfall).X;
        double width = Waterfall.Bounds.Width;
        if (width <= 0) return;

        double hz = Math.Clamp(x / width, 0, 1) * Waterfall.DisplayMaxFrequency;
        // Near a mark, say what it is (within about 3 pixels).
        string? mark = Waterfall.MarkName(hz, 3 * Waterfall.DisplayMaxFrequency / width);
        PointerFrequencyText.Text = mark is null ? $"{hz:0} Hz" : $"{hz:0} Hz ({mark})";
    }

    private void OnWaterfallPointerExited(object? sender, PointerEventArgs e)
    {
        PointerFrequencyText.Text = "";
    }

    // ---- received files ----

    private static string ReceivedFolder => PictureFolders.Received;

    // Digital (HamDRM) and analog SSTV pictures are kept apart, in two folders inside it.
    private static string DigitalFolder => PictureFolders.ReceivedDigital;
    private static string AnalogFolder => PictureFolders.ReceivedAnalog;
    private static string HybridFolder => PictureFolders.ReceivedHybrid;

    /// <summary>What's written on a received picture's website copy. The radio's frequency only when the picture came
    /// through the radio: not from a recording being played, or from This PC's sound (a KiwiSDR in the browser).</summary>
    private RFpix.Upload.StampFacts ReceivedFacts(DateTime when, string mode) =>
        new(when, _fromRecording || RFpix.Audio.PcSound.Is(AppSettings.Current.InputDeviceId) ? null : RFpix.Radio.RadioService.Last?.Hz,
            mode);

    // Whether the sound last processed was a recording's. Not _player.IsRunning: a picture still arriving as a recording
    // ends is finished after the player has stopped.
    private volatile bool _fromRecording;

    // Counts received pictures, so a slow decode can't replace a newer picture on the screen.
    private int _pictureCount;

    private async void ShowReceivedFile(ReceivedFile file, string? callsign, double? quality)
    {
        string from = string.IsNullOrEmpty(callsign) ? "" : $" from {callsign}";
        string savedAs;
        try
        {
            var when = DateTime.Now;
            savedAs = Path.GetFileName(ReceivedFileSaver.Save(file, DigitalFolder, callsign, when));
            // What the Gallery shows about it.
            GalleryIndex.Add(DigitalFolder, new GalleryEntry(savedAs, when, file.Name, string.IsNullOrEmpty(callsign) ? null : callsign,
                file.SentAs ?? file.Settings?.Description, file.ReedSolomonLevel ?? (file.Settings is null ? null : 0), quality,
                file.RepairedPieces, _askedFor.Remove(file.TransportId)));
            SendSupport.RaiseGalleryChanged();
            // A JPEG copy for the website, stamped with the time (Settings, FTP server tab).
            var data = file.Data;
            var facts = ReceivedFacts(when, file.SentAs is null ? "DRM" : "RF-FM+");
            if (PictureFormats.Detect(data) is not null) _ = Task.Run(() => RFpix.Upload.UploadService.SaveCopy(data, facts, PictureKind.Digital));
        }
        catch (Exception ex)
        {
            ShowError($"Received {file.Name}{from}, but couldn't save it to {DigitalFolder}: {ex.Message}");
            return;
        }
        AppLog.Info("Receive", $"Received \"{file.Name}\"{from} ({file.Data.Length:N0} bytes): saved as \"{savedAs}\".");
        if (!string.IsNullOrEmpty(callsign))
            LastPicture = new(callsign, DateTime.UtcNow, Digital: true, file.SentAs is null ? "HamDRM" : "RF-FM+",
                              quality is double q && file.Problem is null ? RFpix.Logbook.Reports.Digital(q) : null);
        if (file.Problem is not null) ShowError($"{file.Name}: {file.Problem}");
        string caption = $"{file.Name}{from}  ·  {DateTime.Now:HH:mm}\nSaved as \"{savedAs}\"";
        int number = ++_pictureCount;

        // Decoded in the background (a big picture takes a moment), its size checked first: it comes off the air from anyone
        // (code review, Dec 23, 2026: JPEG, PNG, GIF and BMP used to be opened here unchecked).
        Bitmap? bitmap = null;
        string? why = null;
        if (PictureFormats.IsShown(file.Data))
        {
            try
            {
                var picture = await Task.Run(() => Pictures.Decode(file.Data));
                bitmap = Bitmaps.From(picture);
            }
            catch (Exception ex)
            {
                why = ex is PictureException ? ex.Message
                    : $"This {PictureFormats.Detect(file.Data)?.DisplayName() ?? "kind of"} picture can't be shown.";
            }
        }
        else why = "It isn't a picture RFpix can show.";

        if (number != _pictureCount)
        {
            bitmap?.Dispose();   // a newer picture arrived while this one was decoded
            return;
        }
        if (bitmap is not null)
        {
            ShowLive(bitmap);   // ReceivePage.WeakSignals.cs: not over an earlier picture being looked at
            LiveCaption = caption;
        }
        else
        {
            LiveCaption = $"{caption}\n{why}";
        }
    }

    private async void OnOpenTestResultsClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            var launcher = TopLevel.GetTopLevel(this)?.Launcher;
            if (!File.Exists(TestResults.LogPath)) { ShowError("No test transmissions have been received yet."); return; }
            if (launcher is not null) await launcher.LaunchFileInfoAsync(new FileInfo(TestResults.LogPath));
        }
        catch (Exception ex)
        {
            ShowError($"Couldn't open {TestResults.LogPath}: {ex.Message}");
        }
    }

    private async void OnOpenFolderClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(ReceivedFolder);
            var launcher = TopLevel.GetTopLevel(this)?.Launcher;
            if (launcher is not null) await launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(ReceivedFolder));
        }
        catch (Exception ex)
        {
            ShowError($"Couldn't open {ReceivedFolder}: {ex.Message}");
        }
    }

    // ---- for Log QSO (TX/RX page) ----

    /// <summary>The last picture received whose sender is known, or null. Setting it tells the contact (Dec 12, 2026): with
    /// none yet, the sender becomes it; else, if it's the contact's call, its start.</summary>
    public RFpix.Logbook.LastPicture? LastPicture
    {
        get => _lastPicture;
        private set
        {
            _lastPicture = value;
            Latest = value;
            if (value is not null) RFpix.Logbook.Contact.Heard(value);
            LastPictureChanged?.Invoke();
        }
    }
    private RFpix.Logbook.LastPicture? _lastPicture;

    /// <summary>The last picture received with a known sender, on any Receive tab (the Send tab's suggested report).</summary>
    public static RFpix.Logbook.LastPicture? Latest { get; private set; }
    public static event Action? LastPictureChanged;

    // ---- the picture viewer ----

    private PictureViewerWindow? _viewer;

    /// <summary>Double-click the picture: open the picture viewer, which follows this tab's picture
    /// and caption; if it's open already, bring it to the front.</summary>
    private void OnPictureDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (_viewer is not null)
        {
            if (_viewer.WindowState == WindowState.Minimized) _viewer.WindowState = WindowState.Normal;
            _viewer.Activate();
            return;
        }
        _viewer = new PictureViewerWindow(PictureImage, PictureCaption);
        _viewer.Closed += (_, _) => _viewer = null;
        _viewer.Show();
        AppLog.Info("Receive", "Picture viewer opened.");
    }

    // ---- messages ----

    private static readonly IBrush ErrorBack = new SolidColorBrush(Color.Parse("#33E5484D")), ErrorEdge = new SolidColorBrush(Color.Parse("#99E5484D"));
    private static readonly IBrush NoteBack = new SolidColorBrush(Color.Parse("#333B82F6")), NoteEdge = new SolidColorBrush(Color.Parse("#993B82F6"));

    private void ShowError(string message)
    {
        AppLog.Error("Receive", message);
        ErrorPanel.Background = ErrorBack;
        ErrorPanel.BorderBrush = ErrorEdge;
        ErrorText.Text = message;
        ErrorText.SetValue(StatusLine.ErrorProperty, message);   // an OK button to clear it
        ErrorPanel.IsVisible = true;
    }

    /// <summary>The same place, in blue: something to do, not something wrong.</summary>
    private void ShowNote(string message)
    {
        AppLog.Info("Receive", message);
        ErrorPanel.Background = NoteBack;
        ErrorPanel.BorderBrush = NoteEdge;
        ErrorText.Text = message;
        ErrorText.SetValue(StatusLine.ErrorProperty, message);   // an OK button to clear it
        ErrorPanel.IsVisible = true;
    }

    private void HideError() => ErrorPanel.IsVisible = false;

    public void Dispose()
    {
        _viewer?.Close();   // closing RFpix: the viewer remembers its place
        _meterTimer.Stop();
        AppSettings.SoundDevicesChanged -= OnSoundDevicesChanged;
        MicrophoneAccess.Answered -= OnMicrophoneAnswered;
        try { _testLog.WriteHeld(); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        if (_recorder.IsRecording) _recorder.Stop(_recordingCallsigns, _autoRecording ? _autoLabel : null);   // closing RFpix: keep what was recorded
        _asking?.Cancel();   // closing RFpix mid-request: stop (Transmission un-keys)
        _output.Dispose();
        _player.Dispose();
        _input.Dispose();
        _pump.Dispose();
    }
}
