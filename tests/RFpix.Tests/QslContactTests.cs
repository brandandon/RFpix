// QslContactTests.cs - the QSL card and log filled from one place (designed with Dan, Dec 12, 2026): the card's locked
// log items and QSO table, the starter card like KD9DD's paper one, older cards keeping their look, the shared contact
// (start and end times, cleared after Log), the log's end time, and the suggested report.

using RFpix.Imaging;
using RFpix.Logbook;
using RFpix.Settings;
using RFpix.Templates;
using Xunit;

namespace RFpix.Tests;

[CollectionDefinition("The contact, on its own", DisableParallelization = true)]
public class ContactCollection { }

public class QslCardItemTests
{
    private static readonly DateTime When = new(2026, 12, 12, 19, 31, 0, DateTimeKind.Utc);

    private static TemplateFields Fields() =>
        new("KD9DD", "K0DJK", "Mike", "595", When, Freq: "14.230", Band: "20m", Mode: "Martin 1",
            RstReceived: "575", Grid: "EN34", Comment: "Tnx fer the QSO");

    [Fact]
    public void The_starter_card_is_laid_out_like_a_paper_QSL_card()
    {
        var card = QslCards.Starter("My card");
        Assert.Equal("#FFFFFF", card.BackgroundColor);
        var on = card.Items.Where(i => !i.Off).ToList();
        Assert.Contains(on, i => i.Text == "73!");
        Assert.Contains(on, i => i.Text == "Pls QSL Tnx");
        var with = Assert.Single(on, i => i.Field == QslField.QsoWith);
        Assert.Equal("Confirming QSO with:", with.Label);
        var table = Assert.Single(card.Items, i => i.Kind == OverlayKind.Table);
        Assert.False(table.Off);
        Assert.Equal(new[] { "Date", "UTC", "MHz", "Mode", "RST" }, table.Columns!.Where(c => c.On).Select(c => c.Heading));
        // The other log items are there, switched off.
        foreach (var f in new[] { QslField.Name, QslField.RstReceived, QslField.Grid, QslField.Comment })
            Assert.True(Assert.Single(card.Items, i => i.Field == f).Off);
        // Everything inside the safe area, so no mode trims it.
        foreach (var i in on)
        {
            Assert.InRange(i.X, QslCards.SafeMargin, 1 - QslCards.SafeMargin);
            Assert.InRange(i.X + i.Width, QslCards.SafeMargin, 1 - QslCards.SafeMargin);
        }
    }

    [Fact]
    public void A_log_item_shows_its_words_then_the_value()
    {
        var item = new OverlayItem { Kind = OverlayKind.Text, Field = QslField.QsoWith, Label = "Confirming QSO with:" };
        Assert.Equal("Confirming QSO with: K0DJK", OverlayRenderer.TextOf(item, Fields()));
        Assert.Equal("Confirming QSO with:", OverlayRenderer.TextOf(item, Fields() with { To = "" }));
        item.Label = "";
        Assert.Equal("K0DJK", OverlayRenderer.TextOf(item, Fields()));
        Assert.Equal("EN34", OverlayRenderer.TextOf(new OverlayItem { Field = QslField.Grid }, Fields()));
        Assert.Equal("575", OverlayRenderer.TextOf(new OverlayItem { Field = QslField.RstReceived }, Fields()));
        Assert.Equal("Tnx fer the QSO", OverlayRenderer.TextOf(new OverlayItem { Field = QslField.Comment }, Fields()));
        Assert.Equal("Mike", OverlayRenderer.TextOf(new OverlayItem { Field = QslField.Name }, Fields()));
    }

    [Fact]
    public void The_table_shows_the_time_the_card_goes_out_in_UTC()
    {
        var f = Fields();
        Assert.Equal("12 Dec 2026", f.Value(QsoColumnKind.Date));
        Assert.Equal("1931", f.Value(QsoColumnKind.Utc));
        Assert.Equal("14.230", f.Value(QsoColumnKind.Mhz));
        Assert.Equal("20m", f.Value(QsoColumnKind.Band));
        Assert.Equal("Martin 1", f.Value(QsoColumnKind.Mode));
        Assert.Equal("595", f.Value(QsoColumnKind.RstSent));
        Assert.Equal("575", f.Value(QsoColumnKind.RstReceived));
        // Local time is turned into UTC (Chicago, 6 hours behind).
        var local = f with { When = new DateTimeOffset(2026, 12, 12, 13, 31, 0, TimeSpan.FromHours(-6)).UtcDateTime.ToLocalTime() };
        Assert.Equal("1931", local.Value(QsoColumnKind.Utc));
    }

    [Fact]
    public void The_table_is_drawn_and_a_switched_off_item_is_not()
    {
        var white = Plain(1280, 992, 255);
        var card = QslCards.Starter("Card");
        var drawn = OverlayRenderer.Draw(white, card, Fields());
        // The table's area has black lines and letters.
        var table = card.Items.Single(i => i.Kind == OverlayKind.Table);
        Assert.True(DarkShare(drawn, table) > 0.03);
        // Switched off: nothing of it drawn.
        table.Off = true;
        var without = OverlayRenderer.Draw(white, card, Fields());
        Assert.Equal(0, DarkShare(without, table, insideOnly: true));
    }

    [Fact]
    public void Fewer_columns_give_each_more_room()
    {
        var white = Plain(1280, 992, 255);
        var table = new OverlayItem { Kind = OverlayKind.Table, X = 0.05, Y = 0.3, Width = 0.9, Height = 0.3, Color = "#000000",
                                      OutlineColor = null, Opacity = 0, LineColor = "#000000", Thickness = 0.004, Columns = QsoColumn.Defaults() };
        var card = new OverlayTemplate { Name = "T", Items = { table } };
        double five = DarkShare(OverlayRenderer.Draw(white, card, Fields()), table);
        foreach (var c in table.Columns!) c.On = c.Kind is QsoColumnKind.Utc or QsoColumnKind.RstSent;
        double two = DarkShare(OverlayRenderer.Draw(white, card, Fields()), table);
        Assert.True(two > 0 && five > 0);
        Assert.NotEqual(five, two);
    }

    [Fact]
    public void An_older_card_gets_the_log_items_switched_off_and_looks_the_same()
    {
        // A 0.9.0 card: %codes only.
        var old = new OverlayTemplate
        {
            Name = "Old", Qsl = true, BackgroundColor = "#1E3A5F",
            Items =
            {
                new() { Kind = OverlayKind.Text, X = 0.06, Y = 0.06, Width = 0.6, Height = 0.2, Text = "%me", Size = 0.17, Color = "#FFE14D" },
                new() { Kind = OverlayKind.Text, X = 0.09, Y = 0.52, Width = 0.82, Height = 0.11, Text = "To %to  RST %rst", Size = 0.075 },
            },
        };
        var before = OverlayRenderer.Draw(Plain(1280, 992, 40), old, Fields());
        var upgraded = QslCards.WithLogItems(old.Copy());
        Assert.Equal(2 + 6, upgraded.Items.Count);   // the table and five log items
        Assert.All(upgraded.Items.Skip(2), i => Assert.True(i.Off));
        Assert.Equal("#FFE14D", upgraded.Items.Single(i => i.Field == QslField.QsoWith).Color);   // the card's own look
        var after = OverlayRenderer.Draw(Plain(1280, 992, 40), upgraded, Fields());
        Assert.Equal(before.Bgra, after.Bgra);
        // Done once only.
        Assert.Equal(upgraded.Items.Count, QslCards.WithLogItems(upgraded).Items.Count);
    }

    [Fact]
    public void A_card_keeps_its_table_and_log_items_in_its_file()
    {
        var card = QslCards.Starter("Card");
        var table = card.Items.Single(i => i.Kind == OverlayKind.Table);
        table.Columns!.Single(c => c.Kind == QsoColumnKind.Band).On = true;
        table.Columns!.Single(c => c.Kind == QsoColumnKind.RstSent).Heading = "UR RST";
        card.Items.Single(i => i.Field == QslField.Grid).Off = false;
        var again = OverlayTemplate.FromJson(card.ToJson());
        var t2 = again.Items.Single(i => i.Kind == OverlayKind.Table);
        Assert.True(t2.Columns!.Single(c => c.Kind == QsoColumnKind.Band).On);
        Assert.Equal("UR RST", t2.Columns!.Single(c => c.Kind == QsoColumnKind.RstSent).Heading);
        Assert.False(again.Items.Single(i => i.Field == QslField.Grid).Off);
        Assert.Equal("Confirming QSO with:", again.Items.Single(i => i.Field == QslField.QsoWith).Label);
        // A copy's columns are its own.
        var copy = t2.Copy();
        copy.Columns![0].On = false;
        Assert.True(t2.Columns![0].On);
    }

    [Fact]
    public void A_table_showing_MHz_or_the_band_needs_a_frequency()
    {
        var card = QslCards.Starter("Card");
        Assert.True(card.ShowsFrequency());
        var table = card.Items.Single(i => i.Kind == OverlayKind.Table);
        foreach (var c in table.Columns!) if (c.Kind is QsoColumnKind.Mhz or QsoColumnKind.Band) c.On = false;
        Assert.False(card.ShowsFrequency());
        table.Columns!.Single(c => c.Kind == QsoColumnKind.Band).On = true;
        Assert.True(card.ShowsFrequency());
        table.Off = true;
        Assert.False(card.ShowsFrequency());
    }

    private static DecodedPicture Plain(int w, int h, byte v)
    {
        var bgra = new byte[w * h * 4];
        for (int i = 0; i < bgra.Length; i += 4) { bgra[i] = bgra[i + 1] = bgra[i + 2] = v; bgra[i + 3] = 255; }
        return new DecodedPicture(w, h, bgra);
    }

    // The share of an item's rectangle that's dark (a little inside its edges when insideOnly).
    private static double DarkShare(DecodedPicture p, OverlayItem item, bool insideOnly = false)
    {
        int x0 = (int)(item.X * p.Width), y0 = (int)(item.Y * p.Height), x1 = (int)((item.X + item.Width) * p.Width), y1 = (int)((item.Y + item.Height) * p.Height);
        int dark = 0, all = 0;
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                all++;
                if (p.Bgra[(y * p.Width + x) * 4 + 1] < 100) dark++;
            }
        return all == 0 ? 0 : (double)dark / all;
    }
}

[Collection("The contact, on its own")]
public class ContactTests : IDisposable
{
    private readonly AppSettings _settings = new();

    public ContactTests() => Contact.Testing = _settings;
    public void Dispose() => Contact.Testing = null;

    [Fact]
    public void One_set_of_values_for_the_card_and_the_log()
    {
        object? heardBy = "nobody";
        void Heard(object? by) => heardBy = by;
        Contact.Changed += Heard;
        try
        {
            Contact.Set("send tab", call: "k0djk", name: "Mike", rstSent: "595", rstReceived: "575", grid: "EN34", comment: "Tnx");
            Assert.Equal("send tab", heardBy);
            Assert.Equal("K0DJK", _settings.TemplateTo);
            Assert.Equal("Mike", _settings.TemplateToName);
            Assert.Equal("595", _settings.TemplateRst);
            Assert.Equal("575", _settings.ContactRstReceived);
            Assert.Equal("EN34", _settings.ContactGrid);
            Assert.Equal("Tnx", _settings.ContactComment);
            heardBy = "nobody";
            Contact.Set("log qso", call: "K0DJK", name: "Mike");   // nothing new: nobody told
            Assert.Equal("nobody", heardBy);
        }
        finally { Contact.Changed -= Heard; }
    }

    [Fact]
    public void The_start_is_the_first_picture_to_or_from_the_call()
    {
        var t0 = DateTime.UtcNow.AddMinutes(-10);
        Contact.Set(null, call: "K0DJK");
        Assert.Null(Contact.StartUtc);
        Contact.Picture("W9BED", t0);          // someone else
        Assert.Null(Contact.StartUtc);
        Contact.Picture("k0djk", t0);          // our answer went out
        Assert.Equal(t0, Contact.StartUtc);
        Contact.Picture("K0DJK", t0.AddMinutes(3));   // later pictures don't move it
        Assert.Equal(t0, Contact.StartUtc);
        // A new call starts again, from its last picture if that's recent.
        var heard = new LastPicture("W9BED", DateTime.UtcNow.AddMinutes(-2), false, "Martin 1");
        Contact.Set(null, call: "W9BED", last: heard);
        Assert.Equal(heard.ReceivedUtc, Contact.StartUtc);
    }

    [Fact]
    public void A_picture_heard_with_no_contact_makes_one()
    {
        Contact.Clear(null);
        var heard = new LastPicture("N3CHX", DateTime.UtcNow.AddMinutes(-1), true, "HamDRM");
        Contact.Heard(heard);
        Assert.Equal("N3CHX", Contact.Call);
        Assert.Equal(heard.ReceivedUtc, Contact.StartUtc);
        // Another station's picture doesn't take over a contact in progress.
        Contact.Heard(new LastPicture("W9BED", DateTime.UtcNow, false, "Scottie 1"));
        Assert.Equal("N3CHX", Contact.Call);
    }

    [Fact]
    public void Log_QSO_gets_a_start_and_an_end_and_Log_clears_the_contact()
    {
        var start = DateTime.UtcNow.AddMinutes(-6);
        Contact.Set(null, call: "K0DJK", name: "Mike", rstSent: "595", rstReceived: "575", grid: "EN34");
        Contact.Picture("K0DJK", start);
        var end = DateTime.UtcNow;
        var q = Contact.Draft(new LastPicture("K0DJK", start.AddMinutes(2), false, "Martin 1"), end, 14_230_000, "kd9dd", "EM48");
        Assert.Equal("K0DJK", q.Call);
        Assert.Equal(start, q.StartUtc);
        Assert.Equal(end, q.EndUtc);
        Assert.Equal(14.23, q.FrequencyMHz);
        Assert.Equal(("595", "575", "EN34"), (q.RstSent, q.RstReceived, q.Grid));
        Assert.Equal("Martin 1", q.Comment);   // their picture's mode, with no comment typed
        Assert.Equal("KD9DD", q.MyCall);
        string adif = Adif.Record(q);
        Assert.Contains($"<time_off:6>{end:HHmmss}", adif);
        Assert.Contains($"<qso_date_off:8>{end:yyyyMMdd}", adif);

        _settings.TemplateQsy = "14.236";
        Contact.Clear(null);
        Assert.Equal(("", "", "", "", "", ""), (Contact.Call, Contact.Name, Contact.RstSent, Contact.RstReceived, Contact.Grid, Contact.Comment));
        Assert.Null(Contact.StartUtc);
        Assert.Equal("14.236", _settings.TemplateQsy);   // not the contact's: kept
    }

    [Fact]
    public void A_contact_with_no_start_starts_at_its_end()
    {
        Contact.Clear(null);
        Contact.Set(null, call: "W9BED");
        var end = DateTime.UtcNow;
        var q = Contact.Draft(null, end, null, "KD9DD", "");
        Assert.Equal(end, q.StartUtc);
        Assert.Null(q.FrequencyMHz);
        Assert.DoesNotContain("time_off", Adif.Record(q with { EndUtc = null }));
    }
}

public class SuggestedReportTests
{
    [Theory]
    [InlineData(ReportStyle.Both, "595 P5")]
    [InlineData(ReportStyle.Rsv, "595")]
    [InlineData(ReportStyle.P, "P5")]
    public void A_whole_HamDRM_picture_at_good_quality_is_595_P5(ReportStyle style, string report) =>
        Assert.Equal(report, Reports.Suggest(Reports.Digital(26), style));

    [Fact]
    public void Weaker_signals_give_lower_reports()
    {
        Assert.Equal("555 P5", Reports.Suggest(Reports.Digital(12), ReportStyle.Both));   // just enough for HamDRM: S5
        Assert.Equal("352 P2", Reports.Suggest(Reports.Hybrid(0, "P2"), ReportStyle.Both));
        Assert.Equal("534 P4", Reports.Suggest(Reports.Hybrid(-6, "P4"), ReportStyle.Both));   // a good picture through a weak signal
        Assert.Equal("595 P5", Reports.Suggest(Reports.Analog(30, 1), ReportStyle.Both));
        Assert.Equal("463 P3", Reports.Suggest(Reports.Analog(10, 1), ReportStyle.Both));
        Assert.Equal("362 P2", Reports.Suggest(Reports.Analog(10, 0.5), ReportStyle.Both));   // cut short: one less
        Assert.Equal("231 P1", Reports.Suggest(Reports.Analog(1, 1), ReportStyle.Both));
    }

    [Fact]
    public void An_analog_picture_measures_its_tones_against_the_noise()
    {
        // A clean Martin 1 against the same with noise: the noisy one's tones stand lower above the noise.
        var mode = RFpix.Analog.SstvModes.Get(RFpix.Analog.SstvMode.Martin1);
        var bgra = new byte[320 * 256 * 4];
        for (int i = 0; i < bgra.Length; i += 4) { bgra[i] = (byte)(i / 4 % 320 * 255 / 319); bgra[i + 1] = 128; bgra[i + 2] = (byte)(i / 4 / 320); bgra[i + 3] = 255; }
        var sound = RFpix.Analog.SstvEncoder.Audio(new DecodedPicture(320, 256, bgra), mode);
        double? Measure(double noise)
        {
            var rx = new RFpix.Analog.SstvReceiver();
            RFpix.Analog.SstvPicture? got = null;
            rx.Finished += p => got = p;
            var random = new Random(3);
            var audio = new float[sound.Length + 96000];
            for (int i = 0; i < audio.Length; i++)
                audio[i] = (float)((i >= 48000 && i - 48000 < sound.Length ? sound[i - 48000] : 0) + noise * (random.NextDouble() * 2 - 1));
            for (int at = 0; at < audio.Length; at += 4800) rx.AddSamples(audio.AsSpan(at, Math.Min(4800, audio.Length - at)));
            rx.End();
            return got?.ToneToNoiseDb;
        }
        double? clean = Measure(0.02), noisy = Measure(0.3);
        Assert.NotNull(clean);
        Assert.NotNull(noisy);
        Assert.True(clean > noisy + 6, $"clean {clean:0.0} dB, noisy {noisy:0.0} dB");
    }
}
