// ManualTextTests.cs - the user manual RFpix carries for the Help page (Help/ManualText.cs): it's there, with its
// pictures; its sections, links and search work; and the Markdown the manual uses comes out right.

using RFpix.Help;
using Xunit;

namespace RFpix.Tests;

public class ManualTextTests
{
    [Fact]
    public void RFpix_carries_the_manual_and_the_Help_page_finds_its_troubleshooting_tables()
    {
        string manual = ManualText.Manual();
        Assert.Contains("# RFpix User Manual", manual);
        var blocks = ManualText.Parse(ManualText.Section(manual, "Troubleshooting"));
        var headings = blocks.OfType<ManualHeading>().Select(h => string.Concat(h.Text.Select(s => s.Text))).ToList();
        Assert.Contains("Receiving", headings);
        Assert.Contains("Sending", headings);
        Assert.Contains("The radio connection", headings);
        Assert.DoesNotContain(headings, h => h.StartsWith("21."));   // it stops at the next section (Glossary)
        var tables = blocks.OfType<ManualTable>().ToList();
        Assert.True(tables.Count >= 3);
        foreach (var table in tables)
        {
            Assert.Equal(2, table.Header.Count);
            Assert.All(table.Rows, row => Assert.Equal(2, row.Count));   // (a stray "|" in a cell would show here)
        }
    }

    [Fact]
    public void The_manual_has_a_Quick_start_before_Part_1()
    {
        var sections = ManualText.Sections(ManualText.Manual()).ToList();
        int quick = sections.FindIndex(s => s.Title == "Quick start");
        Assert.InRange(quick, 0, 2);
        Assert.Equal(quick, ManualText.SectionOf(sections, "quick-start"));
    }

    [Fact]
    public void A_section_runs_to_the_next_heading_of_its_level_and_its_number_is_ignored()
    {
        var md = "# Manual\n### 13. Settings\nA\n#### Misc\nB\n### 14. Troubleshooting\nC\n#### Receiving\nD\n### 15. Glossary\nE";
        Assert.Equal(new[] { "C", "#### Receiving", "D" }, ManualText.Section(md, "Troubleshooting"));
        Assert.Empty(ManualText.Section(md, "Nothing"));
    }

    [Fact]
    public void Bold_italic_code_and_links_come_out_as_spans()
    {
        var spans = ManualText.Inline("Open **Settings > Radio**, *as shown*, set `REAR` and see [the level](#setting-the-receive-level).");
        Assert.Equal("Open Settings > Radio, as shown, set REAR and see the level.", string.Concat(spans.Select(s => s.Text)));
        Assert.Contains(spans, s => s.Text == "Settings > Radio" && s.Bold && !s.Italic);
        Assert.Contains(spans, s => s.Text == "as shown" && s.Italic && !s.Bold);
        Assert.Contains(spans, s => s.Text == "REAR" && s.Code);
        Assert.Contains(spans, s => s.Text == "the level" && s.Link == "#setting-the-receive-level");
        // A star on its own (as in "5 * 3") isn't italic.
        Assert.Equal("5 * 3", string.Concat(ManualText.Inline("5 * 3").Select(s => s.Text)));
    }

    [Fact]
    public void Tables_paragraphs_and_bullets_are_read()
    {
        var blocks = ManualText.Parse(new[]
        {
            "Some words", "on two lines.", "",
            "- A bullet", "  that goes on.", "- Another",
            "",
            "| What you see | What to do |", "| --- | --- |", "| *A message.* | Click **Refresh** \\| or wait. |",
        });
        Assert.Equal("Some words on two lines.", string.Concat(((ManualParagraph)blocks[0]).Text.Select(s => s.Text)));
        Assert.Equal("A bullet that goes on.", string.Concat(((ManualBullet)blocks[1]).Text.Select(s => s.Text)));
        Assert.Equal("Another", string.Concat(((ManualBullet)blocks[2]).Text.Select(s => s.Text)));
        var table = (ManualTable)blocks[3];
        Assert.Single(table.Rows);
        Assert.Equal("Click Refresh | or wait.", string.Concat(table.Rows[0][1].Select(s => s.Text)));
        Assert.True(table.Rows[0][0][0].Italic);
    }

    [Fact]
    public void A_picture_comes_with_its_caption_and_an_inline_one_is_left_out()
    {
        // Since Dec 20, 2026 the Help page shows the manual's pictures (before, it left them out).
        var blocks = ManualText.Parse(new[]
        {
            "**The Help page** has this section too.", "",
            "![The Help page: RFpix's version](images/help-page.png)", "",
            "*The Help page, with the log buttons.*", "",
            "Words after it, and ![an inline picture](images/x.png) in a line.",
            "", "*Words in italics that aren't a caption stay.*",
            "", "![A picture with no caption](images/gallery.png)", "", "More words.",
        });
        var picture = Assert.IsType<ManualPicture>(blocks[1]);
        Assert.Equal("help-page.png", picture.File);
        Assert.Equal("The Help page: RFpix's version", picture.Description);
        Assert.Equal("The Help page, with the log buttons.", ManualText.Plain(picture.Caption!));
        Assert.Equal("Words after it, and  in a line.", ManualText.Plain(((ManualParagraph)blocks[2]).Text));
        Assert.Equal("Words in italics that aren't a caption stay.", ManualText.Plain(((ManualParagraph)blocks[3]).Text));
        Assert.Null(Assert.IsType<ManualPicture>(blocks[4]).Caption);
        Assert.Equal("More words.", ManualText.Plain(((ManualParagraph)blocks[5]).Text));
    }

    [Fact]
    public void Steps_checklists_bullets_inside_bullets_and_a_table_inside_a_bullet_are_read()
    {
        var blocks = ManualText.Parse(new[]
        {
            "1. Download **RFpix** and open it.", "2. Click **More info**,", "   then **Run anyway**.", "",
            "- [ ] **1. Enter your callsign.** Open **Settings**.",
            "  - **Yaesu FT-991A:** choose the *Enhanced COM Port*:", "",
            "    | Mode | Source |", "    | --- | --- |", "    | FM | 074 FM MIC SELECT |", "",
            "    The port menu starts out on DATA.",
            "  - **Icom IC-9700:** the first COM port.",
            "- [ ] **2. Pick your radio.**",
        });
        var one = Assert.IsType<ManualNumbered>(blocks[0]);
        Assert.Equal(1, one.Number);
        Assert.Equal("Download RFpix and open it.", ManualText.Plain(one.Text));
        Assert.Equal("Click More info, then Run anyway.", ManualText.Plain(((ManualNumbered)blocks[1]).Text));
        var step = Assert.IsType<ManualBullet>(blocks[2]);
        Assert.True(step.Checkbox);
        Assert.Equal(0, step.Indent);
        Assert.Equal("1. Enter your callsign. Open Settings.", ManualText.Plain(step.Text));   // (its "1." isn't a numbered step)
        var radio = Assert.IsType<ManualBullet>(blocks[3]);
        Assert.Equal(1, radio.Indent);
        Assert.False(radio.Checkbox);
        var table = Assert.IsType<ManualTable>(blocks[4]);
        Assert.Equal(2, table.Indent);
        Assert.Equal("074 FM MIC SELECT", ManualText.Plain(table.Rows[0][1]));
        Assert.Equal(2, Assert.IsType<ManualParagraph>(blocks[5]).Indent);
        Assert.Equal(1, Assert.IsType<ManualBullet>(blocks[6]).Indent);
        Assert.True(Assert.IsType<ManualBullet>(blocks[7]).Checkbox);
    }

    [Fact]
    public void The_manual_splits_into_its_sections_with_their_parts()
    {
        var md = "# RFpix User Manual\n\nVersion 1\n\n## Part 1: Setting up\n\n### 1. What RFpix is\nA\n#### More\nB\n"
               + "### 2. Installing\nC\n## Part 2: Receiving\n\n### 5. The Receive tab\nD";
        var sections = ManualText.Sections(md);
        Assert.Equal(new[] { "About this manual", "1. What RFpix is", "2. Installing", "5. The Receive tab" }, sections.Select(s => s.Heading));
        Assert.Equal(new[] { "", "Part 1: Setting up", "Part 1: Setting up", "Part 2: Receiving" }, sections.Select(s => s.Part));
        Assert.Equal(new[] { "A", "#### More", "B" }, sections[1].Lines);
        Assert.Equal("2-installing", sections[2].Anchor);
        Assert.Equal(1, ManualText.SectionOf(sections, "#more"));
        Assert.Equal(3, ManualText.SectionOf(sections, "#5-the-receive-tab"));
        Assert.Null(ManualText.SectionOf(sections, "#nowhere"));
    }

    [Theory]
    [InlineData("Setting the receive level", "setting-the-receive-level")]
    [InlineData("Listening to this PC's sound", "listening-to-this-pcs-sound")]
    [InlineData("9. Receiving RF-Hybrid", "9-receiving-rf-hybrid")]
    [InlineData("Getting help: the log", "getting-help-the-log")]
    public void Headings_get_GitHubs_link_names(string heading, string anchor) => Assert.Equal(anchor, ManualText.Anchor(heading));

    [Fact]
    public void The_whole_manual_as_carried_reads_with_every_picture_and_every_link_inside_it_found()
    {
        var sections = ManualText.Sections(ManualText.Manual());
        Assert.True(sections.Count >= 22, $"{sections.Count} sections");   // about this manual, then 1 to 21
        Assert.Equal("About this manual", sections[0].Title);
        Assert.Contains(sections, s => s.Heading == "20. Troubleshooting");
        int pictures = 0;
        foreach (var section in sections)
        {
            foreach (var block in ManualText.Parse(section.Lines))
            {
                if (block is ManualPicture picture)
                {
                    using var stream = ManualText.Picture(picture.File);
                    Assert.True(stream is not null, $"{picture.File} isn't carried");
                    pictures++;
                }
                var spans = block switch
                {
                    ManualParagraph p => p.Text, ManualBullet u => u.Text, ManualNumbered n => n.Text, ManualHeading h => h.Text,
                    ManualTable t => t.Rows.SelectMany(r => r.SelectMany(c => c)).Concat(t.Header.SelectMany(c => c)).ToList(),
                    _ => [],
                };
                foreach (var link in spans.Select(x => x.Link).OfType<string>().Where(l => l.StartsWith('#')))
                    Assert.True(ManualText.SectionOf(sections, link) is not null, $"{link} (in {section.Heading}) goes nowhere");
                // Nothing of the Markdown left showing: no "![", no "](", no "- [ ]".
                Assert.DoesNotContain(spans, x => x.Text.Contains("![") || x.Text.Contains("](") || x.Text.Contains("[ ]"));
            }
        }
        Assert.True(pictures >= 20, $"{pictures} pictures");
    }

    [Fact]
    public void A_search_finds_every_word_in_one_line_and_says_under_which_heading()
    {
        var md = "# M\n## Part 1: Setting up\n### 4. Settings\nThe Radio tab.\n#### Radio tab\nPick **VOX** under keying.\n"
               + "| Box | What |\n| --- | --- |\n| VOX delay | how long the radio waits |\n### 20. Troubleshooting\nNo vox here, just VOX.";
        var sections = ManualText.Sections(md);
        var hits = ManualText.Search(sections, "vox");
        Assert.Equal(3, hits.Count);
        Assert.Equal((0, "radio-tab", "Pick VOX under keying."), (hits[0].Section, hits[0].Anchor, hits[0].Snippet));
        Assert.Equal("VOX delay  ·  how long the radio waits", hits[1].Snippet);
        Assert.Equal((1, (string?)null), (hits[2].Section, hits[2].Anchor));
        Assert.Single(ManualText.Search(sections, "radio waits"));
        Assert.Equal(0, hits.Count(h => h.Snippet.Contains("**")));
        Assert.Empty(ManualText.Search(sections, "  "));
        Assert.Single(ManualText.Search(sections, "troubleshooting"));   // a section's own title
    }

    [Fact]
    public void A_long_line_found_is_cut_around_the_word()
    {
        var md = "# M\n### 1. One\n" + string.Join(" ", Enumerable.Repeat("word", 60)) + " FINDME " + string.Join(" ", Enumerable.Repeat("more", 60));
        var hit = Assert.Single(ManualText.Search(ManualText.Sections(md), "findme"));
        Assert.Contains("FINDME", hit.Snippet);
        Assert.StartsWith("…", hit.Snippet);
        Assert.EndsWith("…", hit.Snippet);
        Assert.True(hit.Snippet.Length <= 124, hit.Snippet);
    }

    [Theory]
    [InlineData("#setting-the-receive-level", ManualText.OnlineUrl + "#setting-the-receive-level")]
    [InlineData("RFPIX_FM_SPEC.md", "https://github.com/brandandon/RFpix/blob/main/docs/RFPIX_FM_SPEC.md")]
    [InlineData("https://example.com/page", "https://example.com/page")]
    public void A_link_opens_the_right_page(string link, string opens) => Assert.Equal(opens, ManualText.LinkTarget(link));
}
