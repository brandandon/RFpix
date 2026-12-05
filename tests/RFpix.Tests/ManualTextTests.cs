// ManualTextTests.cs - the user manual RFpix carries for the Help page (Help/ManualText.cs): it's there, its
// Troubleshooting section is found, and the Markdown the manual uses comes out right.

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
        Assert.DoesNotContain(headings, h => h.StartsWith("15."));   // it stops at the next section (Glossary)
        var tables = blocks.OfType<ManualTable>().ToList();
        Assert.True(tables.Count >= 3);
        foreach (var table in tables)
        {
            Assert.Equal(2, table.Header.Count);
            Assert.All(table.Rows, row => Assert.Equal(2, row.Count));   // (a stray "|" in a cell would show here)
        }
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

    [Theory]
    [InlineData("#setting-the-receive-level", ManualText.OnlineUrl + "#setting-the-receive-level")]
    [InlineData("RFPIX_FM_SPEC.md", "https://github.com/brandandon/RFpix/blob/main/docs/RFPIX_FM_SPEC.md")]
    [InlineData("https://example.com/page", "https://example.com/page")]
    public void A_link_opens_the_right_page(string link, string opens) => Assert.Equal(opens, ManualText.LinkTarget(link));
}
