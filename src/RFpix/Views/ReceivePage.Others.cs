// ReceivePage.Others.cs - part of ReceivePage: a short note when another kind of picture is heard than the one
// listened for ("Analog Signal Detected"), with a Switch button (Dan, Dec 11, 2026). RFpix never switches by itself:
// the operator decides. The note goes when Switch is clicked, the kind is changed another way, listening stops, or
// nothing more of that kind is heard for a minute. The checking can be unticked (Settings > Misc), and pauses by
// itself while the sound processing is behind; the log says each time.

using Avalonia.Interactivity;
using Avalonia.Threading;
using RFpix.Audio;
using RFpix.Diagnostics;
using RFpix.Receive;
using RFpix.Settings;

namespace RFpix.Views;

public partial class ReceivePage
{
    private readonly OtherSignals _others = new();
    private PictureMode? _otherHeard;
    private DispatcherTimer? _otherTimer;

    /// <summary>How long the note stays once that kind is no longer heard.</summary>
    private static readonly TimeSpan OtherNoteTime = TimeSpan.FromMinutes(1);

    /// <summary>From the constructor.</summary>
    private void SetUpOtherSignals()
    {
        _others.Heard += mode => Dispatcher.UIThread.Post(() => ShowOtherSignal(mode));
        AppSettings.ModeChanged += () => Dispatcher.UIThread.Post(HideOtherSignal);
    }

    private bool _othersOff, _othersPaused;   // as last said in the log

    /// <summary>On the sound's thread: the quiet copies of the other kinds' receivers, unless they're unticked or the
    /// processing is behind (Receive/OtherSignals.cs).</summary>
    private void CheckOtherKinds(AudioSamplesEventArgs e, double behind)
    {
        bool watch = AppSettings.Current.WatchOtherModes;
        _others.AddSamples(e.Samples, e.Count, e.SampleRate, AppSettings.Current.Mode, _sstv.HoldNewPictures, watch, behind);
        if (!watch != _othersOff)
        {
            _othersOff = !watch;
            AppLog.Info("Receive", watch ? "Watching for other picture types again."
                                         : "Not watching for other picture types (unticked in Settings > Misc).");
            if (!watch) Dispatcher.UIThread.Post(HideOtherSignal);
        }
        if (watch && _others.Paused != _othersPaused)
        {
            _othersPaused = _others.Paused;
            AppLog.Info("Receive", _othersPaused ? "Watching for other picture types is paused: the sound processing is behind."
                                                 : "Watching for other picture types again: the sound processing has caught up.");
        }
    }

    private void ShowOtherSignal(PictureMode mode)
    {
        if (mode == AppSettings.Current.Mode) return;   // switched meanwhile
        if (_otherHeard != mode)
            AppLog.Info("Receive", $"{OtherSignals.Note(mode)} while listening for {ModeName(AppSettings.Current.Mode)} (not switched).");
        _otherHeard = mode;
        OtherSignalText.Text = "⚠ " + OtherSignals.Note(mode);
        OtherSignalButton.IsEnabled = !SendSupport.IsSending;
        OtherSignalPanel.IsVisible = true;
        _otherTimer ??= new DispatcherTimer { Interval = OtherNoteTime };
        _otherTimer.Tick -= OnOtherTimer;
        _otherTimer.Tick += OnOtherTimer;
        _otherTimer.Stop();
        _otherTimer.Start();   // (heard again: the minute starts over)
    }

    private void OnOtherTimer(object? sender, EventArgs e) => HideOtherSignal();

    private void HideOtherSignal()
    {
        _otherTimer?.Stop();
        _otherHeard = null;
        OtherSignalPanel.IsVisible = false;
    }

    private void OnSwitchToOtherClick(object? sender, RoutedEventArgs e)
    {
        if (_otherHeard is not { } mode || SendSupport.IsSending) return;
        AppLog.Info("Receive", $"Switched to {ModeName(mode)} from the note.");
        HideOtherSignal();
        AppSettings.Current.SetMode(mode);   // the Send tab follows, as when picked under Listening for
    }

    private static string ModeName(PictureMode mode) => mode switch
    {
        PictureMode.Analog => "Analog SSTV",
        PictureMode.Fm => "RF-FM+",
        PictureMode.Hybrid => "RF-Hybrid",
        _ => "DRM",
    };
}
