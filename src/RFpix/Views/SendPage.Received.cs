// SendPage.Received.cs - a template's received picture, picked from thumbnails (Dan, Dec 10, 2026).
//
// The Received picture button shows the chosen picture small, with its sender's callsign and time (its date
// if it isn't from today). Clicking it shows the last 5 pictures received as thumbnails in a row, and an
// "Older…" tile that opens a file picker on the Received folder for any earlier picture. The newest is chosen
// to start with, and each new picture takes over as it arrives, until one is picked by hand (as before).

using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using RFpix.Gallery;
using RFpix.Imaging;

namespace RFpix.Views;

public partial class SendPage
{
    /// <summary>How many of the newest received pictures are offered as thumbnails.</summary>
    public const int ReceivedChoices = 5;

    private const int ThumbnailSide = 168;          // pixels: sharp on a 150% screen at the tiles' 112 × 84
    private const double TileWidth = 112, TileHeight = 84;

    private List<GalleryEntry> _receivedChoices = new();   // the newest received pictures, newest first
    private string? _receivedPicked;                       // the one picked by hand (null: the newest, whatever it is)
    private GalleryEntry? _receivedOlder;                  // one picked by hand with Older… (it may not be among them)
    private string? _receivedShown;                        // the one loaded into _received
    private DecodedPicture? _received;
    private readonly Dictionary<string, (DateTime Written, Bitmap Bitmap)> _receivedThumbnails = new();

    /// <summary>The pop-up with the thumbnails (the button's flyout, in SendPage.axaml).</summary>
    private Flyout ReceivedFlyout => (Flyout)ReceivedButton.Flyout!;

    /// <summary>The received picture chosen now: the one picked by hand, or the newest.</summary>
    private GalleryEntry? ChosenReceived =>
        _receivedPicked is null ? _receivedChoices.FirstOrDefault()
            : _receivedChoices.FirstOrDefault(e => e.FullPath == _receivedPicked) ?? _receivedOlder;

    /// <summary>A received picture's label: its sender's callsign and the time, or the date if it isn't from today.</summary>
    public static (string Call, string When) ReceivedLabel(GalleryEntry entry, DateTime now) =>
        (entry.Callsign is { Length: > 0 } call ? call : "No callsign",
         entry.When.Date == now.Date ? entry.When.ToString("HH:mm") : entry.When.ToString("MMM d"));

    /// <summary>Lists the newest received pictures (keeping the one picked by hand, if it's still there).</summary>
    private void FillReceivedChoices()
    {
        var before = ChosenReceived;
        try
        {
            _receivedChoices = GalleryIndex.List(PictureFolders.AllReceived).Take(ReceivedChoices).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _receivedChoices = new(); }
        if (_receivedPicked is not null && !File.Exists(_receivedPicked)) { _receivedPicked = null; _receivedOlder = null; }
        // One picked by hand that newer pictures have pushed out of the last 5 stays chosen (like one picked with Older…).
        else if (_receivedPicked is not null && _receivedOlder is null && before?.FullPath == _receivedPicked
                 && !_receivedChoices.Any(e => e.FullPath == _receivedPicked))
            _receivedOlder = before;
        ShowReceivedChoice();
        _ = LoadReceivedThumbnailsAsync();
        _ = ShowReceivedAsync(byHand: false);
    }

    /// <summary>The button: the chosen picture, small, with its callsign and time.</summary>
    private void ShowReceivedChoice()
    {
        if (ChosenReceived is { } chosen)
        {
            var (call, when) = ReceivedLabel(chosen, DateTime.Now);
            ReceivedText.Text = $"{call}  {when}";
            ReceivedThumb.Source = _receivedThumbnails.TryGetValue(chosen.FullPath, out var t) ? t.Bitmap : null;
            ReceivedThumb.IsVisible = true;
        }
        else
        {
            ReceivedText.Text = "None received yet";
            ReceivedThumb.Source = null;
            ReceivedThumb.IsVisible = false;
        }
        if (ReceivedFlyout.IsOpen) BuildReceivedTiles();
    }

    /// <summary>The pop-up's tiles: the newest pictures, then Older….</summary>
    private void BuildReceivedTiles()
    {
        ReceivedTiles.Children.Clear();
        var chosen = ChosenReceived;
        var now = DateTime.Now;
        for (int i = 0; i < _receivedChoices.Count; i++)
        {
            var entry = _receivedChoices[i];
            var (call, when) = ReceivedLabel(entry, now);
            var image = new Image { Width = TileWidth, Height = TileHeight, Stretch = Stretch.Uniform,
                                    Source = _receivedThumbnails.TryGetValue(entry.FullPath, out var t) ? t.Bitmap : null };
            var tile = new Button
            {
                Classes = { "ReceivedTile" },
                Content = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        image,
                        new TextBlock { Text = call, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis,
                                        HorizontalAlignment = HorizontalAlignment.Center },
                        new TextBlock { Text = when, FontSize = 12, Opacity = 0.75, HorizontalAlignment = HorizontalAlignment.Center },
                    },
                },
            };
            if (entry.FullPath == chosen?.FullPath) tile.Classes.Add("Selected");
            ToolTip.SetTip(tile, (i == 0 ? "The newest: it follows each new picture as it arrives.\n" : "") +
                                 $"{entry.When:MMM d HH:mm}  ·  {entry.Name ?? entry.File}");
            int index = i;
            tile.Click += (_, _) => PickReceived(index);
            ReceivedTiles.Children.Add(tile);
        }
        if (_receivedChoices.Count == 0)
            ReceivedTiles.Children.Add(new TextBlock { Text = "None received yet.", VerticalAlignment = VerticalAlignment.Center,
                                                       Opacity = 0.75, Margin = new Thickness(6, 0, 12, 0) });
        var older = new Button
        {
            Classes = { "ReceivedTile" },
            Content = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new Border { Width = TileWidth, Height = TileHeight,
                                 Child = new TextBlock { Text = "Older…", FontSize = 16, HorizontalAlignment = HorizontalAlignment.Center,
                                                         VerticalAlignment = VerticalAlignment.Center } },
                    new TextBlock { Text = _receivedOlder is { } o && o.FullPath == chosen?.FullPath ? ReceivedLabel(o, now).Call : "Pick a file",
                                    FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = _receivedOlder is { } o2 && o2.FullPath == chosen?.FullPath ? ReceivedLabel(o2, now).When : " ",
                                    FontSize = 12, Opacity = 0.75, HorizontalAlignment = HorizontalAlignment.Center },
                },
            },
        };
        if (_receivedOlder is not null && _receivedOlder.FullPath == chosen?.FullPath) older.Classes.Add("Selected");
        ToolTip.SetTip(older, "Pick an earlier received picture (or any picture) from a folder.");
        older.Click += OnOlderReceivedClick;
        ReceivedTiles.Children.Add(older);
    }

    /// <summary>One of the newest picked: the first means "the newest", whatever arrives next.</summary>
    private void PickReceived(int index)
    {
        ReceivedFlyout.Hide();
        if (index < 0 || index >= _receivedChoices.Count) return;
        _receivedPicked = index == 0 ? null : _receivedChoices[index].FullPath;
        _receivedOlder = null;
        ShowReceivedChoice();
        _ = ShowReceivedAsync(byHand: true);
    }

    private async void OnOlderReceivedClick(object? sender, RoutedEventArgs e)
    {
        ReceivedFlyout.Hide();
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        IStorageFolder? start = null;
        try { start = await top.StorageProvider.TryGetFolderFromPathAsync(PictureFolders.Received); } catch { }
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Pick a received picture",
            AllowMultiple = false,
            SuggestedStartLocation = start,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Pictures")
                {
                    Patterns = new[] { "*.jpg", "*.jpeg", "*.png", "*.bmp", "*.gif", "*.webp", "*.avif", "*.jp2", "*.j2k" },
                },
                FilePickerFileTypes.All,
            },
        });
        if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path) return;
        _receivedOlder = OlderEntry(path);
        _receivedPicked = _receivedOlder.FullPath;
        ShowReceivedChoice();
        _ = LoadReceivedThumbnailsAsync();
        _ = ShowReceivedAsync(byHand: true);
    }

    /// <summary>What the Gallery knows about a picture picked from a folder (its callsign and time), or what its
    /// name says.</summary>
    internal static GalleryEntry OlderEntry(string path)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(path)) ?? "", file = Path.GetFileName(path);
        try
        {
            if (GalleryIndex.List(folder).FirstOrDefault(e => string.Equals(e.File, file, StringComparison.Ordinal)) is { } listed)
                return listed;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        DateTime written = DateTime.Now;
        try { written = File.GetLastWriteTime(path); } catch (IOException) { }
        return GalleryIndex.FromName(file, written) with { Folder = folder };
    }

    /// <summary>Thumbnails for the pictures offered (and the chosen one), made in the background and kept while
    /// they're offered.</summary>
    private async Task LoadReceivedThumbnailsAsync()
    {
        var wanted = _receivedChoices.Concat(_receivedOlder is null ? Array.Empty<GalleryEntry>() : new[] { _receivedOlder })
                                     .Select(e => e.FullPath).Distinct().ToList();
        foreach (var gone in _receivedThumbnails.Keys.Except(wanted).ToList()) _receivedThumbnails.Remove(gone);
        bool any = false;
        foreach (string path in wanted)
        {
            DateTime written;
            try { written = File.GetLastWriteTimeUtc(path); } catch (IOException) { continue; }
            if (_receivedThumbnails.TryGetValue(path, out var have) && have.Written == written) continue;
            var small = await Task.Run(() => SmallPicture(path));
            if (small is null) continue;
            _receivedThumbnails[path] = (written, Bitmaps.From(small));
            any = true;
        }
        if (any) ShowReceivedChoice();
    }

    private static DecodedPicture? SmallPicture(string path)
    {
        try
        {
            var picture = Pictures.Decode(File.ReadAllBytes(path));
            var (w, h) = PictureScaler.FitLongSide(picture.Width, picture.Height, ThumbnailSide);
            return PictureScaler.Resize(picture, w, h);
        }
        catch (Exception ex) when (ex is PictureException or IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Loads the chosen received picture for the template, and fills in the To callsign.</summary>
    private async Task ShowReceivedAsync(bool byHand)
    {
        var entry = ChosenReceived;
        if (entry?.FullPath == _receivedShown && !byHand) return;
        _receivedShown = entry?.FullPath;
        DecodedPicture? picture = null;
        if (entry is not null)
        {
            try { picture = await Task.Run(() => Pictures.Decode(File.ReadAllBytes(entry.FullPath))); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PictureException) { }
        }
        if (_receivedShown != entry?.FullPath) return;   // another was chosen meanwhile
        _received = picture;
        // Their callsign in the To box: always when picked by hand; otherwise only if the box is
        // empty or still holds the callsign filled in last time (so a typed one isn't lost).
        string to = (ToBox.Text ?? "").Trim().ToUpperInvariant();
        if (entry?.Callsign is { Length: > 0 } call && (byHand || to.Length == 0 || to == _autoTo))
        {
            _autoTo = call.ToUpperInvariant();
            if (to != _autoTo) ToBox.Text = _autoTo;   // (the To box's own change fits the picture again)
        }
        if (_template is not null) Refit(auto: true);
    }
}
