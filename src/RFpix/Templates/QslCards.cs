// QslCards.cs - your QSL cards (0.9.0, designed with Dan, Dec 8, 2026): up to four, each a template with its own
// background, sent as the last picture of a QSO with the contact filled in (their call, the UTC time, frequency,
// band, mode and report). Kept as files in Documents\RFpix\Templates\QSL cards, apart from the overlay templates.
//
// A card is designed at 1280 x 992: the 640 x 496 shape (1.29), in the middle of every fixed mode's shape (1.25 for
// Martin and Scottie, 1.33 for Robot, DD20 and B/W). It's never stretched to fit a mode: it's filled to the mode's frame
// and the overhang trimmed, centred, at most about 3%. Text inside the safe area (5% in from each edge) is never
// cut off. A background picture of any other shape is fitted once, in the editor: zoomed and dragged into the frame.

using System.Runtime.InteropServices;
using System.Text.Json;
using RFpix.Imaging;
using SkiaSharp;

namespace RFpix.Templates;

public static class QslCards
{
    public const int Width = 1280, Height = 992;
    public const int Most = 4;
    /// <summary>The safe area's margin, as a share of the card: text inside it shows in every mode.</summary>
    public const double SafeMargin = 0.05;
    public const double MaxZoom = 4;

    public static string DefaultFolder => System.IO.Path.Combine(TemplateStore.DefaultFolder, "QSL cards");

    /// <summary>Your cards, sorted by name. A damaged file is skipped.</summary>
    public static List<OverlayTemplate> All(string? folder = null)
    {
        folder ??= DefaultFolder;
        var cards = new List<OverlayTemplate>();
        if (!Directory.Exists(folder)) return cards;
        foreach (var path in Directory.EnumerateFiles(folder, "*" + TemplateStore.Extension))
        {
            try
            {
                var c = OverlayTemplate.FromJson(File.ReadAllText(path));
                c.Qsl = true;
                c.Path = path;
                WithLogItems(c);
                cards.Add(c);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        }
        return cards.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static OverlayTemplate? Find(string? name, string? folder = null) =>
        name is null ? null : All(folder).FirstOrDefault(c => c.Name == name);

    /// <summary>Saves a card (over its own file, or as a new one: at most <see cref="Most"/>). Names must be new.</summary>
    public static void Save(OverlayTemplate card, string? folder = null)
    {
        string name = card.Name.Trim();
        if (name.Length == 0) throw new ArgumentException("Give the QSL card a name.");
        folder ??= DefaultFolder;
        var others = All(folder).Where(c => c.Path != card.Path).ToList();
        if (others.Any(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"You already have a QSL card called \"{name}\".");
        if (card.Path is null && others.Count >= Most)
            throw new ArgumentException($"You can have up to {Most} QSL cards: delete one first.");
        Directory.CreateDirectory(folder);
        card.Qsl = true;
        card.Name = name;
        string path = card.Path ?? NewPath(folder, name);
        File.WriteAllText(path + ".new", card.ToJson());
        File.Move(path + ".new", path, overwrite: true);
        card.Path = path;
    }

    public static void Delete(OverlayTemplate card)
    {
        if (card.Path is null) return;
        File.Delete(card.Path);
        card.Path = null;
    }

    private static string NewPath(string folder, string name)
    {
        var invalid = System.IO.Path.GetInvalidFileNameChars();
        string stem = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        string path = System.IO.Path.Combine(folder, stem + TemplateStore.Extension);
        for (int n = 2; File.Exists(path); n++) path = System.IO.Path.Combine(folder, $"{stem} ({n}){TemplateStore.Extension}");
        return path;
    }

    /// <summary>A new card to start from, laid out like KD9DD's paper card (Dan, Dec 12, 2026): "73!", your call,
    /// "Confirming QSO with:" their call, the QSO table (Date, UTC, MHz, Mode, RST) and "Pls QSL Tnx", black on white,
    /// large enough to read in a 320 × 256 analog frame. The other log items are there, switched off.</summary>
    public static OverlayTemplate Starter(string name)
    {
        var card = new OverlayTemplate
        {
            Name = name, Qsl = true, BackgroundColor = "#FFFFFF",
            Items =
            {
                Ink(new() { Kind = OverlayKind.Text, X = 0.06, Y = 0.05, Width = 0.88, Height = 0.2, Text = "73!", Size = 0.17, Align = OverlayAlign.Center }),
                Ink(new() { Kind = OverlayKind.Text, X = 0.06, Y = 0.24, Width = 0.88, Height = 0.09, Text = "de %me", Size = 0.065, Align = OverlayAlign.Center }),
                Ink(new() { Kind = OverlayKind.Text, Field = QslField.QsoWith, Label = "Confirming QSO with:", X = 0.08, Y = 0.36, Width = 0.84, Height = 0.12, Size = 0.075 }),
                Ink(new() { Kind = OverlayKind.Table, X = 0.06, Y = 0.51, Width = 0.88, Height = 0.27, Columns = QsoColumn.Defaults(),
                            Fill = "#FFFFFF", Opacity = 0, LineColor = "#000000", Thickness = 0.005 }),
                Ink(new() { Kind = OverlayKind.Text, X = 0.06, Y = 0.83, Width = 0.88, Height = 0.11, Text = "Pls QSL Tnx", Size = 0.075, Align = OverlayAlign.Center }),
            },
        };
        return WithLogItems(card);
    }

    // Black letters with no outline (the starter card is black on white).
    private static OverlayItem Ink(OverlayItem item)
    {
        item.Color = "#000000";
        item.OutlineColor = null;
        return item;
    }

    /// <summary>Gives a card every locked log item it lacks, switched off (Dec 12, 2026): a card made before them keeps its
    /// look, and its %codes still fill in; the new items wait in the editor's list to be switched on and placed. They take
    /// their letters' look from the card's first text.</summary>
    public static OverlayTemplate WithLogItems(OverlayTemplate card)
    {
        var look = card.Items.FirstOrDefault(i => i.Kind == OverlayKind.Text && i.Field is null);
        OverlayItem Styled(OverlayItem item)
        {
            if (look is null) return item;
            item.Font = look.Font; item.Color = look.Color; item.OutlineColor = look.OutlineColor; item.Outline = look.Outline;
            item.Shadow = look.Shadow; item.Bold = look.Bold;
            return item;
        }
        if (!card.Items.Any(i => i.Kind == OverlayKind.Table))
            card.Items.Add(Styled(new() { Kind = OverlayKind.Table, X = 0.06, Y = 0.51, Width = 0.88, Height = 0.27, Columns = QsoColumn.Defaults(),
                                          Fill = "#000000", Opacity = 0, LineColor = look?.Color ?? "#FFFFFF", Thickness = 0.005, Off = true }));
        var places = new Dictionary<QslField, (double Y, string Label)>
        {
            [QslField.QsoWith] = (0.36, "Confirming QSO with:"), [QslField.Name] = (0.36, "Name:"),
            [QslField.RstReceived] = (0.45, "Your report:"), [QslField.Grid] = (0.45, "Grid:"), [QslField.Comment] = (0.785, ""),
        };
        foreach (var (field, (y, label)) in places)
        {
            if (card.Items.Any(i => i.Field == field)) continue;
            bool right = field is QslField.Name or QslField.Grid;
            card.Items.Add(Styled(new() { Kind = OverlayKind.Text, Field = field, Label = label, Off = true, Size = 0.06,
                                          X = right ? 0.55 : 0.08, Y = y, Width = field == QslField.Comment ? 0.84 : right ? 0.37 : 0.45,
                                          Height = 0.08, Align = right ? OverlayAlign.Right : OverlayAlign.Left }));
        }
        return card;
    }

    // ---- the background ----

    /// <summary>The card's background at 1280 x 992: its picture zoomed and placed as set, or its plain colour.</summary>
    public static DecodedPicture Background(OverlayTemplate card)
    {
        var info = new SKImageInfo(Width, Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(info);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColor.TryParse(card.BackgroundColor, out var colour) ? colour : new SKColor(0x1E, 0x3A, 0x5F));
            var picture = Decode(card.BackgroundData);
            if (picture is not null)
            {
                var (vw, vh) = ViewSize(picture.Width, picture.Height, card.BackgroundZoom);
                var (cx, cy) = Centre(card.BackgroundX, card.BackgroundY, vw, vh);
                var from = SKRect.Create((float)((cx - vw / 2) * picture.Width), (float)((cy - vh / 2) * picture.Height),
                                         (float)(vw * picture.Width), (float)(vh * picture.Height));
                using var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true };
                canvas.DrawBitmap(picture, from, SKRect.Create(Width, Height), paint);
            }
            canvas.Flush();
        }
        var bgra = new byte[Width * Height * 4];
        Marshal.Copy(bitmap.GetPixels(), bgra, 0, bgra.Length);
        for (int i = 3; i < bgra.Length; i += 4) bgra[i] = 255;
        return new DecodedPicture(Width, Height, bgra);
    }

    /// <summary>How much of a background picture shows on the card, as shares of its width and height: it covers the
    /// card's shape at zoom 1 (trimming the picture's own overhang), less when zoomed in.</summary>
    public static (double W, double H) ViewSize(int pictureWidth, int pictureHeight, double zoom)
    {
        double card = (double)Width / Height, picture = (double)pictureWidth / pictureHeight;
        zoom = Math.Clamp(zoom, 1, MaxZoom);
        return picture > card ? (card / picture / zoom, 1 / zoom) : (1 / zoom, picture / card / zoom);
    }

    /// <summary>The view's centre kept so the view stays inside the picture.</summary>
    public static (double X, double Y) Centre(double x, double y, double viewW, double viewH) =>
        (Math.Clamp(x, viewW / 2, 1 - viewW / 2), Math.Clamp(y, viewH / 2, 1 - viewH / 2));

    /// <summary>Drags the background by (dx, dy), in shares of the card: the picture follows the pointer.</summary>
    public static void Pan(OverlayTemplate card, double dx, double dy)
    {
        var picture = Decode(card.BackgroundData);
        if (picture is null) return;
        var (vw, vh) = ViewSize(picture.Width, picture.Height, card.BackgroundZoom);
        (card.BackgroundX, card.BackgroundY) = Centre(card.BackgroundX - dx * vw, card.BackgroundY - dy * vh, vw, vh);
    }

    // The last background decoded, kept: dragging it in the editor draws the card many times a second.
    private static readonly object CacheLock = new();
    private static string? _cachedData;
    private static SKBitmap? _cached;

    /// <summary>The background picture (shared: don't dispose it), or null for none or a damaged one.</summary>
    private static SKBitmap? Decode(string? data)
    {
        if (string.IsNullOrEmpty(data)) return null;
        lock (CacheLock)
        {
            if (ReferenceEquals(data, _cachedData) || data == _cachedData) return _cached;
            SKBitmap? bitmap = null;
            try { bitmap = SKBitmap.Decode(Convert.FromBase64String(data)); }
            catch (Exception ex) when (ex is FormatException or ArgumentException) { }   // damaged, or not a picture
            // The earlier one isn't disposed: another page may be drawing its card with it at this moment, and
            // drawing a disposed picture stops RFpix. It goes when nothing uses it any more.
            (_cachedData, _cached) = (data, bitmap);
            return bitmap;
        }
    }

    /// <summary>The longest side a background picture is kept at (twice the card's): enough to zoom in a little.</summary>
    public const int BackgroundSide = 2560;

    /// <summary>A picture file's bytes as a card background: made no bigger than <see cref="BackgroundSide"/> and kept as
    /// a JPEG (photos stay small in the card's file); null if it isn't a picture.</summary>
    public static string? ImportBackground(byte[] file)
    {
        SKBitmap? decoded;
        try { decoded = SKBitmap.Decode(file); }
        catch (ArgumentException) { return null; }   // SkiaSharp throws for a file it can't read
        using var picture = decoded;
        if (picture is null) return null;
        double scale = Math.Min(1, (double)BackgroundSide / Math.Max(picture.Width, picture.Height));
        using var sized = scale < 1
            ? picture.Resize(new SKImageInfo((int)Math.Round(picture.Width * scale), (int)Math.Round(picture.Height * scale)), SKFilterQuality.High)
            : picture.Copy();
        if (sized is null) return null;
        using var image = SKImage.FromBitmap(sized);
        using var jpeg = image.Encode(SKEncodedImageFormat.Jpeg, 90);
        return Convert.ToBase64String(jpeg.ToArray());
    }

    /// <summary>A QSL card drawn for showing (a tile, the editor): its background with its items, filled in with <paramref name="fields"/>.</summary>
    public static DecodedPicture Drawn(OverlayTemplate card, TemplateFields fields) =>
        OverlayRenderer.Draw(Background(card), card, fields);
}
