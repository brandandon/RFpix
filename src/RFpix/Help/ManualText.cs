// ManualText.cs - the user manual (docs/USER_MANUAL.md), carried inside RFpix for the Help page (Dan, Dec 5, 2026):
// one copy, so the Help page can't drift from the manual, and it's there with no internet and matches the version
// installed. For now the Help page shows its Troubleshooting section; the whole manual at v1.0.
//
// Only the parts of Markdown the manual uses: headings, paragraphs, bullets, tables, and **bold**, *italic*, `code`
// and [links](...) inside them. Turned into the screen's text by the Help page (Views/HelpPage.axaml.cs).

using System.Reflection;
using System.Text;

namespace RFpix.Help;

/// <summary>A piece of text with one look.</summary>
public sealed record ManualSpan(string Text, bool Bold = false, bool Italic = false, bool Code = false, string? Link = null);

/// <summary>A block of the manual: a heading, a paragraph, a bullet, or a table.</summary>
public abstract record ManualBlock;
public sealed record ManualHeading(int Level, IReadOnlyList<ManualSpan> Text) : ManualBlock;
public sealed record ManualParagraph(IReadOnlyList<ManualSpan> Text) : ManualBlock;
public sealed record ManualBullet(IReadOnlyList<ManualSpan> Text) : ManualBlock;
public sealed record ManualTable(IReadOnlyList<IReadOnlyList<ManualSpan>> Header, IReadOnlyList<IReadOnlyList<IReadOnlyList<ManualSpan>>> Rows) : ManualBlock;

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
        void EndParagraph()
        {
            if (paragraph.Count > 0) blocks.Add(new ManualParagraph(Inline(string.Join(" ", paragraph))));
            paragraph.Clear();
        }
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i].TrimEnd();
            int hashes = Hashes(line);
            if (line.Trim().Length == 0) { EndParagraph(); continue; }
            // A picture on a line of its own (the Help page shows no pictures, Dec 12, 2026): left out, with the italic
            // caption that follows it, rather than shown as "!" and a link to the picture's file.
            if (IsPicture(line))
            {
                EndParagraph();
                int next = i + 1;
                while (next < lines.Count && lines[next].Trim().Length == 0) next++;
                if (next < lines.Count && IsCaption(lines[next])) i = next;
                continue;
            }
            if (hashes > 0) { EndParagraph(); blocks.Add(new ManualHeading(hashes, Inline(line[hashes..].Trim()))); continue; }
            if (line.StartsWith('|'))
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
                if (rows.Count > 0) blocks.Add(new ManualTable(rows[0], rows.Skip(1).ToList()));
                continue;
            }
            if (line.StartsWith("- ") || line.StartsWith("* "))
            {
                EndParagraph();
                var text = new StringBuilder(line[2..].Trim());
                while (i + 1 < lines.Count && lines[i + 1].StartsWith("  ") && lines[i + 1].Trim().Length > 0 && !lines[i + 1].TrimStart().StartsWith("- "))
                    text.Append(' ').Append(lines[++i].Trim());
                blocks.Add(new ManualBullet(Inline(text.ToString())));
                continue;
            }
            paragraph.Add(line.Trim());
        }
        EndParagraph();
        return blocks;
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
                i = pictureEnd;   // a picture inside a line: left out (the Help page shows none)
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
