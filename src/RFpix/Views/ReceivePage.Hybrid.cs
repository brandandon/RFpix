// ReceivePage.Hybrid.cs - part of ReceivePage (ReceivePage.axaml.cs): RF-Hybrid pictures arriving
// (HybridLiveReceiver). A grainy whole picture shows once enough has arrived and sharpens every few seconds;
// at the end it's saved in the Gallery's digital folder with the sender's callsign and the picture's name.

using Avalonia.Threading;
using RFpix.Diagnostics;
using RFpix.Gallery;
using RFpix.HamDrm;
using RFpix.Hybrid;
using RFpix.Imaging;
using RFpix.Receive;

namespace RFpix.Views;

public partial class ReceivePage
{
    private readonly HybridLiveReceiver _hybrid = new();   // RF-Hybrid, RFpix's HF picture mode
    private HybridMode? _hybridMode;                        // the RF-Hybrid picture arriving
    private double? _hybridFirstShare;                      // how much had arrived when it first showed

    // What the RF-Hybrid boxes show: the picture arriving, or the last one until the next picture starts.
    private string _hybridBoxSpeed = "", _hybridBoxFrom = "";
    private HybridMode? _hybridBoxMode;
    private double? _hybridBoxQuality, _hybridBoxShare;

    /// <summary>The RF-Hybrid boxes (from ShowSignal): live while a picture arrives, then its last details.</summary>
    private void ShowHybridBoxes(HybridHeard? now)
    {
        if (now is not null)
        {
            _hybridBoxMode = now.Mode;
            _hybridBoxSpeed = now.Mode.Name;
            _hybridBoxShare = now.Share;
        }
        HybridSpeedText.Text = _hybridBoxSpeed.Length > 0 ? _hybridBoxSpeed : Empty;
        HybridArrivedText.Text = _hybridBoxShare is double share ? $"{share * 100:0}%" : Empty;
        HybridQualityText.Text = _hybridBoxQuality is double q ? $"{q:0} dB" : Empty;
        // An estimate of its P report from the Quality (plan item 1, Dan, Dec 5, 2026), cleared when the next picture starts.
        HybridPText.Text = _hybridBoxQuality is double q2 && _hybridBoxMode is { } m ? $"about {HybridEstimate.P(m, q2)}" : Empty;
        HybridFromText.Text = _hybridBoxFrom.Length > 0 ? _hybridBoxFrom : Empty;
    }

    /// <summary>Hooks up the RF-Hybrid receiver's events (from the constructor).</summary>
    private void WireHybrid()
    {
        _hybrid.Started += mode => Dispatcher.UIThread.Post(() => ShowHybridStart(mode));
        _hybrid.Progress += (r, share) => Dispatcher.UIThread.Post(() => ShowHybridProgress(r, share));
        _hybrid.Finished += (mode, r) => Dispatcher.UIThread.Post(() => ShowHybridPicture(mode, r));
        _hybrid.Note += note => AppLog.Info("Receive", note);   // how the search and decodes go (Dec 20, 2026)
    }

    /// <summary>An RF-Hybrid test (18 to 20) scored against RFpix's own copy, or a transmission that didn't come
    /// through: shown with the test results and added to the test log.</summary>
    private void ReportHybridTest(HybridMode mode, HybridReception? r)
    {
        if (HybridTestResults.Recognise(mode, r, _hybridFirstShare, DateTime.Now) is not { } result)
        {
            TestPanel.IsVisible = false;   // not a test: the last test's result goes (Dec 12, 2026)
            return;
        }
        try { HybridTestResults.Append(result); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowError($"Couldn't add it to the test log ({ex.Message}). Is the file open in Excel?");
        }
        AppLog.Info("Receive", result.Text);
        TestResultText.Text = $"{result.Text}  ·  at {DateTime.Now:HH:mm}";
        TestPanel.IsVisible = true;
    }

    private void ShowHybridStart(HybridMode mode)
    {
        ++_pictureCount;   // a HamDRM picture still being decoded won't replace this one
        _hybridMode = mode;
        _hybridFirstShare = null;
        _hybridBoxMode = mode;
        _hybridBoxSpeed = mode.Name;
        _hybridBoxFrom = "";
        _hybridBoxQuality = null;
        _hybridBoxShare = 0;
        LiveCaption = $"Receiving RF-Hybrid: {mode.Name} ({mode.Width} × {mode.Height}). The picture shows once about a quarter has arrived, then sharpens.";
        AppLog.Info("Receive", $"RF-Hybrid {mode.Name} arriving.");
    }

    private void ShowHybridProgress(HybridReception r, double share)
    {
        if (r.Picture is not { } picture || _hybridMode is not { } mode) return;
        _hybridFirstShare ??= share;
        _hybridBoxQuality = r.SnrDb;
        if (r.Callsign.Length > 0) _hybridBoxFrom = r.Callsign;
        ShowLive(Bitmaps.From(picture));   // ReceivePage.WeakSignals.cs: not over an earlier picture being looked at
        string from = r.Callsign.Length > 0 ? $" from {r.Callsign}" : "";
        LiveCaption = $"Receiving RF-Hybrid: {mode.Name}{from}  ·  {share * 100:0}% arrived, sharpening as the rest comes";
    }

    private async void ShowHybridPicture(HybridMode mode, HybridReception? r)
    {
        ReportHybridTest(mode, r);
        _hybridMode = null;
        if (r?.Picture is not { } picture)
        {
            LiveCaption = $"RF-Hybrid {mode.Name}: the picture didn't come through (its digital part was lost: the signal was too weak).";
            AppLog.Info("Receive", $"RF-Hybrid {mode.Name}: the digital part didn't come through; no picture.");
            return;
        }
        _hybridBoxShare = 1;
        _hybridBoxQuality = r.SnrDb;
        if (r.Callsign.Length > 0) _hybridBoxFrom = r.Callsign;
        ShowLive(Bitmaps.From(picture));   // ReceivePage.WeakSignals.cs: not over an earlier picture being looked at
        var when = DateTime.Now;
        string? from = r.Callsign.Length > 0 ? r.Callsign : null;
        string name = (r.FileName.Length > 0 ? r.FileName : "RF-Hybrid") + ".png";
        string aboutP = $"about {HybridEstimate.P(mode, r.SnrDb)}";   // estimated from the Quality (HybridEstimate)
        string caption = $"RF-Hybrid {mode.Name}  ·  {when:HH:mm}" + (from is null ? "" : $"  ·  from {from}") +
                         $"  ·  quality {r.SnrDb:0} dB, {aboutP}";
        if (from is not null)
            LastPicture = new(from, when.ToUniversalTime(), Digital: false, "RF-Hybrid",
                              RFpix.Logbook.Reports.Hybrid(r.SnrDb, HybridEstimate.P(mode, r.SnrDb)));
        // In their own folder (Dan, Dec 16, 2026; 0.9.1 kept them with the analog pictures).
        var facts = ReceivedFacts(when, "RF-Hybrid", from);
        _ = Task.Run(() => RFpix.Upload.UploadService.SaveCopy(picture, facts, RFpix.Gallery.PictureKind.Hybrid));
        try
        {
            var png = await Task.Run(() => Pictures.EncodePng(picture));
            string savedAs = Path.GetFileName(ReceivedFileSaver.Save(new ReceivedFile(name, png, 0), HybridFolder, from, when));
            GalleryIndex.Add(HybridFolder, new GalleryEntry(savedAs, when, name, from, $"RF-Hybrid  ·  {mode.Name}  ·  {aboutP}", null, r.SnrDb));
            SendSupport.RaiseGalleryChanged();
            LiveCaption = $"{caption}\nSaved as \"{savedAs}\"";
            AppLog.Info("Receive", $"RF-Hybrid {mode.Name}" + (from is null ? "" : $" from {from}") +
                                   $", \"{r.FileName}\", quality {r.SnrDb:0} dB ({aboutP}, estimated): saved as \"{savedAs}\".");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PictureException)
        {
            ShowError($"Received an RF-Hybrid picture ({mode.Name}), but couldn't save it to {HybridFolder}: {ex.Message}");
        }
    }
}
