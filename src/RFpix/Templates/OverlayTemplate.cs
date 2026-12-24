// OverlayTemplate.cs - overlay templates: text, boxes and logos drawn on a picture before
// it's sent (a callsign bar, "CQ SSTV NET", "N0ABC de N0CALL  RST 595"...).
//
// Everything is measured as a share of the picture, not in pixels: an item 3% in from the
// left, 86% down, 60% wide and 14% tall, with letters 9% of the picture's height. So one
// template looks the same on a 1280-pixel HamDRM picture and a 320 x 256 Martin 1 frame.
// It's drawn at the size that goes out (after the optimizer, or after fitting to the
// analog mode's frame), so the letters stay sharp.
//
// Text can hold codes filled in when sending (TemplateFields):
//   %me   your callsign        %to    the station you're sending to
//   %name their name           %rst   the signal report (e.g. 595)
//   %date today's date         %time  the time (local), %utc the time in UTC
//   %qth  your grid square (Settings, Operator tab)
//   %qsy  the frequency you're listening on (the Send tab's Listening on box; since 0.8.2)
//   %freq the frequency (MHz, from the radio or the Send tab's Frequency box), %band its band (20m),
//   %mode the mode it goes out in (Scottie 2, DRM, RF-FM+ FM 3, RF-Hybrid DD60); since 0.9.0, for QSL cards
//
// A "received picture" item is a box showing a picture you received (picked on the Send tab,
// the newest to start with), to send it back with your report; it can be cut to a circle.
// A circle (since 0.8.2, Dan, Dec 6) is a round box: fill, fade and see-through as a box, with an
// optional ring; it stays round unless "Keep it round" is unticked, then it fills its rectangle (an oval).
//
// Templates are saved as small files (one each) in Documents\RFpix\Templates, logos and all,
// so they can be copied or shared.
//
// A QSL card (0.9.0, Dan, Dec 8, 2026) is a template with its own background (a picture, or a plain colour), kept in
// Templates\QSL cards (QslCards): the background replaces the picture being sent, at 1280 x 992.
//
// Since Dec 12, 2026 (designed with Dan) a card also has locked log items, filled from the contact (the Send tab's QSL
// details and Log QSO, kept in step): a QSO table (columns such as Date, UTC, MHz, Mode, RST, values underneath), a
// "QSO with" line, and Name, RST received, their grid and a comment. Their values can't be changed in the editor, only
// their place, size, look, labels and headings, and whether each shows (Off). Your own items go on top as before.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RFpix.Templates;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OverlayKind { Text, Box, Image, Border, Received, Circle, Table }

/// <summary>A QSL card's locked log item (Dec 12, 2026): what it shows, filled from the contact.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum QslField { QsoWith, Name, RstReceived, Grid, Comment }

/// <summary>A column of a QSL card's QSO table.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum QsoColumnKind { Date, Utc, Mhz, Band, Mode, RstSent, RstReceived, Name, Grid }

/// <summary>One column of a QSO table: what it shows, its heading, and whether it's shown.</summary>
public sealed class QsoColumn
{
    public QsoColumnKind Kind { get; set; }
    public string Heading { get; set; } = "";
    public bool On { get; set; } = true;
    public QsoColumn Copy() => (QsoColumn)MemberwiseClone();

    /// <summary>Every column, in the table's order: Date, UTC, MHz, Mode and RST on (as on a paper card), the rest off.</summary>
    public static List<QsoColumn> Defaults() => new()
    {
        new() { Kind = QsoColumnKind.Date, Heading = "Date" },
        new() { Kind = QsoColumnKind.Utc, Heading = "UTC" },
        new() { Kind = QsoColumnKind.Mhz, Heading = "MHz" },
        new() { Kind = QsoColumnKind.Band, Heading = "Band", On = false },
        new() { Kind = QsoColumnKind.Mode, Heading = "Mode" },
        new() { Kind = QsoColumnKind.RstSent, Heading = "RST" },
        new() { Kind = QsoColumnKind.RstReceived, Heading = "RST rcvd", On = false },
        new() { Kind = QsoColumnKind.Name, Heading = "Name", On = false },
        new() { Kind = QsoColumnKind.Grid, Heading = "Grid", On = false },
    };

    /// <summary>How a column's kind is described in the editor.</summary>
    public static string Describe(QsoColumnKind kind) => kind switch
    {
        QsoColumnKind.Date => "Date", QsoColumnKind.Utc => "Time (UTC)", QsoColumnKind.Mhz => "Frequency (MHz)",
        QsoColumnKind.Band => "Band", QsoColumnKind.Mode => "Mode", QsoColumnKind.RstSent => "RST sent (your report to them)",
        QsoColumnKind.RstReceived => "RST received", QsoColumnKind.Name => "Their name", _ => "Their grid",
    };
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OverlayAlign { Left, Center, Right }

/// <summary>One thing drawn on the picture. Its place is a rectangle, in shares of the picture
/// (0 to 1): left, top, width, height. Each kind uses the settings that apply to it.</summary>
public sealed class OverlayItem
{
    public OverlayKind Kind { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; } = 0.5;
    public double Height { get; set; } = 0.15;

    // ---- text ----
    public string Text { get; set; } = "";
    /// <summary>The letters' size, as a share of the picture's height.</summary>
    public double Size { get; set; } = 0.08;
    public string Font { get; set; } = "Arial";
    public bool Bold { get; set; } = true;
    public bool Italic { get; set; }
    public string Color { get; set; } = "#FFFFFF";
    public OverlayAlign Align { get; set; } = OverlayAlign.Left;
    /// <summary>An outline round the letters (null for none), and its thickness as a share of the letter size.</summary>
    public string? OutlineColor { get; set; } = "#000000";
    public double Outline { get; set; } = 0.08;
    public bool Shadow { get; set; }
    /// <summary>Make the letters smaller if the text is too long for its rectangle.</summary>
    public bool ShrinkToFit { get; set; } = true;
    /// <summary>Text: shown as a box on the Send tab, so its words can be changed before sending (0.9.0). What's
    /// typed there is remembered (TemplateArrangement.Texts); the template keeps its own text.</summary>
    public bool OnSendTab { get; set; }
    /// <summary>Text on the Send tab: the name beside its box ("Message"; empty: "Text").</summary>
    public string? SendTabName { get; set; }

    // ---- box and border ----
    public string Fill { get; set; } = "#000000";
    /// <summary>A second colour to fade to, left to right (null for a plain colour).</summary>
    public string? FillTo { get; set; }
    /// <summary>0 (see-through) to 1 (solid).</summary>
    public double Opacity { get; set; } = 0.6;
    /// <summary>Rounded corners, as a share of the picture's height.</summary>
    public double Corner { get; set; }
    /// <summary>For a border: its thickness, as a share of the picture's height (also a circle's ring and a
    /// received picture's frame).</summary>
    public double Thickness { get; set; } = 0.02;

    // ---- circle ----
    /// <summary>A ring round a circle (null for none), <see cref="Thickness"/> thick.</summary>
    public string? RingColor { get; set; }

    // ---- image (a logo) ----
    /// <summary>The picture (PNG, JPEG...), kept in the template so it travels with it.</summary>
    public string? ImageData { get; set; }
    /// <summary>A logo or received picture keeps its shape; a circle (or a round received picture) stays round.</summary>
    public bool KeepShape { get; set; } = true;

    // ---- received picture ----
    /// <summary>A frame round it, in <see cref="Fill"/>'s colour, <see cref="Thickness"/> thick.</summary>
    public bool Frame { get; set; }
    /// <summary>Cut to a circle (its frame then a ring round it).</summary>
    public bool Round { get; set; }

    // ---- a QSL card's locked log items (Dec 12, 2026) ----
    /// <summary>A locked log item: what it shows (its text is <see cref="Label"/> then the value). Null: an ordinary item.</summary>
    public QslField? Field { get; set; }
    /// <summary>A locked item's words before its value ("Confirming QSO with:").</summary>
    public string Label { get; set; } = "";
    /// <summary>Switched off on the card (a locked item can't be deleted, only switched off): not drawn. Saved.</summary>
    public bool Off { get; set; }
    /// <summary>A QSO table's columns, in order.</summary>
    public List<QsoColumn>? Columns { get; set; }
    /// <summary>A QSO table's lines (null for none); their thickness is <see cref="Thickness"/>.</summary>
    public string? LineColor { get; set; }

    /// <summary>A QSL card's locked log item (or the QSO table): its values come from the contact.</summary>
    [JsonIgnore] public bool Locked => Field is not null || Kind == OverlayKind.Table;

    /// <summary>Hidden on the Send tab for the picture being sent (0.9.0): not drawn. Never saved.</summary>
    [JsonIgnore] public bool Hidden { get; set; }

    public OverlayItem Copy()
    {
        var copy = (OverlayItem)MemberwiseClone();
        copy.Columns = Columns?.Select(c => c.Copy()).ToList();
        return copy;
    }

    /// <summary>For lists: what the item is.</summary>
    public string Describe() => (Off ? "(off) " : "") + Kind switch
    {
        OverlayKind.Text when Field is { } f => "Log: " + DescribeField(f),
        OverlayKind.Table => "Log: QSO table",
        OverlayKind.Text => $"Text: {(Text.Length > 30 ? Text[..30] + "…" : Text)}",
        OverlayKind.Box => "Box",
        OverlayKind.Circle => "Circle",
        OverlayKind.Image => "Logo",
        OverlayKind.Received => Round ? "Received picture (round)" : "Received picture",
        _ => "Border",
    };

    public static string DescribeField(QslField f) => f switch
    {
        QslField.QsoWith => "QSO with (their call)", QslField.Name => "Their name", QslField.RstReceived => "RST received",
        QslField.Grid => "Their grid", _ => "Comment",
    };
}

public sealed class OverlayTemplate
{
    public string Name { get; set; } = "New template";
    public int FormatVersion { get; set; } = 1;
    /// <summary>Back to front: later items are drawn over earlier ones.</summary>
    public List<OverlayItem> Items { get; set; } = new();

    /// <summary>The short label (up to <see cref="TemplateArrangement.LabelLength"/> characters) on its favourite button
    /// on the Send tab (0.9.0). Null: the start of its name.</summary>
    public string? ShortLabel { get; set; }

    // ---- a QSL card's background (0.9.0) ----
    /// <summary>A QSL card (QslCards), not an overlay template.</summary>
    public bool Qsl { get; set; }
    /// <summary>The card's background picture (PNG, JPEG...), kept in the card; null: a plain <see cref="BackgroundColor"/>.</summary>
    public string? BackgroundData { get; set; }
    public string BackgroundColor { get; set; } = "#1E3A5F";
    /// <summary>How far the background is zoomed in (1: it just covers the card), and the point of it at the card's
    /// centre, in shares of the background picture (dragged in the QSL card editor).</summary>
    public double BackgroundZoom { get; set; } = 1;
    public double BackgroundX { get; set; } = 0.5;
    public double BackgroundY { get; set; } = 0.5;

    /// <summary>Comes with RFpix (can't be changed or deleted; "Save as" makes your own copy).</summary>
    [JsonIgnore] public bool BuiltIn { get; init; }

    /// <summary>Where it's saved, or null if it isn't (yet).</summary>
    [JsonIgnore] public string? Path { get; set; }

    /// <summary>The fill-in codes its text uses (to show only the boxes it needs).</summary>
    public IReadOnlySet<string> Codes() =>
        Items.Where(i => i.Kind == OverlayKind.Text)
             .SelectMany(i => TemplateFields.Codes.Where(c => i.Text.Contains(c, StringComparison.OrdinalIgnoreCase)))
             .ToHashSet();

    /// <summary>Whether it shows the frequency or band: a %freq or %band code, or a QSO table (switched on) with a MHz or
    /// Band column. The Send tab then shows its Frequency box, and won't send without one.</summary>
    public bool ShowsFrequency() =>
        Codes().Overlaps(TemplateFields.FrequencyCodes) ||
        Items.Any(i => i.Kind == OverlayKind.Table && !i.Off &&
                       (i.Columns ?? QsoColumn.Defaults()).Any(c => c.On && c.Kind is QsoColumnKind.Mhz or QsoColumnKind.Band));

    /// <summary>Whether it shows a received picture (the Send tab then offers the choice of one).</summary>
    public bool UsesReceivedPicture => Items.Any(i => i.Kind == OverlayKind.Received);

    public OverlayTemplate Copy(string? name = null) => new()
    {
        Name = name ?? Name,
        FormatVersion = FormatVersion,
        ShortLabel = ShortLabel,
        Qsl = Qsl,
        BackgroundData = BackgroundData,
        BackgroundColor = BackgroundColor,
        BackgroundZoom = BackgroundZoom,
        BackgroundX = BackgroundX,
        BackgroundY = BackgroundY,
        Items = Items.Select(i => i.Copy()).ToList(),
    };

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>Reads a template file's text, or throws <see cref="JsonException"/>.</summary>
    public static OverlayTemplate FromJson(string json)
    {
        var t = JsonSerializer.Deserialize<OverlayTemplate>(json, Json) ?? throw new JsonException("Empty template.");
        t.Tidy();
        return t;
    }

    // A file from elsewhere (shared by another ham, or edited by hand) can say "null" where RFpix always has words or
    // a list: put right here, so nothing that draws or lists templates trips over it (Dec 23, 2026).
    private void Tidy()
    {
        Name ??= "Template";
        Items ??= new();
        Items.RemoveAll(i => i is null);
        foreach (var item in Items)
        {
            item.Text ??= "";
            item.Label ??= "";
            item.Font ??= "Arial";
            item.Columns?.RemoveAll(c => c is null);
            foreach (var column in item.Columns ?? new()) column.Heading ??= "";
        }
    }
}

/// <summary>What fills a template's codes when it's used.</summary>
/// <param name="Received">The received picture for a "received picture" item (null: none chosen).</param>
/// <param name="Preview">For the template picker and editor: a "received picture" item with no
/// picture shows where it goes, instead of nothing.</param>
/// <param name="Freq">The frequency in MHz as shown ("14.230"), for %freq; <paramref name="Band"/> its band ("20m"), for %band;
/// <paramref name="Mode"/> the mode it goes out in, for %mode (0.9.0, for QSL cards).</param>
/// <param name="RstReceived">The report they gave you, <paramref name="Grid"/> their grid square and <paramref name="Comment"/>
/// the contact's comment: for a QSL card's locked log items (Dec 12, 2026).</param>
public sealed record TemplateFields(string MyCall, string To, string Name, string Rst, DateTime When, string Qth = "",
                                    RFpix.Imaging.DecodedPicture? Received = null, bool Preview = false, string Qsy = "",
                                    string Freq = "", string Band = "", string Mode = "",
                                    string RstReceived = "", string Grid = "", string Comment = "")
{
    public static readonly string[] Codes = { "%me", "%to", "%name", "%rst", "%date", "%time", "%utc", "%qth", "%qsy", "%freq", "%band", "%mode" };

    /// <summary>The codes that need a frequency (the Send tab then shows its Frequency box, and won't send without one).</summary>
    public static readonly string[] FrequencyCodes = { "%freq", "%band" };

    /// <summary>For previews: your own callsign and grid square if they're set, and a made-up contact.</summary>
    public static TemplateFields Sample(string? myCall, string? qth) =>
        new(string.IsNullOrWhiteSpace(myCall) ? "N0CALL" : myCall.Trim().ToUpperInvariant(), "N0ABC", "Op", "595", DateTime.Now,
            string.IsNullOrWhiteSpace(qth) ? "AA00aa" : qth.Trim(), Preview: true, Qsy: "14.236", Freq: "14.230", Band: "20m", Mode: "Scottie 2",
            RstReceived: "575", Grid: "EN34", Comment: "Tnx fer the QSO");

    /// <summary>A locked log item's value (Dec 12, 2026).</summary>
    public string Value(QslField field) => field switch
    {
        QslField.QsoWith => To, QslField.Name => Name, QslField.RstReceived => RstReceived, QslField.Grid => Grid, _ => Comment,
    };

    /// <summary>A QSO table column's value, as the card shows it (the date as "12 Dec 2026", the time as "1930").</summary>
    public string Value(QsoColumnKind column)
    {
        bool sample = Preview && Freq.Length == 0;
        var utc = When.ToUniversalTime();
        return column switch
        {
            QsoColumnKind.Date => utc.ToString("d MMM yyyy", CultureInfo.InvariantCulture),
            QsoColumnKind.Utc => utc.ToString("HHmm", CultureInfo.InvariantCulture),
            QsoColumnKind.Mhz => sample ? "14.230" : Freq,
            QsoColumnKind.Band => sample ? "20m" : Band,
            QsoColumnKind.Mode => Mode,
            QsoColumnKind.RstSent => Rst,
            QsoColumnKind.RstReceived => RstReceived,
            QsoColumnKind.Name => Name,
            _ => Grid,
        };
    }

    /// <summary>A frequency in MHz as a card shows it ("14.230", "432.100").</summary>
    public static string FreqText(double mhz) => mhz.ToString("0.000", CultureInfo.InvariantCulture);

    /// <summary>The text with its codes filled in. A line left empty by them is dropped, and spaces
    /// tidied ("%to de %me" with no To callsign becomes "de N0CALL").</summary>
    public string Fill(string text)
    {
        var utc = When.ToUniversalTime();
        // A preview (the template window, the editor, the QSL cards window) with no frequency yet shows a sample one,
        // so a QSL card doesn't read "MHz" with nothing before it there (0.9.0). Sending always uses the real one.
        bool sample = Preview && Freq.Length == 0;
        string filled = text
            .Replace("%mode", Mode, StringComparison.OrdinalIgnoreCase)
            .Replace("%freq", sample ? "14.230" : Freq, StringComparison.OrdinalIgnoreCase)
            .Replace("%band", sample ? "20m" : Band, StringComparison.OrdinalIgnoreCase)
            .Replace("%name", Name, StringComparison.OrdinalIgnoreCase)
            .Replace("%me", MyCall, StringComparison.OrdinalIgnoreCase)
            .Replace("%to", To, StringComparison.OrdinalIgnoreCase)
            .Replace("%rst", Rst, StringComparison.OrdinalIgnoreCase)
            .Replace("%qth", Qth, StringComparison.OrdinalIgnoreCase)
            .Replace("%qsy", Qsy, StringComparison.OrdinalIgnoreCase)
            .Replace("%date", When.ToString("MMM d, yyyy", CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)
            .Replace("%time", When.ToString("HH:mm", CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)
            .Replace("%utc", utc.ToString("HHmm", CultureInfo.InvariantCulture) + "Z", StringComparison.OrdinalIgnoreCase);
        var lines = filled.Replace("\r", "").Split('\n')
            .Select(l => string.Join(' ', l.Split(' ', StringSplitOptions.RemoveEmptyEntries)))
            .Where(l => l.Length > 0);
        return string.Join('\n', lines);
    }
}
