// Templates in your own order, five favourites, short labels and text changed on the Send tab (0.9.0;
// designed with Dan, Dec 8, 2026). Each test uses its own settings and folder, never the real ones.

using RFpix.Settings;
using RFpix.Templates;
using Xunit;

namespace RFpix.Tests;

public class TemplateArrangementTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "rfpix-arrange-" + Guid.NewGuid().ToString("N"));
    private readonly AppSettings _settings = new();

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private OverlayTemplate Own(string name, string? label = null)
    {
        var t = new OverlayTemplate { Name = name, ShortLabel = label, Items = { new() { Kind = OverlayKind.Text, Text = "Hello" } } };
        TemplateStore.Save(t, _folder);
        return t;
    }

    private List<string> Names() => TemplateArrangement.Ordered(_settings, _folder).Select(t => t.Name).ToList();

    [Fact]
    public void Before_arranging_the_order_is_as_before_and_None_is_not_in_it()
    {
        Own("Zed");
        Own("Alpha");
        var expected = TemplateStore.BuiltIn.Select(t => t.Name).Concat(new[] { "Alpha", "Zed" });
        Assert.Equal(expected, Names());
        Assert.Equal(TemplateStore.BuiltIn.Take(5).Select(t => t.Name),
                     TemplateArrangement.FavouritesOf(TemplateArrangement.Ordered(_settings, _folder), _settings).Select(t => t.Name));
    }

    [Fact]
    public void A_template_moves_anywhere_built_in_ones_included_and_new_ones_come_at_the_end()
    {
        Own("Net QSL");
        var ordered = TemplateArrangement.Ordered(_settings, _folder);
        TemplateArrangement.Move(_settings, ordered, "Net QSL", 0);                       // dragged to the front
        TemplateArrangement.Move(_settings, TemplateArrangement.Ordered(_settings, _folder), "Date stamp", 1);   // a built-in one
        Assert.Equal(new[] { "Net QSL", "Date stamp", "Callsign bar" }, Names().Take(3));
        Own("Brand new");
        Assert.Equal("Brand new", Names()[^1]);
        // An arrow: one place later.
        var now = TemplateArrangement.Ordered(_settings, _folder);
        TemplateArrangement.Move(_settings, now, "Net QSL", 1);
        Assert.Equal(new[] { "Date stamp", "Net QSL" }, Names().Take(2));
    }

    [Fact]
    public void The_favourites_are_the_first_five_not_hidden()
    {
        TemplateArrangement.SetHidden(_settings, "CQ SSTV net", true);
        var favourites = TemplateArrangement.FavouritesOf(TemplateArrangement.Ordered(_settings, _folder), _settings);
        Assert.Equal(new[] { "Callsign bar", "Reply", "Reply with their picture", "Split", "Framed" }, favourites.Select(t => t.Name));
        Assert.Contains("CQ SSTV net", Names());   // still in the list, shown with Show hidden
        TemplateArrangement.SetHidden(_settings, "CQ SSTV net", false);
        Assert.Empty(_settings.HiddenTemplates);
    }

    [Fact]
    public void Labels_are_up_to_8_characters_RFpix_ones_kept_in_the_settings_yours_in_the_file()
    {
        var builtIn = TemplateStore.BuiltIn.First(t => t.Name == "CQ SSTV net");
        Assert.Equal("CQ", TemplateArrangement.Label(_settings, builtIn));
        TemplateArrangement.SetLabel(_settings, builtIn, "Net CQ call");
        Assert.Equal("Net CQ c", TemplateArrangement.Label(_settings, builtIn));
        Assert.Equal("CQ", builtIn.ShortLabel);   // RFpix's own isn't changed

        var mine = Own("My reply to the net");
        Assert.Equal("My reply", TemplateArrangement.Label(_settings, mine));   // no label: the start of its name
        TemplateArrangement.SetLabel(_settings, mine, "73");
        Assert.Equal("73", TemplateStore.Find("My reply to the net", _folder)!.ShortLabel);   // saved in its file
    }

    [Fact]
    public void A_renamed_template_keeps_its_place_hiding_texts_and_being_in_use()
    {
        Own("Old");
        TemplateArrangement.Move(_settings, TemplateArrangement.Ordered(_settings, _folder), "Old", 0);
        TemplateArrangement.SetHidden(_settings, "Old", true);
        var t = TemplateStore.Find("Old", _folder)!;
        TemplateArrangement.SetText(_settings, t, 0, "Changed");
        _settings.TemplateName = "Old";
        t.Name = "New";
        TemplateStore.Save(t, _folder);
        TemplateArrangement.Renamed(_settings, "Old", "New");
        Assert.Equal("New", Names()[0]);
        Assert.True(TemplateArrangement.IsHidden(_settings, "New"));
        Assert.Equal("Changed", TemplateArrangement.Text(_settings, t, 0));
        Assert.Equal("New", _settings.TemplateName);
    }

    [Fact]
    public void Text_changed_on_the_Send_tab_is_remembered_and_the_template_is_not_changed()
    {
        var t = new OverlayTemplate
        {
            Name = "Message",
            Items =
            {
                new() { Kind = OverlayKind.Text, Text = "Test", OnSendTab = true, SendTabName = "Message" },
                new() { Kind = OverlayKind.Text, Text = "de %me" },
            },
        };
        Assert.Equal(new[] { 0 }, TemplateArrangement.SendTabItems(t).Select(x => x.Index));
        Assert.Equal("Test", TemplateArrangement.Text(_settings, t, 0));
        TemplateArrangement.SetText(_settings, t, 0, "Thanks for the net");
        var sent = TemplateArrangement.WithTexts(_settings, t);
        Assert.Equal("Thanks for the net", sent.Items[0].Text);
        Assert.Equal("Test", t.Items[0].Text);
        TemplateArrangement.SetText(_settings, t, 0, "Test");   // ↺: the template's own text, nothing to remember
        Assert.Empty(_settings.TemplateTexts);
        var plain = new OverlayTemplate { Items = { new() { Kind = OverlayKind.Text, Text = "x" } } };
        Assert.Same(plain, TemplateArrangement.WithTexts(_settings, plain));   // nothing to change: drawn as it is
    }

    [Fact]
    public void The_new_settings_are_kept_in_the_template_file_and_old_files_still_read()
    {
        var t = new OverlayTemplate { Name = "Saved", ShortLabel = "QSL", Items = { new() { Kind = OverlayKind.Text, Text = "x", OnSendTab = true, SendTabName = "Note" } } };
        var back = OverlayTemplate.FromJson(t.ToJson());
        Assert.Equal(("QSL", true, "Note"), (back.ShortLabel, back.Items[0].OnSendTab, back.Items[0].SendTabName));
        var old = OverlayTemplate.FromJson("{\"Name\":\"Old\",\"FormatVersion\":1,\"Items\":[{\"Kind\":0,\"Text\":\"hi\"}]}");
        Assert.Equal((null, false), (old.ShortLabel, old.Items[0].OnSendTab));
        Assert.Equal("QSL", t.Copy("Copied").ShortLabel);
    }

    [Fact]
    public void RFpix_templates_come_with_short_labels()
    {
        Assert.Equal(new[] { "Bar", "CQ", "Reply", "Pic", "Split", "Frame", "Date" }, TemplateStore.BuiltIn.Select(t => t.ShortLabel));
        Assert.All(TemplateStore.BuiltIn, t => Assert.True(t.ShortLabel!.Length <= TemplateArrangement.LabelLength));
    }
}
