// ReceivePage.WeakSignals.cs - part of ReceivePage (ReceivePage.axaml.cs): "Weak signals", how weak analog pixels are
// drawn (chosen by Dan, Nov 28, 2026, from his recordings beside MMSSTV's copies): Shorter guessing (to start with),
// Own share or No smoothing. New pictures follow the choice. The last few analog pictures are kept with their
// measurements, so one can be drawn again another way in a split second, even while the next picture arrives:
// "‹ Earlier" and "Later ›" step through them, and changing Weak signals redraws the one shown, replacing its copy
// in the Gallery (and its website copy, if that hasn't been uploaded yet).

using Avalonia.Interactivity;
using RFpix.Analog;
using RFpix.Diagnostics;
using RFpix.Imaging;
using RFpix.Settings;

namespace RFpix.Views;

public partial class ReceivePage
{
    /// <summary>An analog picture received, kept so it can be drawn again.</summary>
    private sealed class KeptAnalog(SstvPicture picture, string caption)
    {
        public SstvPicture Picture { get; } = picture;
        public DecodedPicture Shown { get; set; } = picture.Picture;
        public AnalogDrawing Drawing { get; set; } = picture.Drawing;
        public string Caption { get; set; } = caption;           // the caption's first line
        public string Note { get; set; } = "";                   // "Saved as …", or why it wasn't
        public string? GalleryPath { get; set; }                 // its file in the Gallery, if it was kept there
        public Task<string?>? WebsiteCopy { get; set; }          // its website copy being made, if one was
        public RFpix.Upload.StampFacts? Facts { get; set; }      // what that copy says about it
        public DateTime At { get; } = DateTime.Now;
        public object? Bitmap { get; set; }                      // what's on the screen for it
    }

    /// <summary>How many recent analog pictures are kept (a few MB each).</summary>
    internal const int KeptPictures = 5;

    private readonly List<KeptAnalog> _kept = new();
    private bool _settingWeakBox;    // the box set by the code, not changed by hand

    // What the screen shows as pictures arrive (the picture arriving, or the last one received), and its caption.
    // While an earlier picture is being looked at (‹ Earlier; asked by Dan, Nov 28, 2026: to redraw it while the
    // next one arrives), they're kept here, and the earlier picture stays until Later › goes back past the newest.
    private object? _liveImage;
    private string _liveCaption = "";
    private KeptAnalog? _browsing;   // the earlier picture on the screen, or null: the screen follows what arrives

    internal static readonly string[] DrawingNames = { "Shorter guessing", "Own share", "No smoothing" };

    /// <summary>Sets up Weak signals (from the constructor).</summary>
    private void SetUpWeakSignals()
    {
        WeakBox.ItemsSource = DrawingNames;
        SetWeakBox(AppSettings.Current.AnalogDrawing);
        UpdateKeptButtons();
    }

    private void SetWeakBox(AnalogDrawing drawing)
    {
        _settingWeakBox = true;
        WeakBox.SelectedIndex = Math.Clamp((int)drawing, 0, DrawingNames.Length - 1);
        _settingWeakBox = false;
    }

    /// <summary>A picture arriving or received: on the screen, unless an earlier one is being looked at.</summary>
    private void ShowLive(Avalonia.Media.IImage image)
    {
        var old = _liveImage as IDisposable;
        _liveImage = image;
        if (_browsing is null)
        {
            PictureImage.Source = image;
            PicturePlaceholder.IsVisible = false;
        }
        else UpdateBrowseText();
        if (!_kept.Any(k => ReferenceEquals(k.Bitmap, old))) old?.Dispose();   // (a kept one is disposed when dropped)
    }

    /// <summary>The caption of what arrives: under the picture, unless an earlier one is being looked at.</summary>
    private string LiveCaption
    {
        set
        {
            _liveCaption = value;
            if (_browsing is null) PictureCaption.Text = value;
            else UpdateBrowseText();
        }
    }

    /// <summary>A finished analog picture (from ShowAnalogPicture, once ShowLive has it): kept, the oldest dropped
    /// beyond <see cref="KeptPictures"/>.</summary>
    private KeptAnalog KeepAnalog(SstvPicture picture, string caption, bool onScreen = true)
    {
        var kept = new KeptAnalog(picture, caption) { Bitmap = onScreen ? _liveImage : null };
        _kept.Add(kept);
        if (_kept.Count > KeptPictures)
        {
            var dropped = _kept[0];
            _kept.RemoveAt(0);
            if (!ReferenceEquals(dropped.Bitmap, _liveImage) && !ReferenceEquals(dropped.Bitmap, PictureImage.Source))
                (dropped.Bitmap as IDisposable)?.Dispose();
        }
        if (_browsing is null && onScreen) SetWeakBox(kept.Drawing);
        UpdateKeptButtons();
        UpdateBrowseText();
        return kept;
    }

    /// <summary>An FSK ID just after a picture: its sender, in the kept picture's caption too.</summary>
    private void NoteKeptSender(string call)
    {
        if (_kept.Count == 0 || DateTime.Now - _kept[^1].At > TimeSpan.FromSeconds(20)) return;
        var last = _kept[^1];
        if (!last.Caption.Contains("  ·  from ")) last.Caption += $"  ·  from {call}";
        // The website copy was made as the picture ended, before the ID: with the callsign to be written on it,
        // it's made again, if it's still waiting to be uploaded.
        if (last.Facts is { Callsign: null } facts)
        {
            last.Facts = facts with { Callsign = call };
            if (AppSettings.Current.Upload.StampCallsign) _ = RedoWebsiteCopy(last, last.Shown);
        }
    }

    private static async Task RedoWebsiteCopy(KeptAnalog kept, DecodedPicture picture)
    {
        if (kept.WebsiteCopy is not { } making || await making is not { } copy || kept.Facts is not { } facts) return;
        bool replaced = await Task.Run(() => RFpix.Upload.UploadService.ReplaceCopy(copy, picture, facts));
        AppLog.Info("Receive", replaced ? $"Its website copy {Path.GetFileName(copy)} replaced before uploading."
                                        : "Its website copy was uploaded already: the website keeps it as it was.");
    }

    /// <summary>The kept picture on the screen: the earlier one being looked at, or the newest if the screen
    /// still shows it as it arrived.</summary>
    private KeptAnalog? KeptOnScreen() =>
        _browsing ?? (_kept.Count > 0 && ReferenceEquals(PictureImage.Source, _kept[^1].Bitmap) ? _kept[^1] : null);

    private void UpdateKeptButtons()
    {
        int at = _browsing is { } b ? Math.Max(0, _kept.IndexOf(b))
               : KeptOnScreen() is { } k ? _kept.IndexOf(k) : _kept.Count;
        EarlierButton.IsEnabled = at > 0;
        LaterButton.IsEnabled = _browsing is not null;
    }

    private void UpdateBrowseText()
    {
        if (_browsing is null) { BrowseText.IsVisible = false; return; }
        string arriving = _sstv.Receiving is not null || _fm.Heard is not null || _receiver.Heard is { Fac: not null }
            ? $"Now: {_liveCaption.Split('\n')[0]}. " : "";
        BrowseText.Text = $"Showing an earlier picture. {arriving}Later › goes back to the pictures as they arrive.";
        BrowseText.IsVisible = true;
    }

    private void OnEarlierClick(object? sender, RoutedEventArgs e)
    {
        int at = _browsing is { } b ? _kept.IndexOf(b) - 1
               : KeptOnScreen() is { } k ? _kept.IndexOf(k) - 1 : _kept.Count - 1;
        if (at >= 0 && at < _kept.Count) Browse(_kept[at]);
    }

    private void OnLaterClick(object? sender, RoutedEventArgs e)
    {
        if (_browsing is not { } b) return;
        int at = _kept.IndexOf(b) + 1;
        // Past the newest, or onto the newest while the screen would still show it: back to what arrives.
        bool newestLive = at == _kept.Count - 1 && ReferenceEquals(_kept[^1].Bitmap, _liveImage);
        if (at <= 0 || at >= _kept.Count || newestLive) BackToLive();
        else Browse(_kept[at]);
    }

    /// <summary>Shows an earlier picture, and keeps it on the screen until Later › goes back.</summary>
    private void Browse(KeptAnalog kept)
    {
        var old = PictureImage.Source;
        var bitmap = Bitmaps.From(kept.Shown);
        PictureImage.Source = bitmap;
        PicturePlaceholder.IsVisible = false;
        if (_browsing is { } was && !ReferenceEquals(was, kept) && ReferenceEquals(old, was.Bitmap)) (old as IDisposable)?.Dispose();
        if (kept.Bitmap is IDisposable stale && !ReferenceEquals(stale, _liveImage) && !ReferenceEquals(stale, old)) stale.Dispose();
        kept.Bitmap = bitmap;
        _browsing = kept;
        PictureCaption.Text = KeptCaption(kept);
        SetWeakBox(kept.Drawing);
        UpdateKeptButtons();
        UpdateBrowseText();
    }

    /// <summary>Back to the pictures as they arrive.</summary>
    private void BackToLive()
    {
        var was = _browsing;
        _browsing = null;
        var old = PictureImage.Source;
        PictureImage.Source = _liveImage as Avalonia.Media.IImage;
        PicturePlaceholder.IsVisible = _liveImage is null;
        PictureCaption.Text = _liveCaption;
        if (was is not null && ReferenceEquals(old, was.Bitmap) && !ReferenceEquals(old, _liveImage)) { (old as IDisposable)?.Dispose(); was.Bitmap = null; }
        SetWeakBox(KeptOnScreen()?.Drawing ?? AppSettings.Current.AnalogDrawing);
        UpdateKeptButtons();
        UpdateBrowseText();
    }

    private string KeptCaption(KeptAnalog kept) =>
        $"{kept.Caption}\n{kept.Note}" + (_kept.Count > 1 && _kept.Contains(kept) ? $"  ·  picture {_kept.IndexOf(kept) + 1} of the last {_kept.Count}" : "") +
        $"  ·  weak signals: {DrawingNames[(int)kept.Drawing].ToLowerInvariant()}";

    private async void OnWeakChanged(object? sender, Avalonia.Controls.SelectionChangedEventArgs e)
    {
        if (_settingWeakBox || WeakBox.SelectedIndex < 0) return;
        var drawing = (AnalogDrawing)WeakBox.SelectedIndex;
        if (AppSettings.Current.AnalogDrawing != drawing)
        {
            AppSettings.Current.AnalogDrawing = drawing;   // new pictures (read as each starts)
            AppSettings.Current.Save();
            AppLog.Info("Receive", $"Weak signals: {DrawingNames[(int)drawing]} for analog pictures from now on.");
        }
        // The picture on the screen, drawn again that way.
        if (KeptOnScreen() is not { } kept || kept.Drawing == drawing || kept.Picture.Redraw is not { } redraw) return;
        DecodedPicture picture;
        try { picture = await Task.Run(() => redraw(drawing)); }
        catch (Exception ex)   // (it shouldn't happen; but a picture can't be drawn again then)
        {
            ShowError($"Couldn't draw the picture again: {ex.Message}");
            return;
        }
        kept.Shown = picture;
        kept.Drawing = drawing;
        var bitmap = Bitmaps.From(picture);
        if (ReferenceEquals(_browsing, kept))   // the earlier picture being looked at
        {
            var old = PictureImage.Source as IDisposable;
            PictureImage.Source = bitmap;
            if (!ReferenceEquals(old, _liveImage)) old?.Dispose();
            kept.Bitmap = bitmap;
            PictureCaption.Text = KeptCaption(kept);
        }
        else if (ReferenceEquals(kept.Bitmap, _liveImage))   // the newest, still on the screen as it arrived
        {
            kept.Bitmap = bitmap;
            ShowLive(bitmap);
            LiveCaption = KeptCaption(kept);
        }
        else bitmap.Dispose();   // gone from the screen meanwhile: drawn again next time it's shown
        UpdateKeptButtons();
        AppLog.Info("Receive", $"Analog SSTV {kept.Picture.Mode.Name} from {kept.Picture.Ended:HH:mm} drawn again: weak signals {DrawingNames[(int)drawing].ToLowerInvariant()}.");
        await SaveRedrawn(kept, picture);
    }

    /// <summary>The picture drawn again replaces its copy in the Gallery, and its website copy if that's still
    /// waiting to be uploaded.</summary>
    private async Task SaveRedrawn(KeptAnalog kept, DecodedPicture picture)
    {
        if (kept.GalleryPath is { } path)
        {
            try
            {
                var png = await Task.Run(() => Pictures.EncodePng(picture));
                await Task.Run(() => File.WriteAllBytes(path, png));
                SendSupport.RaiseGalleryChanged();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PictureException)
            {
                ShowError($"Drew the picture again, but couldn't replace \"{Path.GetFileName(path)}\" in the Gallery: {ex.Message}");
            }
        }
        await RedoWebsiteCopy(kept, picture);
    }
}
