// SendReceivedPictureTests.cs - the Send tab's received picture, picked from thumbnails (Dan, Dec 10, 2026).

using RFpix.Gallery;
using RFpix.Views;
using Xunit;

namespace RFpix.Tests;

public class SendReceivedPictureTests
{
    [Fact]
    public void Each_is_labelled_with_its_callsign_and_the_time_or_its_date_if_not_today()
    {
        var now = new DateTime(2026, 12, 10, 11, 30, 0);
        Assert.Equal(("K0DJK", "08:05"), SendPage.ReceivedLabel(new GalleryEntry("a.png", new DateTime(2026, 12, 10, 8, 5, 0), Callsign: "K0DJK"), now));
        Assert.Equal(("KD9DD", "Dec 9"), SendPage.ReceivedLabel(new GalleryEntry("b.png", new DateTime(2026, 12, 9, 20, 25, 0), Callsign: "KD9DD"), now));
        Assert.Equal(("No callsign", "Nov 30"), SendPage.ReceivedLabel(new GalleryEntry("c.png", new DateTime(2026, 11, 30, 23, 59, 0)), now));
        Assert.Equal(5, SendPage.ReceivedChoices);
    }

    [Fact]
    public void An_older_picture_picked_from_a_folder_keeps_what_the_Gallery_knows_or_what_its_name_says()
    {
        string folder = Path.Combine(Path.GetTempPath(), "rfpix-older-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string noted = Path.Combine(folder, "2026-12-01 1900 N9UE pic.png"), bare = Path.Combine(folder, "2026-11-20 0730 W9BED tower.jpg");
            File.WriteAllBytes(noted, new byte[] { 1 });
            File.WriteAllBytes(bare, new byte[] { 2 });
            GalleryIndex.Add(folder, new GalleryEntry(Path.GetFileName(noted), new DateTime(2026, 12, 1, 19, 0, 0), "pic.png", "N9UE", "Analog SSTV  ·  Martin 1"));

            var a = SendPage.OlderEntry(noted);
            Assert.Equal("N9UE", a.Callsign);
            Assert.Equal("Analog SSTV  ·  Martin 1", a.Settings);
            Assert.Equal(Path.GetFullPath(noted), Path.GetFullPath(a.FullPath));

            var b = SendPage.OlderEntry(bare);   // no Gallery note: from its name
            Assert.Equal("W9BED", b.Callsign);
            Assert.Equal(new DateTime(2026, 11, 20, 7, 30, 0), b.When);
            Assert.Equal(Path.GetFullPath(bare), Path.GetFullPath(b.FullPath));
        }
        finally { Directory.Delete(folder, true); }
    }
}
