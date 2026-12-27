// TimeStamp.cs - writes on a copy of a picture for the website, in white on a black strip in the lower left
// corner: the date and time as MMSSTV does ("OCT-20-2026 1942"), and whatever else is ticked on Settings, FTP server
// tab (band, frequency, mode, their callsign, your own words: GitHub issue 65, Dec 26, 2026). What doesn't fit across
// the picture goes on a second line.
//
// The letters are the waterfall text font (Send/WaterfallFont.cs), made bigger on bigger
// pictures so the stamp stays about the same size compared with the picture.

using RFpix.Imaging;
using RFpix.Send;

namespace RFpix.Upload;

/// <summary>What's known about a picture when its website copy is made. Anything not known is left off.</summary>
/// <param name="When">When it was received or sent (this computer's time).</param>
/// <param name="FrequencyHz">The radio's frequency, if RFpix was connected to the radio the picture went through.</param>
/// <param name="Mode">The picture's mode: "Scottie 1", "DRM", "RF-FM+", "RF-Hybrid".</param>
/// <param name="Callsign">The station it came from, if it said.</param>
public sealed record StampFacts(DateTime When, double? FrequencyHz = null, string? Mode = null, string? Callsign = null);

public static class TimeStamp
{
    /// <summary>The stamp's text, e.g. "OCT-20-2026 1942".</summary>
    public static string Text(DateTime when) =>
        $"{when.ToString("MMM", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant()}-{when:dd-yyyy HHmm}";

    // The font's letters sit in rows 1 to 12 (capitals and digits); only those are drawn.
    private const int FirstRow = 1, Rows = 12;

    /// <summary>The words to write, as ticked: each entry is kept whole on a line. The user's own words come one
    /// word to an entry (so they can run on to the second line), with <c>Joined</c> set after the first.</summary>
    public static IReadOnlyList<(string Text, bool Joined)> Parts(UploadSettings s, StampFacts facts)
    {
        var parts = new List<(string, bool)>();
        void Add(string? text) { if (!string.IsNullOrWhiteSpace(text)) parts.Add((text.Trim(), false)); }
        if (s.StampCopies) Add(Text(facts.When));
        if (facts.FrequencyHz is double hz && hz > 0)
        {
            if (s.StampBand) Add(RFpix.Logbook.Bands.For(hz / 1e6));
            if (s.StampFrequency) Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.000} MHz", hz / 1e6));
        }
        if (s.StampMode) Add(facts.Mode);
        if (s.StampCallsign) Add(facts.Callsign?.ToUpperInvariant());
        bool joined = false;
        foreach (var word in (s.StampText ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            parts.Add((word, joined));
            joined = true;
        }
        return parts;
    }

    /// <summary>A copy of the picture with what's ticked written on it (the picture itself if nothing is).</summary>
    public static DecodedPicture Stamp(DecodedPicture picture, UploadSettings s, StampFacts facts)
    {
        var parts = Parts(s, facts);
        return parts.Count == 0 ? picture : Write(picture, Lines(parts, picture.Width - 4 * Scale(picture.Height)));
        // (Scale is the size of a font pixel; the strip has 2 of them clear each side.)

        IReadOnlyList<string> Lines(IReadOnlyList<(string Text, bool Joined)> words, int room)
        {
            int scale = Scale(picture.Height);
            var lines = new List<string> { words[0].Text };
            foreach (var (text, joined) in words.Skip(1))
            {
                string longer = lines[^1] + (joined ? " " : "  ") + text;
                // On the same line if it fits; else on the second; once there, anything more stays (and is cut off).
                if (Width(longer) * scale <= room || lines.Count == 2) lines[^1] = longer;
                else lines.Add(text);
            }
            return lines;
        }
    }

    /// <summary>A copy of the picture with the text in the lower left corner.</summary>
    public static DecodedPicture Stamp(DecodedPicture picture, string text) => Write(picture, [text]);

    // 1 pixel per font pixel up to 400 tall, then bigger: about 3-4% of the height.
    private static int Scale(int height) => Math.Max(1, (int)Math.Round(height / 400.0));

    private static int Width(string text) => text.Sum(c => Glyph(c).Width);

    private static DecodedPicture Write(DecodedPicture picture, IReadOnlyList<string> lines)
    {
        var bgra = (byte[])picture.Bgra.Clone();
        int w = picture.Width, h = picture.Height;
        int scale = Scale(h);
        int textWidth = lines.Max(Width) * scale;
        int pad = 2 * scale, lineHeight = Rows * scale;
        int boxW = Math.Min(w, textWidth + 2 * pad), boxH = Math.Min(h, lines.Count * lineHeight + 2 * pad);
        int top = h - boxH;

        // The black strip.
        for (int y = top; y < h; y++)
            for (int x = 0; x < boxW; x++)
            {
                int i = 4 * (y * w + x);
                bgra[i] = bgra[i + 1] = bgra[i + 2] = 0;
            }
        // The letters, in white.
        for (int line = 0; line < lines.Count; line++)
        {
            int x0 = pad, y0 = top + pad + line * lineHeight;
            foreach (char c in lines[line])
            {
                var g = Glyph(c);
                for (int row = 0; row < Rows; row++)
                {
                    uint bits = g.Rows[FirstRow + row];
                    for (int col = 0; col < g.Width; col++)
                    {
                        if ((bits >> col & 1) == 0) continue;
                        for (int sy = 0; sy < scale; sy++)
                            for (int sx = 0; sx < scale; sx++)
                            {
                                int x = x0 + col * scale + sx, y = y0 + row * scale + sy;
                                if (x >= w || y >= h) continue;
                                int i = 4 * (y * w + x);
                                bgra[i] = bgra[i + 1] = bgra[i + 2] = 255;
                            }
                    }
                }
                x0 += g.Width * scale;
            }
        }
        return new DecodedPicture(w, h, bgra);
    }

    private static WaterfallGlyph Glyph(char c) =>
        WaterfallFont.Glyphs.TryGetValue(c, out var g) ? g : WaterfallFont.Glyphs[' '];
}
