// GalleryTests.cs - checks the Gallery's list of pictures and what it knows about each.

using RFpix.Gallery;
using Xunit;

namespace RFpix.Tests;

public class GalleryTests
{
    private static string NewFolder()
    {
        string folder = Path.Combine(Path.GetTempPath(), "rfpix-gallery-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    [Fact]
    public void RFpix_names_tell_the_date_time_and_callsign()
    {
        var e = GalleryIndex.FromName("2026-10-20 1942 W9ABC tower.jp2", DateTime.MinValue);
        Assert.Equal(new DateTime(2026, 10, 20, 19, 42, 0), e.When);
        Assert.Equal("W9ABC", e.Callsign);
        Assert.Equal("tower.jp2", e.Name);

        var numbered = GalleryIndex.FromName("2026-10-20 1942 KD9DD img04 (2).jpg", DateTime.MinValue);
        Assert.Equal("KD9DD", numbered.Callsign);
        Assert.Equal("img04.jpg", numbered.Name);

        var sent = GalleryIndex.FromName("2026-10-20 1942 IMG 0001.jpg", DateTime.MinValue);   // no callsign
        Assert.Null(sent.Callsign);
        Assert.Equal("IMG 0001.jpg", sent.Name);

        var other = GalleryIndex.FromName("holiday.png", new DateTime(2026, 1, 2));
        Assert.Equal(new DateTime(2026, 1, 2), other.When);
        Assert.Equal("holiday.png", other.Name);
    }

    [Fact]
    public void Pictures_are_listed_newest_first_with_their_details()
    {
        string folder = NewFolder();
        try
        {
            File.WriteAllBytes(Path.Combine(folder, "2026-10-19 2000 KD9DD old.jp2"), new byte[] { 1 });
            File.WriteAllBytes(Path.Combine(folder, "2026-10-20 1942 W9ABC tower.jp2"), new byte[] { 2 });
            File.WriteAllText(Path.Combine(folder, "notes.txt"), "not a picture");
            GalleryIndex.Add(folder, new GalleryEntry("2026-10-20 1942 W9ABC tower.jp2", new DateTime(2026, 10, 20, 19, 42, 5),
                "tower.jp2", "W9ABC", "Mode B", 0, 17.2, CompletedByBsr: true));

            var list = GalleryIndex.List(folder);
            Assert.Equal(2, list.Count);
            Assert.Equal("tower.jp2", list[0].Name);
            Assert.Equal(17.2, list[0].QualityDb);
            Assert.True(list[0].CompletedByBsr);
            Assert.Equal("old.jp2", list[1].Name);   // no entry: read from its name

            // Deleted outside RFpix: gone from the list, and from the index when it's next written.
            File.Delete(Path.Combine(folder, "2026-10-20 1942 W9ABC tower.jp2"));
            Assert.Single(GalleryIndex.List(folder));
            GalleryIndex.Remove(folder, "nothing");
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void The_gallery_file_is_hidden_and_an_older_visible_one_is_taken_over()
    {
        string folder = NewFolder();
        try
        {
            const string picture = "2026-10-20 1942 W9ABC tower.jp2";
            File.WriteAllBytes(Path.Combine(folder, picture), new byte[] { 2 });
            // Written by an older RFpix, under the visible name.
            File.WriteAllText(Path.Combine(folder, GalleryIndex.OldIndexFileName),
                """[ { "File": "2026-10-20 1942 W9ABC tower.jp2", "When": "2026-10-20T19:42:05", "Name": "tower.jp2", "Callsign": "W9ABC", "QualityDb": 17.2 } ]""");

            Assert.Equal(17.2, Assert.Single(GalleryIndex.List(folder)).QualityDb);   // its details kept
            string hidden = Path.Combine(folder, GalleryIndex.IndexFileName);
            Assert.True(File.Exists(hidden));
            Assert.False(File.Exists(Path.Combine(folder, GalleryIndex.OldIndexFileName)));
            Assert.StartsWith(".", GalleryIndex.IndexFileName);   // hidden on the Mac and Linux
            if (OperatingSystem.IsWindows()) Assert.True(File.GetAttributes(hidden).HasFlag(FileAttributes.Hidden));

            // Writing it again and again works, hidden as it is.
            GalleryIndex.Add(folder, new GalleryEntry(picture, new DateTime(2026, 10, 20, 19, 42, 5), "tower.jp2", "W9ABC", QualityDb: 18));
            GalleryIndex.Add(folder, new GalleryEntry(picture, new DateTime(2026, 10, 20, 19, 42, 5), "tower.jp2", "W9ABC", QualityDb: 19));
            Assert.Equal(19, Assert.Single(GalleryIndex.List(folder)).QualityDb);
            if (OperatingSystem.IsWindows()) Assert.True(File.GetAttributes(hidden).HasFlag(FileAttributes.Hidden));
            Assert.False(File.Exists(hidden + ".new"));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void A_damaged_index_still_lists_the_pictures()
    {
        string folder = NewFolder();
        try
        {
            File.WriteAllBytes(Path.Combine(folder, "2026-10-20 1942 W9ABC tower.jp2"), new byte[] { 2 });
            File.WriteAllText(Path.Combine(folder, GalleryIndex.IndexFileName), "{ not json");
            Assert.Equal("W9ABC", Assert.Single(GalleryIndex.List(folder)).Callsign);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void Sent_pictures_are_saved_with_the_date_and_time_and_never_overwritten()
    {
        string folder = NewFolder();
        try
        {
            var when = new DateTime(2026, 10, 20, 19, 42, 0);
            string a = GalleryIndex.SaveSent(folder, "tower.jp2", new byte[] { 1 }, when);
            string b = GalleryIndex.SaveSent(folder, "tower.jp2", new byte[] { 2 }, when);
            Assert.Equal("2026-10-20 1942 tower.jp2", Path.GetFileName(a));
            Assert.Equal("2026-10-20 1942 tower (2).jp2", Path.GetFileName(b));
            Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(a));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void Pictures_from_several_folders_are_listed_together_newest_first()
    {
        string folder = NewFolder();
        try
        {
            string digital = Path.Combine(folder, "Digital"), analog = Path.Combine(folder, "Analog");
            Directory.CreateDirectory(digital);
            Directory.CreateDirectory(analog);
            File.WriteAllBytes(Path.Combine(folder, "2026-10-19 2000 KD9DD old.jp2"), new byte[] { 1 });
            File.WriteAllBytes(Path.Combine(digital, "2026-10-21 0900 W9ABC new.jp2"), new byte[] { 2 });
            File.WriteAllBytes(Path.Combine(analog, "2026-10-20 1200 SSTV Martin 1.png"), new byte[] { 3 });
            var list = GalleryIndex.List(new[] { folder, digital, analog });
            Assert.Equal(new[] { "new.jp2", "SSTV Martin 1.png", "old.jp2" }, list.Select(e => e.Name));
            Assert.Equal(Path.Combine(analog, "2026-10-20 1200 SSTV Martin 1.png"), list[1].FullPath);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void Analog_and_digital_pictures_are_told_apart()
    {
        string root = Path.Combine("x", "Received");
        Assert.True(new GalleryEntry("a.png", DateTime.Now) { Folder = Path.Combine(root, "Analog") }.IsAnalog);
        Assert.False(new GalleryEntry("a.jpg", DateTime.Now) { Folder = Path.Combine(root, "Digital") }.IsAnalog);
        // From before they were kept apart: by what was noted, or by the name RFpix gives analog pictures.
        Assert.True(new GalleryEntry("b.png", DateTime.Now, "SSTV Martin 1.png", null, "Analog SSTV  ·  Martin 1") { Folder = root }.IsAnalog);
        Assert.False(new GalleryEntry("c.jp2", DateTime.Now, "tower.jp2", "N0ABC", "Mode B, 2.5 kHz") { Folder = root }.IsAnalog);
        Assert.True(GalleryIndex.FromName("2026-10-20 1942 SSTV Martin 1.png", DateTime.MinValue).IsAnalog);
        Assert.False(GalleryIndex.FromName("2026-10-20 1942 N0ABC tower.jp2", DateTime.MinValue).IsAnalog);
        // RF-Hybrid is its own kind (Dan, Dec 16, 2026), wherever it is (the Sent folder, or the Digital or Analog folder
        // before it's moved); RF-FM+ stays digital.
        var hybrid = new GalleryEntry("d.png", DateTime.Now, "RFPIX-TEST-18.png", "KD9DD", "RF-Hybrid  ·  DD20  ·  about P1");
        Assert.True(hybrid.IsHybrid);
        Assert.Equal(PictureKind.Hybrid, (hybrid with { Folder = Path.Combine(root, "Digital") }).Kind);
        Assert.Equal(PictureKind.Hybrid, (hybrid with { Folder = Path.Combine(root, "Analog") }).Kind);
        Assert.Equal(PictureKind.Hybrid, (hybrid with { Folder = Path.Combine("x", "Sent") }).Kind);
        Assert.False((hybrid with { Folder = Path.Combine(root, "Analog") }).IsAnalog);
        Assert.Equal(PictureKind.Hybrid, new GalleryEntry("f.png", DateTime.Now) { Folder = Path.Combine(root, "RF-Hybrid") }.Kind);
        Assert.Equal(PictureKind.Analog, new GalleryEntry("a.png", DateTime.Now) { Folder = Path.Combine(root, "Analog") }.Kind);
        Assert.Equal(PictureKind.Digital, new GalleryEntry("e.jpg", DateTime.Now, "e.jpg", null, "RF-FM+ speed 3, fountain 20%") { Folder = root }.Kind);
    }

    [Fact]
    public void RF_Hybrid_pictures_saved_with_the_digital_or_analog_ones_move_to_their_own_folder_with_their_details()
    {
        string received = NewFolder();
        string digital = Path.Combine(received, "Digital"), analog = Path.Combine(received, "Analog"), own = Path.Combine(received, "RF-Hybrid");
        try
        {
            Directory.CreateDirectory(digital);
            Directory.CreateDirectory(analog);
            Directory.CreateDirectory(own);
            var when = new DateTime(2026, 12, 9, 20, 25, 0);
            void Picture(string folder, string file, string settings, byte content)
            {
                File.WriteAllBytes(Path.Combine(folder, file), new[] { content });
                GalleryIndex.Add(folder, new GalleryEntry(file, when, file, "KD9DD", settings, null, 1));
            }
            Picture(digital, "2026-12-09 2025 KD9DD TEST-18.png", "RF-Hybrid  ·  DD20  ·  about P1", 1);
            Picture(digital, "2026-12-09 2026 KD9DD tower.jp2", "Mode B · 2.5 kHz", 2);                  // HamDRM: stays
            Picture(digital, "2026-12-09 2027 KD9DD fm.jpg", "RF-FM+ speed 3, fountain 20%", 3);         // RF-FM+: stays
            Picture(analog, "2026-12-09 2028 KD9DD same.png", "RF-Hybrid  ·  DD20W  ·  about P2", 4);   // saved by 0.9.1
            Picture(analog, "2026-12-09 2029 KD9DD martin.png", "Analog SSTV  ·  Martin 1", 5);         // analog: stays
            Picture(own, "2026-12-09 2028 KD9DD same.png", "RF-Hybrid  ·  DD60  ·  about P3", 6);       // the name's taken

            Assert.Equal(1, PictureFolders.MoveHybrid(digital, own));
            Assert.Equal(1, PictureFolders.MoveHybrid(analog, own));

            Assert.Equal(new[] { "2026-12-09 2026 KD9DD tower.jp2", "2026-12-09 2027 KD9DD fm.jpg" },
                         GalleryIndex.List(digital).Select(e => e.File).OrderBy(f => f).ToArray());
            Assert.Equal(new[] { "2026-12-09 2029 KD9DD martin.png" }, GalleryIndex.List(analog).Select(e => e.File).ToArray());
            var moved = GalleryIndex.List(own).ToDictionary(e => e.File);
            Assert.Equal(3, moved.Count);
            Assert.All(moved.Values, e => Assert.Equal(PictureKind.Hybrid, e.Kind));
            Assert.Equal("RF-Hybrid  ·  DD20  ·  about P1", moved["2026-12-09 2025 KD9DD TEST-18.png"].Settings);
            Assert.Equal(1.0, moved["2026-12-09 2025 KD9DD TEST-18.png"].QualityDb);
            Assert.Equal("RF-Hybrid  ·  DD20W  ·  about P2", moved["2026-12-09 2028 KD9DD same (2).png"].Settings);
            Assert.Equal(new byte[] { 4 }, File.ReadAllBytes(Path.Combine(own, "2026-12-09 2028 KD9DD same (2).png")));
            Assert.Equal("RF-Hybrid  ·  DD60  ·  about P3", moved["2026-12-09 2028 KD9DD same.png"].Settings);   // untouched
            Assert.DoesNotContain(GalleryIndex.Entries(digital), e => e.IsHybrid);
            Assert.DoesNotContain(GalleryIndex.Entries(analog), e => e.IsHybrid);

            Assert.Equal(0, PictureFolders.MoveHybrid(digital, own));                         // nothing left to do
            Assert.Equal(0, PictureFolders.MoveHybrid(analog, own));
            Assert.Equal(0, PictureFolders.MoveHybrid(Path.Combine(received, "none"), own)); // no such folder
        }
        finally { Directory.Delete(received, true); }
    }

    // Code review, Oct 2026: if another program (a virus scanner, a backup) had the Gallery's file
    // open at that moment, it was read as empty, and writing it back lost every other picture's details.
    private static (string Folder, string Index) FolderWithTwoPictures()
    {
        string folder = NewFolder();
        File.WriteAllBytes(Path.Combine(folder, "a.jpg"), new byte[] { 1 });
        File.WriteAllBytes(Path.Combine(folder, "b.jpg"), new byte[] { 2 });
        GalleryIndex.Add(folder, new GalleryEntry("a.jpg", new DateTime(2026, 10, 30, 19, 0, 0), "a.jpg", "N0AAA"));
        return (folder, Path.Combine(folder, GalleryIndex.IndexFileName));
    }

    [Fact]
    public void A_Gallery_file_open_for_a_moment_elsewhere_is_waited_for()
    {
        var (folder, index) = FolderWithTwoPictures();
        var held = new FileStream(index, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        // Let go after 150 ms, on a thread of its own (a busy test machine can start pooled work late).
        var letGo = new Thread(() => { Thread.Sleep(150); held.Dispose(); });
        letGo.Start();

        GalleryIndex.Add(folder, new GalleryEntry("b.jpg", new DateTime(2026, 10, 30, 19, 5, 0), "b.jpg", "N0BBB"));   // tries again
        letGo.Join();

        var entries = GalleryIndex.Entries(folder);
        Assert.Contains(entries, e => e.Callsign == "N0AAA");
        Assert.Contains(entries, e => e.Callsign == "N0BBB");
    }

    [Fact]
    public void A_Gallery_file_that_cant_be_read_is_not_written_over()
    {
        var (folder, index) = FolderWithTwoPictures();
        using (new FileStream(index, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            GalleryIndex.Add(folder, new GalleryEntry("b.jpg", new DateTime(2026, 10, 30, 19, 5, 0), "b.jpg", "N0BBB"));   // gives up

        var entries = GalleryIndex.Entries(folder);
        Assert.Contains(entries, e => e.Callsign == "N0AAA");   // the other picture's details are still there
    }

    [Fact]
    public void The_Gallery_file_doesnt_store_where_each_picture_is()
    {
        var (_, index) = FolderWithTwoPictures();
        string json = File.ReadAllText(index);
        Assert.Contains("N0AAA", json);
        Assert.DoesNotContain("FullPath", json);
    }
}
