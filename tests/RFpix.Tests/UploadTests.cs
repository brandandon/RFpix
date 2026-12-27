// UploadTests.cs - checks the website upload (with a pretend server) and the time stamp.

using RFpix.Gallery;
using RFpix.Imaging;
using RFpix.Upload;
using Xunit;

namespace RFpix.Tests;

public class UploadTests
{
    /// <summary>A server folder in memory.</summary>
    private sealed class FakeServer : IRemoteFolder
    {
        public readonly Dictionary<string, byte[]> Files = new();
        public bool Fail, ShortUpload;
        public int Connections;
        public int RenamesBeforeDrop = int.MaxValue;   // the connection drops after this many renames
        public string WorkingFolder() => "/";
        public IReadOnlyList<string> List() => Files.Keys.ToList();
        public void Put(string localPath, string remoteName)
        {
            if (Fail) throw new IOException("Connection refused.");
            var data = File.ReadAllBytes(localPath);
            Files[remoteName] = ShortUpload ? data[..(data.Length / 2)] : data;
        }
        public long? Size(string remoteName) => Files.TryGetValue(remoteName, out var d) ? d.Length : null;
        public void Delete(string remoteName) => Files.Remove(remoteName);
        public void Rename(string from, string to)
        {
            if (RenamesBeforeDrop-- <= 0) throw new IOException("Connection lost.");
            Files[to] = Files[from];
            Files.Remove(from);
        }
        public void Dispose() { }
    }

    private static string NewFolder()
    {
        string folder = Path.Combine(Path.GetTempPath(), "rfpix-upload-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static (FolderUploader, FakeServer, UploadSettings) Make(string folder, int count = 3)
    {
        var server = new FakeServer();
        var settings = new UploadSettings { Folder = folder, Host = "example.com", Username = "u", ImageCount = count, StableSeconds = 3 };
        return (new FolderUploader(settings, _ => { server.Connections++; return server; }), server, settings);
    }

    [Fact]
    public void The_newest_picture_is_image1_and_the_others_move_up()
    {
        string folder = NewFolder();
        try
        {
            var (uploader, server, _) = Make(folder, count: 3);
            for (byte n = 1; n <= 4; n++)
            {
                string path = Path.Combine(folder, $"pic{n}.jpg");
                File.WriteAllBytes(path, new[] { n, n, n });
                uploader.UploadOne(path);
            }
            Assert.Equal(new byte[] { 4, 4, 4 }, server.Files["image1.jpg"]);
            Assert.Equal(new byte[] { 3, 3, 3 }, server.Files["image2.jpg"]);
            Assert.Equal(new byte[] { 2, 2, 2 }, server.Files["image3.jpg"]);
            Assert.Equal(3, server.Files.Count);   // the oldest is gone, and no temporary file is left
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void A_connection_lost_while_moving_the_pictures_up_leaves_no_gap_after_the_next_upload()
    {
        // RF-011: the pictures are moved up from the oldest; a drop partway leaves a gap until the next upload.
        string folder = NewFolder();
        try
        {
            var (uploader, server, _) = Make(folder, count: 5);
            for (byte n = 1; n <= 5; n++) server.Files[$"image{6 - n}.jpg"] = new[] { n };   // image1 the newest (5)
            string Upload(byte n)
            {
                string path = Path.Combine(folder, $"pic{n}.jpg");
                File.WriteAllBytes(path, new[] { n });
                uploader.UploadOne(path);
                return path;
            }
            server.RenamesBeforeDrop = 2;   // image4 -> image5 and image3 -> image4 done, then the connection drops
            Assert.Throws<IOException>(() => Upload(6));
            Assert.False(server.Files.ContainsKey("image3.jpg"));   // the gap
            server.RenamesBeforeDrop = int.MaxValue;
            Upload(7);
            // Newest first, with no gap: 7, then the pictures as they were (5, 4, 3, 2); 6 never made it on.
            Assert.Equal(new byte[] { 7, 5, 4, 3, 2 }, Enumerable.Range(1, 5).Select(i => server.Files[$"image{i}.jpg"][0]));
            Assert.Equal(5, server.Files.Count);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void Fewer_pictures_than_places_with_a_gap_are_closed_up_too()
    {
        string folder = NewFolder();
        try
        {
            var (uploader, server, _) = Make(folder, count: 5);
            server.Files["image1.jpg"] = new byte[] { 1 };
            server.Files["image3.jpg"] = new byte[] { 3 };
            string path = Path.Combine(folder, "new.jpg");
            File.WriteAllBytes(path, new byte[] { 9 });
            uploader.UploadOne(path);
            Assert.Equal(new byte[] { 9, 1, 3 }, Enumerable.Range(1, 3).Select(i => server.Files[$"image{i}.jpg"][0]));
            Assert.Equal(3, server.Files.Count);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void A_short_upload_leaves_the_website_as_it_was()
    {
        string folder = NewFolder();
        try
        {
            var (uploader, server, _) = Make(folder);
            server.Files["image1.jpg"] = new byte[] { 9 };
            string path = Path.Combine(folder, "new.jpg");
            File.WriteAllBytes(path, new byte[100]);
            server.ShortUpload = true;
            Assert.Throws<IOException>(() => uploader.UploadOne(path));
            Assert.Equal(new byte[] { 9 }, server.Files["image1.jpg"]);
            Assert.False(server.Files.ContainsKey(FolderUploader.TempRemoteName));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void A_picture_is_uploaded_once_it_stops_changing_then_archived()
    {
        string folder = NewFolder();
        try
        {
            var (uploader, server, _) = Make(folder);
            string path = Path.Combine(folder, "20261020_194212.jpg");
            File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
            File.WriteAllText(Path.Combine(folder, "notes.txt"), "not a picture");
            var t = DateTime.UtcNow;
            uploader.Look(t);                      // first seen
            uploader.Look(t.AddSeconds(1));        // not settled for 3 seconds yet
            Assert.Empty(server.Files);
            uploader.Look(t.AddSeconds(4));
            Assert.Equal(new byte[] { 1, 2, 3 }, server.Files["image1.jpg"]);
            Assert.False(File.Exists(path));
            var archived = Directory.GetFiles(Path.Combine(folder, "Archives"));
            Assert.Single(archived);
            Assert.Matches(@"\d{4}-\d{2}-\d{2}_\d{6}\.jpg$", archived[0]);
            Assert.True(File.Exists(Path.Combine(folder, "notes.txt")));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void When_the_server_cant_be_reached_it_tries_again_30_seconds_later()
    {
        string folder = NewFolder();
        try
        {
            var (uploader, server, _) = Make(folder);
            string path = Path.Combine(folder, "a.jpg");
            File.WriteAllBytes(path, new byte[] { 5 });
            server.Fail = true;
            var t = DateTime.UtcNow;
            uploader.Look(t);
            uploader.Look(t.AddSeconds(4));                 // fails
            Assert.True(File.Exists(path));
            server.Fail = false;
            uploader.Look(t.AddSeconds(10));                // too soon to try again
            Assert.Empty(server.Files);
            uploader.Look(t.AddSeconds(40));
            Assert.Single(server.Files);
            Assert.False(File.Exists(path));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void Pictures_found_without_their_VIS_upload_only_when_enough_arrived()
    {
        var s = new UploadSettings { Upload = true };   // ticked at 50% to start with
        Assert.True(s.UploadNoVis);
        Assert.Equal(50, s.NoVisMinPercent);
        Assert.True(s.ShouldCopyAnalog(foundWithoutVis: false, lines: 10, height: 256));   // with a VIS: always
        Assert.True(s.ShouldCopyAnalog(true, 128, 256));    // exactly half
        Assert.False(s.ShouldCopyAnalog(true, 127, 256));   // not quite
        s.NoVisMinPercent = 100;
        Assert.False(s.ShouldCopyAnalog(true, 255, 256));
        Assert.True(s.ShouldCopyAnalog(true, 256, 256));
        s.NoVisMinPercent = 25;
        Assert.True(s.ShouldCopyAnalog(true, 64, 256));
        s.UploadNoVis = false;
        Assert.False(s.ShouldCopyAnalog(true, 256, 256));   // never, however much arrived
        Assert.True(s.ShouldCopyAnalog(false, 256, 256));
        s.Upload = false;
        Assert.True(s.ShouldCopyAnalog(true, 10, 256));     // not uploading: copies are made as before
        Assert.Equal(new[] { 25, 50, 75, 100 }, UploadSettings.NoVisPercents);
    }

    [Fact]
    public void Pictures_found_without_their_VIS_are_kept_in_the_Gallery_only_when_enough_arrived()
    {
        var s = new RFpix.Settings.AppSettings();   // ticked at 50% to start with
        Assert.True(s.KeepNoVis);
        Assert.Equal(50, s.KeepNoVisMinPercent);
        Assert.True(s.ShouldKeepAnalog(foundWithoutVis: false, lines: 10, height: 256));   // with a VIS: always, even cut short
        Assert.True(s.ShouldKeepAnalog(true, 128, 256));    // exactly half
        Assert.False(s.ShouldKeepAnalog(true, 127, 256));   // not quite
        s.KeepNoVisMinPercent = 100;
        Assert.False(s.ShouldKeepAnalog(true, 255, 256));
        Assert.True(s.ShouldKeepAnalog(true, 256, 256));
        s.KeepNoVisMinPercent = 25;
        Assert.True(s.ShouldKeepAnalog(true, 64, 256));
        Assert.False(s.ShouldKeepAnalog(true, 63, 256));
        Assert.False(s.ShouldKeepAnalog(true, 0, 0));       // nothing to measure: not kept
        s.KeepNoVis = false;
        Assert.False(s.ShouldKeepAnalog(true, 256, 256));   // never, however much arrived
        Assert.True(s.ShouldKeepAnalog(false, 3, 256));

        // Separate from the website rule: uploading off doesn't change it, and it doesn't change uploading.
        s.KeepNoVis = true;
        s.KeepNoVisMinPercent = 75;
        s.Upload = new UploadSettings { Upload = false };
        Assert.False(s.ShouldKeepAnalog(true, 100, 256));
        s.Upload.Upload = true;
        Assert.True(s.Upload.ShouldCopyAnalog(true, 128, 256));   // the website still takes it at 50%
        Assert.False(s.ShouldKeepAnalog(true, 128, 256));
    }

    [Fact]
    public void A_picture_not_kept_says_why_under_it()
    {
        Assert.Equal("Not saved to the Gallery: only 30% received", RFpix.Views.ReceivePage.NotKeptNote(true, 77, 256));
        Assert.Equal("Not saved to the Gallery: only 0% received", RFpix.Views.ReceivePage.NotKeptNote(true, 5, 0));
        Assert.Contains("aren't kept (Settings > Misc)", RFpix.Views.ReceivePage.NotKeptNote(false, 200, 256));
    }

    [Fact]
    public void Settings_problems_are_explained()
    {
        Assert.NotNull(new UploadSettings().Problem());   // no server yet
        Assert.Null(new UploadSettings { Host = "ftp.example.com", Username = "n0call" }.Problem());
        Assert.Equal("image12.jpg", new UploadSettings().RemoteName(12));
        if (OperatingSystem.IsWindows()) Assert.Equal(@"C:\FTPIMAGE", new UploadSettings().Folder);
        else Assert.EndsWith(Path.Combine("RFpix", "Website copies"), new UploadSettings().Folder);
    }

    [Fact]
    public void The_stamp_takes_the_ticked_parts_and_leaves_off_what_it_doesnt_know()
    {
        var when = new DateTime(2026, 12, 26, 22, 4, 0);
        var known = new StampFacts(when, 14_230_000, "Scottie 1", "n0call");
        string[] Text(UploadSettings s, StampFacts facts) => TimeStamp.Parts(s, facts).Select(p => p.Text).ToArray();

        Assert.Equal(new[] { "DEC-26-2026 2204" }, Text(new UploadSettings(), known));   // date and time only, to start with
        var all = new UploadSettings { StampBand = true, StampFrequency = true, StampMode = true, StampCallsign = true, StampText = " EM49  net " };
        Assert.Equal(new[] { "DEC-26-2026 2204", "20m", "14.230 MHz", "Scottie 1", "N0CALL", "EM49", "net" }, Text(all, known));
        Assert.Equal(new[] { "DEC-26-2026 2204", "EM49", "net" }, Text(all, new StampFacts(when)));
        Assert.Empty(TimeStamp.Parts(new UploadSettings { StampCopies = false }, known));
    }

    [Fact]
    public void A_stamp_too_long_for_the_picture_goes_on_a_second_line()
    {
        var bgra = new byte[4 * 320 * 256];
        Array.Fill(bgra, (byte)128);
        var picture = new DecodedPicture(320, 256, bgra);
        var facts = new StampFacts(new DateTime(2026, 12, 26, 22, 4, 0), 14_230_000, "Scottie 1", "N0CALL");
        int StripTop(UploadSettings s)   // the first row, from the top, that the black strip changed
        {
            var stamped = TimeStamp.Stamp(picture, s, facts);
            for (int y = 0; y < 256; y++) if (stamped.Bgra[4 * (y * 320 + 1)] != 128) return y;
            return 256;
        }
        int one = StripTop(new UploadSettings());
        int two = StripTop(new UploadSettings { StampBand = true, StampFrequency = true, StampMode = true, StampCallsign = true });
        Assert.InRange(one, 200, 255);
        Assert.True(two < one, $"one line starts at row {one}, the long stamp at row {two}");
        Assert.Equal(256, StripTop(new UploadSettings { StampCopies = false }));   // nothing ticked: the picture as it was
    }

    [Fact]
    public void The_time_stamp_is_written_in_the_lower_left_corner_as_MMSSTV_does()
    {
        Assert.Equal("OCT-19-2026 2141", TimeStamp.Text(new DateTime(2026, 10, 19, 21, 41, 5)));
        var bgra = new byte[4 * 320 * 256];
        Array.Fill(bgra, (byte)128);
        var stamped = TimeStamp.Stamp(new DecodedPicture(320, 256, bgra), "OCT-19-2026 2141");
        byte At(int x, int y) => stamped.Bgra[4 * (y * 320 + x)];
        Assert.Equal(0, At(1, 255));                       // the black strip at the bottom left
        Assert.Equal(128, At(300, 255));                   // the right of the bottom row untouched
        Assert.Equal(128, At(1, 200));                     // and above the strip
        int white = 0;
        for (int y = 240; y < 256; y++) for (int x = 0; x < 120; x++) if (At(x, y) == 255) white++;
        Assert.True(white > 100, $"{white} white pixels");  // the letters
        Assert.Equal(128, bgra[0]);                        // the original is unchanged
    }

    [Fact]
    public void Each_kind_of_copy_goes_to_its_own_folder_here_and_on_the_server()
    {
        var s = new UploadSettings
        {
            Folder = @"D:\Copies", RemoteFolder = "/sstv/digital", RemoteFolderAnalog = "/sstv/analog", RemoteFolderHybrid = "/sstv/hybrid",
            ImageCount = 3, ImageCountAnalog = 12, ImageCountHybrid = 6,
        };
        Assert.Equal(Path.Combine(@"D:\Copies", "Digital"), s.CopyFolder(PictureKind.Digital));
        Assert.Equal(Path.Combine(@"D:\Copies", "Analog"), s.For(PictureKind.Analog).Folder);
        Assert.Equal(Path.Combine(@"D:\Copies", "RF-Hybrid"), s.For(PictureKind.Hybrid).Folder);
        Assert.Equal(3, s.For(PictureKind.Digital).ImageCount);
        Assert.Equal(12, s.For(PictureKind.Analog).ImageCount);
        Assert.Equal(6, s.For(PictureKind.Hybrid).ImageCount);
        Assert.Equal("/sstv/digital", s.For(PictureKind.Digital).RemoteFolder);
        Assert.Equal("/sstv/analog", s.For(PictureKind.Analog).RemoteFolder);
        Assert.Equal("/sstv/hybrid", s.For(PictureKind.Hybrid).RemoteFolder);
        Assert.Equal(@"D:\Copies", s.Folder);   // the settings themselves are unchanged
    }

    [Fact]
    public void Settings_from_before_RF_Hybrid_had_its_own_folder_send_it_where_analog_goes()
    {
        // Dan, Dec 16, 2026: updating changes nothing on the website until the RF-Hybrid boxes are changed.
        string old = """{ "Upload": true, "Host": "example.com", "Username": "u", "RemoteFolder": "/d", "RemoteFolderAnalog": "/a", "ImageCount": 3, "ImageCountAnalog": 12 }""";
        var s = System.Text.Json.JsonSerializer.Deserialize<UploadSettings>(old)!;
        Assert.False(s.AllInOne);
        Assert.Null(s.RemoteFolderHybrid);
        Assert.Equal("/a", s.For(PictureKind.Hybrid).RemoteFolder);
        Assert.Equal(12, s.For(PictureKind.Hybrid).ImageCount);
        Assert.Equal(new[] { PictureKind.Analog, PictureKind.Hybrid }, s.SharingWith(PictureKind.Hybrid));
        Assert.Equal("/d", s.For(PictureKind.Digital).RemoteFolder);
        Assert.Equal(3, s.For(PictureKind.Digital).ImageCount);
        Assert.Null(s.Problem());
    }

    [Fact]
    public void All_to_one_folder_sends_every_kind_there_with_one_count()
    {
        var s = new UploadSettings
        {
            AllInOne = true, RemoteFolder = "/sstv", RemoteFolderAnalog = "/a", RemoteFolderHybrid = "/h",
            ImageCount = 9, ImageCountAnalog = 12, ImageCountHybrid = 6,
        };
        foreach (var kind in PictureKinds.All)
        {
            Assert.Equal("/sstv", s.For(kind).RemoteFolder);
            Assert.Equal(9, s.For(kind).ImageCount);
            Assert.Equal(Path.Combine(s.Folder, kind.Name()), s.For(kind).Folder);   // each kind's copies still apart here
        }
        Assert.Equal(PictureKinds.All, s.SharingWith(PictureKind.Digital));
    }

    [Fact]
    public void Kinds_sent_to_the_same_server_folder_keep_the_largest_count_and_share_one_numbering()
    {
        // Analog and RF-Hybrid to the same folder (with or without slashes), 12 and 6: both keep 12, so one never deletes
        // the other's pictures. Digital, elsewhere, keeps its own 3.
        var s = new UploadSettings { RemoteFolder = "/d", RemoteFolderAnalog = "/sstv/", RemoteFolderHybrid = "sstv", ImageCount = 3, ImageCountAnalog = 12, ImageCountHybrid = 6 };
        Assert.Equal(12, s.For(PictureKind.Hybrid).ImageCount);
        Assert.Equal(12, s.For(PictureKind.Analog).ImageCount);
        Assert.Equal(3, s.For(PictureKind.Digital).ImageCount);

        string analog = NewFolder(), hybrid = NewFolder();
        try
        {
            var server = new FakeServer();
            // Each kind's uploader, as UploadService makes them: the same server folder, written two ways.
            var a = new FolderUploader(new UploadSettings { Folder = analog, Host = "example.com", Username = "u", RemoteFolder = "/sstv", ImageCount = 3 }, _ => server);
            var h = new FolderUploader(new UploadSettings { Folder = hybrid, Host = "example.com", Username = "u", RemoteFolder = "sstv", ImageCount = 3 }, _ => server);
            void Up(FolderUploader u, string folder, byte n)
            {
                string path = Path.Combine(folder, $"p{n}.jpg");
                File.WriteAllBytes(path, new[] { n });
                u.UploadOne(path);
            }
            Up(a, analog, 1);
            Up(h, hybrid, 2);
            Up(a, analog, 3);
            Up(h, hybrid, 4);
            // One numbering: the newest of either is image1.
            Assert.Equal(new byte[] { 4 }, server.Files["image1.jpg"]);
            Assert.Equal(new byte[] { 3 }, server.Files["image2.jpg"]);
            Assert.Equal(new byte[] { 2 }, server.Files["image3.jpg"]);
            Assert.Equal(3, server.Files.Count);
        }
        finally { Directory.Delete(analog, true); Directory.Delete(hybrid, true); }
    }

    // Code review, Oct 2026: two copies saved in the same second could pick the same name; one
    // failed and left a ".part" file behind.
    [Fact]
    public async Task Copies_saved_at_the_same_moment_each_get_a_name_and_leave_nothing_behind()
    {
        string folder = Path.Combine(Path.GetTempPath(), "rfpix-copies-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var saved = await Task.WhenAll(Enumerable.Range(0, 20).Select(i =>
                Task.Run(() => UploadService.SaveAs(folder, "20261030_210000", new byte[] { (byte)i }))));

            Assert.Equal(20, saved.Distinct().Count());
            Assert.Contains(Path.Combine(folder, "20261030_210000.jpg"), saved);
            Assert.Equal(20, Directory.GetFiles(folder, "*.jpg").Length);
            Assert.Empty(Directory.GetFiles(folder, "*.part"));
            // Each holds its own picture.
            Assert.Equal(20, saved.Select(p => File.ReadAllBytes(p)[0]).Distinct().Count());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
