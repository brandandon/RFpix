// ManualText.cs - the user manual (docs/USER_MANUAL.md), carried inside RFpix for the Help page (Dan, Dec 5, 2026):
// one copy, so the Help page can't drift from the manual, and it's there with no internet and matches the version
// installed. Since Dec 20, 2026 (Dan) the Help page shows the whole manual, a section at a time, with its pictures,
// a contents list and a search; before, only its Troubleshooting section.
//
// Only the parts of Markdown the manual uses: headings, paragraphs, bullets (nested, and the checklist's "- [ ]"),
// numbered steps, tables (also inside a bullet), pictures with their captions, and **bold**, *italic*, `code` and
// [links](...) inside them. Turned into the screen's text by the Help page (Views/HelpPage.axaml.cs).

using System.Reflection;
using System.Text;

namespace RFpix.Help;

/// <summary>A piece of text with one look.</summary>
public sealed record ManualSpan(string Text, bool Bold = false, bool Italic = false, bool Code = false, string? Link = null);

/// <summary>A block of the manual: a heading, a paragraph, a bullet, a numbered step, a table or a picture.
/// <c>Indent</c>: how far in it sits (a bullet inside a bullet is 1, a table inside that 2).</summary>
public abstract record ManualBlock;
public sealed record ManualHeading(int Level, IReadOnlyList<ManualSpan> Text) : ManualBlock
{
    /// <summary>Its link name, as GitHub makes it ("#### Setting the receive level" gives "setting-the-receive-level").</summary>
    public string Anchor => ManualText.Anchor(ManualText.Plain(Text));
}
public sealed record ManualParagraph(IReadOnlyList<ManualSpan> Text, int Indent = 0) : ManualBlock;
/// <summary>A bullet; <paramref name="Checkbox"/>: one of the setup checklist's steps ("- [ ] ").</summary>
public sealed record ManualBullet(IReadOnlyList<ManualSpan> Text, int Indent = 0, bool Checkbox = false) : ManualBlock;
public sealed record ManualNumbered(int Number, IReadOnlyList<ManualSpan> Text, int Indent = 0) : ManualBlock;
public sealed record ManualTable(IReadOnlyList<IReadOnlyList<ManualSpan>> Header, IReadOnlyList<IReadOnlyList<IReadOnlyList<ManualSpan>>> Rows, int Indent = 0) : ManualBlock;
/// <summary>A picture: its file under docs/images ("receive-tab.png"), what it shows (for screen readers), and the
/// italic caption under it, if it has one.</summary>
public sealed record ManualPicture(string File, string Description, IReadOnlyList<ManualSpan>? Caption) : ManualBlock;

/// <summary>A section of the manual, as the Help page's contents list shows it: the part it's in ("Part 2: Receiving"),
/// its number ("9") and title ("Receiving RF-Hybrid"), its link name, and its lines (after its heading).</summary>
public sealed record ManualSection(string Part, string Number, string Title, string Anchor, IReadOnlyList<string> Lines)
{
    public string Heading => Number.Length > 0 ? $"{Number}. {Title}" : Title;
}

/// <summary>A place a search found: the section, the heading under which it is (its link name; null: the section's
/// start), and the line, cut to about 120 characters around the word.</summary>
public sealed record ManualHit(int Section, string? Anchor, string Snippet);

public static class ManualText
{
    /// <summary>Where the manual is online (for the Help page's button, and for a link to another part of it).</summary>
    public const string OnlineUrl = "https://github.com/brandandon/RFpix/blob/main/docs/USER_MANUAL.md";

    /// <summary>The manual as RFpix carries it (empty if it couldn't be read).</summary>
    public static string Manual()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("RFpix.USER_MANUAL.md");
        if (stream is null) return "";
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>A picture the manual shows ("receive-tab.png"), as RFpix carries it (null if it isn't there).</summary>
    public static Stream? Picture(string file) =>
        Assembly.GetExecutingAssembly().GetManifestResourceStream("RFpix.ManualImages." + Path.GetFileName(file));

    /// <summary>The manual's sections: what comes before Part 1 ("About this manual"), then each numbered section
    /// ("### 9. Receiving RF-Hybrid") with the part it's in.</summary>
    public static IReadOnlyList<ManualSection> Sections(string markdown)
    {
        var sections = new List<ManualSection>();
        string part = "", number = "", title = "About this manual", anchor = "rfpix-user-manual";
        var lines = new List<string>();
        bool started = false;
        void End()
        {
            while (lines.Count > 0 && lines[^1].Trim().Length == 0) lines.RemoveAt(lines.Count - 1);
            if (started && lines.Any(l => l.Trim().Length > 0)) sections.Add(new ManualSection(part, number, title, anchor, lines.ToList()));
            lines.Clear();
        }
        foreach (var raw in markdown.Replace("\r\n", "\n").Split('\n'))
        {
            int hashes = Hashes(raw);
            if (hashes == 1) { started = true; continue; }                    // the manual's title
            if (hashes == 2) { End(); part = raw[2..].Trim(); started = false; continue; }   // "## Part 2: Receiving"
            if (hashes == 3)
            {
                End();
                string words = raw[3..].Trim();
                int dot = words.IndexOf(". ", StringComparison.Ordinal);
                bool numbered = dot > 0 && words[..dot].All(char.IsDigit);
                number = numbered ? words[..dot] : "";
                title = numbered ? words[(dot + 2)..].Trim() : words;
                anchor = Anchor(words);
                started = true;
                continue;
            }
            if (started) lines.Add(raw);
        }
        End();
        return sections;
    }

    /// <summary>The section a link into the manual ("#setting-the-receive-level") goes to: the one it starts, or the
    /// one with that heading in it. Null if there's none.</summary>
    public static int? SectionOf(IReadOnlyList<ManualSection> sections, string anchor)
    {
        anchor = anchor.TrimStart('#').ToLowerInvariant();
        for (int i = 0; i < sections.Count; i++)
        {
            if (sections[i].Anchor == anchor) return i;
            if (sections[i].Lines.Any(l => Hashes(l) > 0 && Anchor(l[Hashes(l)..].Trim()) == anchor)) return i;
        }
        return null;
    }

    /// <summary>A heading's link name, as GitHub makes it: lower case, spaces to hyphens, other punctuation dropped
    /// ("9. Receiving RF-Hybrid" gives "9-receiving-rf-hybrid"; "Listening to this PC's sound" gives
    /// "listening-to-this-pcs-sound").</summary>
    public static string Anchor(string heading)
    {
        var plain = Plain(Inline(heading)).Trim().ToLowerInvariant();
        var anchor = new StringBuilder();
        foreach (char c in plain)
        {
            if (char.IsLetterOrDigit(c) || c is '-' or '_') anchor.Append(c);
            else if (c == ' ') anchor.Append('-');
        }
        return anchor.ToString();
    }

    /// <summary>The text of some spans, without its looks.</summary>
    public static string Plain(IEnumerable<ManualSpan> spans) => string.Concat(spans.Select(s => s.Text));

    /// <summary>Where <paramref name="query"/> is in the manual (any case; every word of it, in one line), in order: at
    /// most <paramref name="most"/> places.</summary>
    public static IReadOnlyList<ManualHit> Search(IReadOnlyList<ManualSection> sections, string query, int most = 60)
    {
        var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var hits = new List<ManualHit>();
        if (words.Length == 0) return hits;
        for (int i = 0; i < sections.Count && hits.Count < most; i++)
        {
            if (words.All(w => sections[i].Heading.Contains(w, StringComparison.OrdinalIgnoreCase)))
                hits.Add(new ManualHit(i, null, sections[i].Heading));
            string? under = null;
            foreach (var raw in sections[i].Lines)
            {
                if (hits.Count >= most) break;
                int hashes = Hashes(raw);
                string text = hashes > 0 ? Plain(Inline(raw[hashes..].Trim())) : LineText(raw);
                if (text.Length > 0 && words.All(w => text.Contains(w, StringComparison.OrdinalIgnoreCase)))
                    hits.Add(new ManualHit(i, hashes > 0 ? Anchor(raw[hashes..].Trim()) : under, Snippet(text, words[0])));
                if (hashes > 0) under = Anchor(raw[hashes..].Trim());
            }
        }
        return hits;
    }

    // A line's words, without its Markdown: a table row's cells, a bullet's or step's text, a picture's description.
    private static string LineText(string raw)
    {
        string line = raw.Trim();
        if (line.Length == 0) return "";
        if (IsPicture(line)) return LinkAt(line, 1) is { } pic ? pic.Text : "";
        if (line.StartsWith('|'))
        {
            var cells = Cells(line);
            if (cells.All(c => c.Trim().All(ch => ch is '-' or ':'))) return "";
            return string.Join("  ·  ", cells.Select(c => Plain(Inline(c))));
        }
        if (line.StartsWith("- [ ] ", StringComparison.Ordinal)) line = line[6..];
        else if (line.StartsWith("- ", StringComparison.Ordinal) || line.StartsWith("* ", StringComparison.Ordinal)) line = line[2..];
        else if (NumberOf(line) is { } n) line = line[(n.Length + 2)..];
        return Plain(Inline(line));
    }

    private static string Snippet(string text, string word)
    {
        const int room = 120;
        if (text.Length <= room) return text;
        int at = Math.Max(0, text.IndexOf(word, StringComparison.OrdinalIgnoreCase));
        int from = Math.Clamp(at - room / 3, 0, text.Length - room);
        int space = from == 0 ? 0 : text.IndexOf(' ', from);
        if (space > 0 && space < at) from = space + 1;
        int to = Math.Min(text.Length, from + room);
        return (from > 0 ? "…" : "") + text[from..to].Trim() + (to < text.Length ? "…" : "");
    }

    /// <summary>The lines under the heading whose words are <paramref name="title"/> (ignoring its number, such as
    /// "14."), up to the next heading of the same level or higher. Empty if there's no such heading.</summary>
    public static IReadOnlyList<string> Section(string markdown, string title)
    {
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        int level = 0;
        var section = new List<string>();
        foreach (var line in lines)
        {
            int hashes = Hashes(line);
            if (level == 0)
            {
                if (hashes > 0 && string.Equals(HeadingWords(line, hashes), title, StringComparison.OrdinalIgnoreCase)) level = hashes;
                continue;
            }
            if (hashes > 0 && hashes <= level) break;
            section.Add(line);
        }
        return section;
    }

    private static int Hashes(string line)
    {
        int n = 0;
        while (n < line.Length && line[n] == '#') n++;
        return n > 0 && n < line.Length && line[n] == ' ' ? n : 0;
    }

    /// <summary>A heading's words without its number: "### 14. Troubleshooting" gives "Troubleshooting".</summary>
    private static string HeadingWords(string line, int hashes)
    {
        string words = line[hashes..].Trim();
        int dot = words.IndexOf(". ", StringComparison.Ordinal);
        return dot > 0 && words[..dot].All(char.IsDigit) ? words[(dot + 2)..].Trim() : words;
    }

    /// <summary>The blocks in <paramref name="lines"/>.</summary>
    public static IReadOnlyList<ManualBlock> Parse(IReadOnlyList<string> lines)
    {
        var blocks = new List<ManualBlock>();
        var paragraph = new List<string>();
        int paragraphIndent = 0;
        void EndParagraph()
        {
            if (paragraph.Count > 0) blocks.Add(new ManualParagraph(Inline(string.Join(" ", paragraph)), paragraphIndent));
            paragraph.Clear();
        }
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i].TrimEnd();
            if (line.Trim().Length == 0) { EndParagraph(); continue; }
            int spaces = line.Length - line.TrimStart().Length;
            int indent = Math.Min(spaces / 2, 3);
            string trimmed = line.Trim();
            int hashes = Hashes(line);
            // A picture on a line of its own, with the italic caption that follows it (since Dec 20, 2026, shown;
            // before, left out).
            if (IsPicture(trimmed))
            {
                EndParagraph();
                var (description, file, _) = LinkAt(trimmed, 1)!.Value;
                IReadOnlyList<ManualSpan>? caption = null;
                int next = i + 1;
                while (next < lines.Count && lines[next].Trim().Length == 0) next++;
                if (next < lines.Count && IsCaption(lines[next])) { caption = Inline(lines[next].Trim()); i = next; }
                blocks.Add(new ManualPicture(Path.GetFileName(file), description, caption));
                continue;
            }
            if (hashes > 0) { EndParagraph(); blocks.Add(new ManualHeading(hashes, Inline(line[hashes..].Trim()))); continue; }
            if (trimmed.StartsWith('|'))
            {
                EndParagraph();
                var rows = new List<IReadOnlyList<IReadOnlyList<ManualSpan>>>();
                while (i < lines.Count && lines[i].TrimStart().StartsWith('|'))
                {
                    var cells = Cells(lines[i].Trim());
                    if (!cells.All(c => c.Trim().Length > 0 && c.Trim().All(ch => ch is '-' or ':'))) rows.Add(cells.Select(Inline).ToList());
                    i++;
                }
                i--;
                if (rows.Count > 0) blocks.Add(new ManualTable(rows[0], rows.Skip(1).ToList(), indent));
                continue;
            }
            bool bullet = trimmed.StartsWith("- ", StringComparison.Ordinal) || trimmed.StartsWith("* ", StringComparison.Ordinal);
            string? number = bullet ? null : NumberOf(trimmed);
            if (bullet || number is not null)
            {
                EndParagraph();
                bool checkbox = trimmed.StartsWith("- [ ] ", StringComparison.Ordinal) || trimmed.StartsWith("- [x] ", StringComparison.OrdinalIgnoreCase);
                var text = new StringBuilder(checkbox ? trimmed[6..] : bullet ? trimmed[2..] : trimmed[(number!.Length + 2)..]);
                // Its next lines, set further in and not starting something of their own, go on with it.
                while (i + 1 < lines.Count && lines[i + 1].Trim().Length > 0 && Spaces(lines[i + 1]) > spaces && !StartsBlock(lines[i + 1].Trim()))
                    text.Append(' ').Append(lines[++i].Trim());
                blocks.Add(bullet ? new ManualBullet(Inline(text.ToString().Trim()), indent, checkbox)
                                  : new ManualNumbered(int.Parse(number!), Inline(text.ToString().Trim()), indent));
                continue;
            }
            if (paragraph.Count == 0) paragraphIndent = indent;
            paragraph.Add(trimmed);
        }
        EndParagraph();
        return blocks;
    }

    private static int Spaces(string line) => line.Length - line.TrimStart().Length;

    // Something that starts a block of its own: a bullet, a numbered step, a table row, a heading or a picture.
    private static bool StartsBlock(string trimmed) =>
        trimmed.StartsWith("- ", StringComparison.Ordinal) || trimmed.StartsWith("* ", StringComparison.Ordinal) || trimmed.StartsWith('|')
        || trimmed.StartsWith('#') || IsPicture(trimmed) || NumberOf(trimmed) is not null;

    // A numbered step's number ("12" from "12. Click…"), or null.
    private static string? NumberOf(string trimmed)
    {
        int dot = trimmed.IndexOf(". ", StringComparison.Ordinal);
        return dot is > 0 and <= 3 && trimmed[..dot].All(char.IsDigit) ? trimmed[..dot] : null;
    }

    private static bool IsPicture(string line)
    {
        line = line.Trim();
        return line.StartsWith("![", StringComparison.Ordinal) && line.EndsWith(')') && LinkAt(line, 1) is { } l && l.End == line.Length;
    }

    // A picture's caption: one line in italics (*…*), not bold.
    private static bool IsCaption(string line)
    {
        line = line.Trim();
        return line.Length > 2 && line[0] == '*' && line[1] != '*' && line.EndsWith('*') && !line.EndsWith("**", StringComparison.Ordinal);
    }

    /// <summary>A table row's cells: "| a | b |" gives "a", "b" (a "\|" stays in its cell).</summary>
    private static List<string> Cells(string row)
    {
        var cells = new List<string>();
        var cell = new StringBuilder();
        for (int i = 1; i < row.Length; i++)
        {
            if (row[i] == '\\' && i + 1 < row.Length && row[i + 1] == '|') { cell.Append('|'); i++; continue; }
            if (row[i] == '|') { cells.Add(cell.ToString().Trim()); cell.Clear(); continue; }
            cell.Append(row[i]);
        }
        if (cell.ToString().Trim().Length > 0) cells.Add(cell.ToString().Trim());
        return cells;
    }

    /// <summary>The spans of a line: **bold**, *italic*, `code` and [links](...), the rest plain.</summary>
    public static IReadOnlyList<ManualSpan> Inline(string text) => Inline(text, false, false, null);

    private static List<ManualSpan> Inline(string text, bool bold, bool italic, string? link)
    {
        var spans = new List<ManualSpan>();
        var plain = new StringBuilder();
        void Flush()
        {
            if (plain.Length > 0) spans.Add(new ManualSpan(plain.ToString(), bold, italic, false, link));
            plain.Clear();
        }
        int i = 0;
        while (i < text.Length)
        {
            char c = text[i];
            if (c == '\\' && i + 1 < text.Length && "*_`[]|\\".Contains(text[i + 1])) { plain.Append(text[i + 1]); i += 2; continue; }
            if (c == '`' && text.IndexOf('`', i + 1) is int codeEnd and > 0)
            {
                Flush();
                spans.Add(new ManualSpan(text[(i + 1)..codeEnd], bold, italic, true, link));
                i = codeEnd + 1;
                continue;
            }
            if (c == '*' && i + 1 < text.Length && text[i + 1] == '*' && text.IndexOf("**", i + 2, StringComparison.Ordinal) is int boldEnd and > 0)
            {
                Flush();
                spans.AddRange(Inline(text[(i + 2)..boldEnd], true, italic, link));
                i = boldEnd + 2;
                continue;
            }
            if (c == '*' && i + 1 < text.Length && text[i + 1] != ' ' && ItalicEnd(text, i + 1) is int italicEnd and > 0)
            {
                Flush();
                spans.AddRange(Inline(text[(i + 1)..italicEnd], bold, true, link));
                i = italicEnd + 1;
                continue;
            }
            if (c == '!' && i + 1 < text.Length && text[i + 1] == '[' && LinkAt(text, i + 1) is var (_, _, pictureEnd))
            {
                i = pictureEnd;   // a picture inside a line: left out (the manual has none; pictures go on their own line)
                continue;
            }
            if (c == '[' && LinkAt(text, i) is var (linkText, url, end))
            {
                Flush();
                spans.AddRange(Inline(linkText, bold, italic, url));
                i = end;
                continue;
            }
            plain.Append(c);
            i++;
        }
        Flush();
        return spans;
    }

    /// <summary>Where a single-star italic that starts at <paramref name="from"/> ends: the next lone star (not part
    /// of "**"), or -1.</summary>
    private static int ItalicEnd(string text, int from)
    {
        for (int j = from; j < text.Length; j++)
        {
            if (text[j] == '\\') { j++; continue; }
            if (text[j] != '*') continue;
            if (j + 1 < text.Length && text[j + 1] == '*') { int close = text.IndexOf("**", j + 2, StringComparison.Ordinal); if (close < 0) return -1; j = close + 1; continue; }
            return text[j - 1] == ' ' ? -1 : j;
        }
        return -1;
    }

    /// <summary>A link "[text](url)" at <paramref name="at"/>: its text, where it goes, and the index after it.</summary>
    private static (string Text, string Url, int End)? LinkAt(string text, int at)
    {
        int close = text.IndexOf("](", at + 1, StringComparison.Ordinal);
        if (close < 0) return null;
        int end = text.IndexOf(')', close + 2);
        if (end < 0) return null;
        return (text[(at + 1)..close], text[(close + 2)..end], end + 1);
    }

    /// <summary>Where a link in the manual goes: a web address as it is; a part of the manual ("#setting-the-receive-level")
    /// or another file ("RFPIX_FM_SPEC.md") on GitHub.</summary>
    public static string LinkTarget(string link) =>
        link.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || link.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? link
        : link.StartsWith('#') ? OnlineUrl + link
        : "https://github.com/brandandon/RFpix/blob/main/docs/" + link.TrimStart('.', '/');
}
