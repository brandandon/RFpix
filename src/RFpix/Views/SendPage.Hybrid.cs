// SendPage.Hybrid.cs - part of SendPage (SendPage.axaml.cs): RF-Hybrid, RFpix's HF picture mode (src/RFpix/Hybrid).
// On this page it works like analog SSTV: each speed has a fixed size and time, the picture is fitted into its
// frame (Fill or Whole, shared with analog), and the CW ID after it is its own setting, ticked to start with. A Video ID
// ("RF-Hybrid" on the waterfall) can go before it (HybridVideoId; its own setting, unticked to start with).
// It's for HF, so the repeater time-out and lead-in are hidden and not used.

using Avalonia.Media;
using RFpix.Hybrid;
using RFpix.Imaging;
using RFpix.Send;
using RFpix.Settings;

namespace RFpix.Views;

public partial class SendPage
{
    private HybridMode HybridSpeed => HybridMode.Speeds[Math.Clamp(HybridSpeedBox.SelectedIndex, 0, HybridMode.Speeds.Count - 1)];

    private void OnHybridChanged()
    {
        if (_updating) return;
        AppSettings.Current.HybridSpeed = HybridSpeed.Id;
        AppSettings.Current.HybridCw = HybridCwBox.IsChecked == true;
        AppSettings.Current.HybridVideoId = HybridVideoIdBox.IsChecked == true;
        AppSettings.Current.Save();
        if (_hybrid) ShowHybrid();
    }

    /// <summary>RF-Hybrid: the picture fitted to the speed's frame, and its time on the air.</summary>
    private void ShowHybrid()
    {
        _fitting?.Cancel();
        ++_fitNumber;   // a HamDRM fit still running is no longer wanted
        if (Source is not { } original)   // the picture opened, a QSL card (0.9.0), or a template on black
        {
            ShowNothingToSend();
            return;
        }
        var mode = HybridSpeed;
        _analogPicture = RFpix.Analog.SstvEncoder.Fit(original, mode.Width, mode.Height, whole: FitWhole);
        if (Decorator() is { } decorate) _analogPicture = decorate(_analogPicture);
        var old = SentImage.Source as IDisposable;
        SentImage.Source = SentZoomImage.Source = Bitmaps.From(_analogPicture);
        old?.Dispose();
        NoPictureText.IsVisible = false;
        SentShown(_analogPicture.Width, _analogPicture.Height);
        SentLabel.Text = $"As sent: {mode.Width} × {mode.Height}  ·  RF-Hybrid";
        ApplyZoom();

        int seconds = (int)Math.Ceiling(HybridTime(mode).TotalSeconds);
        EstimateText.Text = $"{Clock(seconds)} on the air";
        EstimateBorder.Background = FitsBrush;
        EstimateText.Foreground = EstimateDetail.Foreground = Brushes.White;
        EstimateDetail.Text = "For HF: no repeater time-out or lead-in";
        EstimateDetail.IsVisible = true;
        SendButton.IsEnabled = true;
        SaveButton.IsEnabled = _sending is null;
    }

    /// <summary>How long the RF-Hybrid sound lasts: the Video ID if ticked, the picture, and the CW if ticked.</summary>
    private TimeSpan HybridTime(HybridMode mode)
    {
        string call = SendSupport.Callsign;
        var time = TimeSpan.FromSeconds(HybridPicture.Length(mode) / (double)HybridPicture.Rate);
        if (HybridVideoIdBox.IsChecked == true) time += HybridVideoId.Time;
        if (HybridCwBox.IsChecked == true && call.Length > 0) time += MorseCode.AfterPictureTime(call);
        return time;
    }

    /// <summary>The RF-Hybrid sound: if ticked, "RF-Hybrid" on the waterfall; the picture, with your callsign and
    /// the picture's name in its digital part; then, if ticked, half a second's pause and your callsign in CW.</summary>
    private Func<float[]> HybridSound(DecodedPicture picture, HybridMode mode)
    {
        string call = SendSupport.Callsign;
        string name = PictureName;
        bool cw = HybridCwBox.IsChecked == true && call.Length > 0;
        bool videoId = HybridVideoIdBox.IsChecked == true;
        return () =>
        {
            var sound = HybridPicture.Transmit(picture, mode, call, name);
            if (videoId) sound = HybridVideoId.Before(sound);
            return cw ? MorseCode.AfterPicture(sound, call) : sound;
        };
    }

    private void SendHybrid()
    {
        ShowHybrid();   // drawn again, so a template's date and time are the sending time's
        if (_analogPicture is not { } picture) return;
        var mode = HybridSpeed;
        string call = SendSupport.Callsign;
        if (SendSupport.Problem(_output, call) is { } problem) { ShowStatus(problem, problem: true); return; }
        if (SendSupport.IsSending) { ShowStatus(AlreadySending, problem: true); return; }
        string? notSaved = SendSupport.RecordSentPicture(picture, $"{PictureName}.jpg", $"RF-Hybrid  ·  {mode.Name}", call, RFpix.Gallery.PictureKind.Hybrid);   // its own kind (Dan, Dec 16)
        Transmit(HybridSound(picture, mode), $"{PictureName} in RF-Hybrid",
                 $"Sent {PictureName} in RF-Hybrid ({mode.Name})." + (notSaved is null ? "" : $" ({notSaved})"),
                 TimeSpan.Zero, after: AfterSending);   // HF: no repeater lead-in
    }
}
