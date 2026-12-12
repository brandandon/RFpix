// TemplateQslTests.cs - 0.9.0 (designed with Dan, Dec 8, 2026): resizing template items from any corner, items hidden
// for one picture, the %freq %band %mode codes, and QSL cards (up to four, 1280 x 992, a background picture or colour).

using RFpix.Imaging;
using RFpix.Templates;
using SkiaSharp;
using Xunit;

namespace RFpix.Tests;

public class TemplateQslTests : IDisposable
{
    private readonly string _templates = Path.Combine(Path.GetTempPath(), "rfpix-qsl-" + Guid.NewGuid().ToString("N"));
    private string _folder => Path.Combine(_templates, "QSL cards");   // as in RFpix: inside the templates folder

    public void Dispose()
    {
        try { Directory.Delete(_templates, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    // ---- resizing from any corner ----

    [Fact]
    public void An_item_against_the_right_edge_grows_from_its_left_corners()
    {
        var start = (X: 0.58, Y: 0.04, W: 0.38, H: 0.38);   // a received picture as it's first placed
        // The lower-right corner can hardly grow: the edge is in the way...
        var right = OverlayGeometry.Resized(start, OverlayCorner.BottomRight, 0.3, 0.1);
        Assert.Equal(1.0, right.X + right.W, 6);
        Assert.Equal(0.42, right.W, 6);
        // ...the lower-left one grows it leftwards and down, the opposite corner staying put.
        var left = OverlayGeometry.Resized(start, OverlayCorner.BottomLeft, -0.2, 0.1);
        Assert.Equal(0.38, left.X, 6);
        Assert.Equal(0.58, left.W, 6);
        Assert.Equal(0.48, left.H, 6);
        Assert.Equal(start.X + start.W, left.X + left.W, 6);
        Assert.Equal(start.Y, left.Y, 6);
    }

    [Fact]
    public void Each_corner_keeps_the_opposite_one_still_and_the_item_inside_the_picture()
    {
        var start = (X: 0.3, Y: 0.3, W: 0.4, H: 0.4);
        var tl = OverlayGeometry.Resized(start, OverlayCorner.TopLeft, -0.5, -0.5);   // past the top-left of the picture
        Assert.Equal((0.0, 0.0), (tl.X, tl.Y));
        Assert.Equal(0.7, tl.X + tl.W, 6);
        Assert.Equal(0.7, tl.Y + tl.H, 6);
        var tr = OverlayGeometry.Resized(start, OverlayCorner.TopRight, 0.1, 0.1);
        Assert.Equal(0.3, tr.X, 6);
        Assert.Equal(0.5, tr.W, 6);
        Assert.Equal(0.4, tr.Y, 6);
        Assert.Equal(0.3, tr.H, 6);
        // Never smaller than the smallest size, however far a corner is dragged across.
        var tiny = OverlayGeometry.Resized(start, OverlayCorner.BottomRight, -1, -1);
        Assert.Equal(OverlayGeometry.MinSize, tiny.W, 6);
        Assert.Equal(OverlayGeometry.MinSize, tiny.H, 6);
        Assert.Equal((0.3, 0.3), (tiny.X, tiny.Y));
    }

    [Fact]
    public void Moving_keeps_an_item_inside_and_the_corner_under_the_pointer_is_found()
    {
        Assert.Equal((0.6, 0.0), OverlayGeometry.Moved((0.5, 0.1, 0.4, 0.2), 0.5, -0.5));
        Assert.Equal(OverlayCorner.TopLeft, OverlayGeometry.CornerAt(101, 99, 100, 100, 50, 40, 6));
        Assert.Equal(OverlayCorner.BottomRight, OverlayGeometry.CornerAt(150, 140, 100, 100, 50, 40, 6));
        Assert.Equal(OverlayCorner.BottomLeft, OverlayGeometry.CornerAt(98, 141, 100, 100, 50, 40, 6));
        Assert.Null(OverlayGeometry.CornerAt(125, 120, 100, 100, 50, 40, 6));
        Assert.Equal(4, OverlayGeometry.Corners(0, 0, 10, 10).Count());
    }

    // ---- hiding an item for one picture ----

    [Fact]
    public void A_hidden_item_isnt_drawn_and_isnt_saved()
    {
        var picture = new DecodedPicture(40, 30, Enumerable.Repeat((byte)255, 40 * 30 * 4).ToArray());   // white
        var t = new OverlayTemplate { Items = { new() { Kind = OverlayKind.Box, X = 0, Y = 0, Width = 1, Height = 1, Fill = "#000000", Opacity = 1 } } };
        var fields = TemplateFields.Sample(null, null);
        Assert.Equal(0, OverlayRenderer.Draw(picture, t, fields).Bgra[0]);       // the black box
        t.Items[0].Hidden = true;
        Assert.Equal(255, OverlayRenderer.Draw(picture, t, fields).Bgra[0]);     // hidden: the picture as it was
        Assert.True(t.Copy().Items[0].Hidden);                                    // a copy for the Send tab keeps it
        Assert.DoesNotContain("Hidden", t.ToJson());                             // but it's never saved
    }

    // ---- the QSL codes ----

    [Fact]
    public void Frequency_band_and_mode_fill_in()
    {
        var f = new TemplateFields("N0CALL", "N0ABC", "", "595", new DateTime(2026, 12, 8, 20, 30, 0, DateTimeKind.Utc),
                                   Freq: TemplateFields.FreqText(14.23), Band: "20m", Mode: "RF-Hybrid DD60");
        Assert.Equal("14.230 MHz 20m RF-Hybrid DD60", f.Fill("%freq MHz  %band  %mode"));
        Assert.Equal("de N0CALL to N0ABC", f.Fill("de %me to %to"));   // %mode doesn't upset %me
        Assert.Equal("432.100", TemplateFields.FreqText(432.1));
        Assert.Contains("%freq", TemplateFields.Codes);
        Assert.Contains("%band", TemplateFields.Codes);
        Assert.Contains("%mode", TemplateFields.Codes);
        var card = QslCards.Starter("Card");
        Assert.True(card.ShowsFrequency());   // the starter card needs a frequency (its QSO table's MHz column, Dec 12, 2026)
    }

    [Fact]
    public void A_preview_with_no_frequency_shows_a_sample_but_sending_never_does()
    {
        var empty = new TemplateFields("N0CALL", "N0ABC", "", "595", DateTime.UtcNow, Mode: "RF-FM+ FM 6");
        Assert.Equal("MHz RF-FM+ FM 6", empty.Fill("%freq MHz %band %mode"));                                  // sending: nothing made up
        Assert.Equal("14.230 MHz 20m RF-FM+ FM 6", (empty with { Preview = true }).Fill("%freq MHz %band %mode"));   // a preview
        var real = empty with { Preview = true, Freq = "7.171", Band = "40m" };
        Assert.Equal("7.171 MHz 40m", real.Fill("%freq MHz %band"));                                            // a real one wins
    }

    // ---- QSL cards ----

    [Fact]
    public void Up_to_four_cards_are_kept_apart_from_the_templates()
    {
        for (int i = 1; i <= QslCards.Most; i++) QslCards.Save(QslCards.Starter($"Card {i}"), _folder);
        Assert.Equal(QslCards.Most, QslCards.All(_folder).Count);
        Assert.All(QslCards.All(_folder), c => Assert.True(c.Qsl));
        var fifth = Assert.Throws<ArgumentException>(() => QslCards.Save(QslCards.Starter("Card 5"), _folder));
        Assert.Contains("up to 4", fifth.Message);
        // A card already saved can still be saved again (changed or renamed).
        var first = QslCards.Find("Card 1", _folder)!;
        first.Name = "Shack card";
        QslCards.Save(first, _folder);
        Assert.NotNull(QslCards.Find("Shack card", _folder));
        Assert.Throws<ArgumentException>(() => { var c = QslCards.Find("Card 2", _folder)!; c.Name = "shack card"; QslCards.Save(c, _folder); });
        QslCards.Delete(QslCards.Find("Card 3", _folder)!);
        Assert.Equal(3, QslCards.All(_folder).Count);
        // None of them are templates.
        Assert.DoesNotContain(TemplateStore.All(_templates), t => t.Name.StartsWith("Card") || t.Name.StartsWith("Shack"));
    }

    [Fact]
    public void A_card_keeps_its_background_through_saving_and_copying()
    {
        var card = QslCards.Starter("Card");
        card.BackgroundData = QslCards.ImportBackground(Png(300, 200, SKColors.Red));
        (card.BackgroundZoom, card.BackgroundX, card.BackgroundY, card.BackgroundColor) = (2, 0.4, 0.6, "#112233");
        QslCards.Save(card, _folder);
        var back = QslCards.Find("Card", _folder)!;
        Assert.Equal((2.0, 0.4, 0.6, "#112233"), (back.BackgroundZoom, back.BackgroundX, back.BackgroundY, back.BackgroundColor));
        Assert.Equal(card.BackgroundData, back.BackgroundData);
        var copy = back.Copy("Card copy");
        Assert.True(copy.Qsl);
        Assert.Equal(back.BackgroundData, copy.BackgroundData);
        Assert.Equal(back.BackgroundZoom, copy.BackgroundZoom);
    }

    [Fact]
    public void The_background_is_1280_by_992_in_its_colour_or_its_picture()
    {
        var plain = QslCards.Starter("Plain");
        plain.BackgroundColor = "#204060";
        var b = QslCards.Background(plain);
        Assert.Equal((QslCards.Width, QslCards.Height), (b.Width, b.Height));
        Assert.Equal((0x60, 0x40, 0x20), (b.Bgra[0], b.Bgra[1], b.Bgra[2]));   // BGRA
        var red = QslCards.Starter("Red");
        red.BackgroundData = QslCards.ImportBackground(Png(1000, 1000, SKColors.Red));   // square: its top and bottom trimmed
        var r = QslCards.Background(red);
        int mid = (QslCards.Height / 2 * QslCards.Width + QslCards.Width / 2) * 4;
        Assert.True(r.Bgra[mid + 2] > 200 && r.Bgra[mid] < 60, "the picture covers the card");
        Assert.True(r.Bgra[2] > 200, "even at the corners: covered, never letterboxed");
    }

    [Fact]
    public void A_big_background_is_kept_no_bigger_than_twice_the_card()
    {
        var data = QslCards.ImportBackground(Png(4000, 3000, SKColors.Blue))!;
        using var kept = SKBitmap.Decode(Convert.FromBase64String(data));
        Assert.Equal(QslCards.BackgroundSide, Math.Max(kept.Width, kept.Height));
        Assert.Null(QslCards.ImportBackground(new byte[] { 1, 2, 3 }));   // not a picture
    }

    [Fact]
    public void The_background_shows_as_much_as_covers_the_card_and_stays_inside_when_dragged()
    {
        // A wide picture (2:1) shows its full height and the card's share of its width.
        var (w, h) = QslCards.ViewSize(2000, 1000, zoom: 1);
        Assert.Equal(1.0, h, 6);
        Assert.Equal((double)QslCards.Width / QslCards.Height / 2, w, 6);
        // Zoomed in twice: half as much each way.
        var (w2, h2) = QslCards.ViewSize(2000, 1000, zoom: 2);
        Assert.Equal(w / 2, w2, 6);
        Assert.Equal(0.5, h2, 6);
        // Dragged far: the view stops at the picture's edge.
        var card = QslCards.Starter("Pan");
        card.BackgroundData = QslCards.ImportBackground(Png(2000, 1000, SKColors.Green));
        QslCards.Pan(card, -5, 0);   // dragged a long way left: the picture's right part comes into view
        Assert.Equal(1 - w / 2, card.BackgroundX, 6);
        Assert.Equal(0.5, card.BackgroundY, 6);   // at zoom 1 it already fills the height: nothing to move
    }

    [Fact]
    public void The_starter_cards_text_sits_inside_the_safe_area()
    {
        double m = QslCards.SafeMargin;
        foreach (var item in QslCards.Starter("Card").Items.Where(i => i.Kind == OverlayKind.Text))
        {
            Assert.True(item.X >= m && item.Y >= m, $"\"{item.Text}\" starts outside the safe area");
            Assert.True(item.X + item.Width <= 1 - m + 1e-9 && item.Y + item.Height <= 1 - m + 1e-9, $"\"{item.Text}\" ends outside the safe area");
        }
    }

    private static byte[] Png(int w, int h, SKColor colour)
    {
        using var bitmap = new SKBitmap(w, h);
        bitmap.Erase(colour);
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }
}
