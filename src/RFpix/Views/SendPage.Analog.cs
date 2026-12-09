// SendPage.Analog.cs - part of SendPage (SendPage.axaml.cs): the kind of picture (Analog SSTV, DRM, RF-FM+ or
// RF-Hybrid, with only its own boxes showing), and the analog SSTV picture: the mode, fitting the picture into it,
// and the preview.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using RFpix.Analog;
using RFpix.Audio;
using RFpix.Gallery;
using RFpix.HamDrm;
using RFpix.Imaging;
using RFpix.Radio;
using RFpix.Send;
using RFpix.Settings;
using RFpix.Templates;

namespace RFpix.Views;

public partial class SendPage
{
    // ---- the kind of picture ----

    private SstvModeInfo AnalogMode => SstvModes.All[Math.Clamp(AnalogModeBox.SelectedIndex, 0, SstvModes.All.Count - 1)];

    private RadioButton ModeButton(PictureMode mode) => mode switch
    {
        PictureMode.Analog => AnalogButton,
        PictureMode.Fm => FmButton,
        PictureMode.Hybrid => HybridButton,
        _ => DrmButton,
    };

    /// <summary>The kind picked here (Send as): kept in the settings, which tell the Receive tab too.</summary>
    private void OnSendAsChanged(PictureMode mode)
    {
        if (_updating) return;
        AppSettings.Current.SendSettings = CurrentSettings();   // this kind's boxes as they are, before switching
        AppSettings.Current.SetMode(mode);                      // raises ModeChanged: ShowMode
    }

    /// <summary>The kind of picture: the fields this page works from. RF-Hybrid works like analog here (a fixed
    /// frame for each speed, the picture fitted into it), so _analog is true for both, and _hybrid says which.</summary>
    private void TakeMode(PictureMode mode)
    {
        _hybrid = mode == PictureMode.Hybrid;
        _analog = mode == PictureMode.Analog || _hybrid;
        _fm = mode == PictureMode.Fm;
    }

    /// <summary>The kind of picture was changed (here or on the Receive tab): show it and its boxes, and fit
    /// the picture again.</summary>
    private void ShowMode()
    {
        var mode = AppSettings.Current.Mode;
        bool was = _updating;
        _updating = true;
        TakeMode(mode);
        ModeButton(mode).IsChecked = true;
        ShowSendSettings(AppSettings.Current.SendSettings ?? SendProfile.NetRepeater);
        FillProfiles();
        _updating = was;
        ShowSendAs();
        Refit(auto: true);
    }

    /// <summary>Shows only the boxes for the kind picked (Dan, Dec 4, 2026). DRM: profiles and HamDRM's settings;
    /// RF-FM+: profiles, its speed and the level check; both: the transmit time, size, quality and format, and the
    /// waterfall text buttons. Analog SSTV: its mode; RF-Hybrid: its speed; both: how the picture is fitted. The
    /// repeater time-out and lead-in: always with RF-FM+, with DRM and analog only when Settings > Operator says so
    /// (Dan, Dec 5, 2026), never with RF-Hybrid (it's for HF).</summary>
    private void ShowSendAs()
    {
        IdButton.IsVisible = WfTextButton.IsVisible = WfPicButton.IsVisible = !_analog;
        LevelCheckButton.IsVisible = _fm;   // the level check is RF-FM+ (SendPage.LevelCheck.cs)
        if (!_fm) LevelCheckPanel.IsVisible = false;
        ProfileWrap.IsVisible = !_analog;
        foreach (var box in SettingsWrap.Children) box.IsVisible = !_analog;
        TimeoutPanel.IsVisible = LeadInPanel.IsVisible = RepeaterShown;
        if (!_analog) ShowSignalChoice();   // only the boxes for DRM or RF-FM+
        else FmHint.IsVisible = false;
        FitPanel.IsVisible = _analog;
        AnalogPanel.IsVisible = _analog && !_hybrid;
        HybridPanel.IsVisible = _hybrid;
        TargetRow.IsVisible = DigitalCwBox.IsVisible = SizePanel.IsVisible = QualityPanel.IsVisible = FormatPanel.IsVisible = !_analog;
        if (_analog) ZoomBox.IsChecked = false;
        ZoomBox.IsEnabled = !_analog && _original is not null;
    }

    private void OnAnalogChanged()
    {
        if (_updating) return;
        AppSettings.Current.AnalogMode = AnalogMode.Mode;
        AppSettings.Current.AnalogWhole = WholeButton.IsChecked == true;
        AppSettings.Current.AnalogCw = AnalogCwBox.IsChecked == true;
        AppSettings.Current.Save();
        if (_analog) ShowAnalog();
    }

    /// <summary>Analog SSTV: the picture fitted to the mode's frame, and its time on the air.</summary>
    private void ShowAnalog()
    {
        if (_hybrid) { ShowHybrid(); return; }
        _fitting?.Cancel();
        ++_fitNumber;   // a HamDRM fit still running is no longer wanted
        if (Source is not { } original)   // the picture opened, or a QSL card (0.9.0)
        {
            SendButton.IsEnabled = _sending is not null;
            return;
        }
        var mode = AnalogMode;
        _analogPicture = SstvEncoder.Fit(original, mode, whole: FitWhole);
        if (Decorator() is { } decorate) _analogPicture = decorate(_analogPicture);
        var old = SentImage.Source as IDisposable;
        SentImage.Source = SentZoomImage.Source = Bitmaps.From(_analogPicture);
        old?.Dispose();
        NoPictureText.IsVisible = false;
        SentShown(_analogPicture.Width, _analogPicture.Height);
        SentLabel.Text = $"As sent: {mode.Width} × {mode.Height}  ·  {mode.Name}";
        ApplyZoom();

        var profile = SendingSettings();
        var onAir = AnalogOnAir(mode);
        int seconds = (int)Math.Ceiling(AnalogTime(mode).TotalSeconds);
        EstimateText.Text = $"{Clock(seconds)} on the air";
        bool fits = profile.FitsTimeout(onAir);
        EstimateBorder.Background = fits ? FitsBrush : OverBrush;
        EstimateText.Foreground = EstimateDetail.Foreground = Brushes.White;
        EstimateDetail.Text = !RepeaterShown ? ""   // (no line: the repeater settings are hidden, Settings > Operator)
            : profile.TimeoutSeconds <= 0 ? "No repeater time-out set"
            : fits ? $"Inside the repeater's {Clock(profile.TimeoutSeconds)} time-out"
            : $"Over the repeater's {Clock(profile.TimeoutSeconds)} time-out ({Clock((int)Math.Ceiling(onAir.TotalSeconds))} in all): pick a shorter mode.";
        EstimateDetail.IsVisible = EstimateDetail.Text.Length > 0;
        SendButton.IsEnabled = true;
        SaveButton.IsEnabled = _sending is null;
    }

    /// <summary>How long an analog picture keeps the transmitter on: lead-in, VIS and picture, tail.</summary>
    private TimeSpan AnalogOnAir(SstvModeInfo mode) => AnalogTime(mode) + SendingSettings().Overhead(TimeSpan.Zero);

    /// <summary>How long the analog sound lasts: preamble, VIS, picture, FSK ID, and CW if ticked.</summary>
    private TimeSpan AnalogTime(SstvModeInfo mode)
    {
        string call = SendSupport.Callsign;
        var time = SstvEncoder.Duration(mode, preamble: true, fskId: call);
        if (AnalogCwBox.IsChecked == true && call.Length > 0) time += MorseCode.AfterPictureTime(call);
        return time;
    }

    /// <summary>The analog picture's sound, as MMSSTV sends it: a short preamble, the VIS code, the
    /// picture, and the callsign as an FSK ID; then, if ticked, half a second's pause and the callsign
    /// in CW (the CW button's tone and speed). No waterfall text: that's for Digital only.</summary>
    private Func<float[]> AnalogSound(DecodedPicture picture, SstvModeInfo mode)
    {
        string call = SendSupport.Callsign;
        bool cw = AnalogCwBox.IsChecked == true && call.Length > 0;
        return () =>
        {
            var sound = SstvEncoder.Audio(picture, mode, preamble: true, fskId: call);
            return cw ? MorseCode.AfterPicture(sound, call) : sound;
        };
    }
}
