// UploadService.cs - runs the folder uploader for the whole of RFpix (started when RFpix
// opens, and again whenever the FTP server settings change), saves the JPEG copies it
// uploads, and keeps the last lines of its log for the FTP server tab.

using RFpix.Gallery;
using RFpix.Imaging;
using RFpix.Settings;

namespace RFpix.Upload;

public static class UploadService
{
    private static readonly object Lock = new();
    private static readonly List<FolderUploader> _uploaders = new();   // digital, analog and RF-Hybrid
    private static readonly List<string> _log = new();

    /// <summary>A line was added to the log (raised on the uploader's thread).</summary>
    public static event Action<string>? Logged;

    /// <summary>The latest lines, oldest first.</summary>
    public static IReadOnlyList<string> RecentLog { get { lock (Lock) return _log.ToList(); } }

    public static bool Running { get { lock (Lock) return _uploaders.Count > 0; } }

    public static void Add(string message)
    {
        // Into RFpix's log too; the lines saying something went wrong as errors.
        if (message.Contains("Couldn't", StringComparison.Ordinal) || message.Contains("Problem", StringComparison.Ordinal) ||
            message.StartsWith("Not uploading", StringComparison.Ordinal))
            RFpix.Diagnostics.AppLog.Error("Upload", message);
        else RFpix.Diagnostics.AppLog.Info("Upload", message);
        string line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        lock (Lock)
        {
            _log.Add(line);
            if (_log.Count > 200) _log.RemoveAt(0);
        }
        Logged?.Invoke(line);
    }

    /// <summary>Starts (or restarts, or stops) uploading, as the settings say: one uploader each for the
    /// Digital, Analog and RF-Hybrid copies. Restart and Stop are called on the screen's thread
    /// only (RFpix starting and closing, and the FTP server tab's Save), so they never overlap: keep
    /// it that way, or two could start uploaders for the same folders.</summary>
    public static void Restart()
    {
        Stop();
        var s = AppSettings.Current.Upload;
        if (!s.Upload) return;
        if (s.Problem() is { } problem) { Add($"Not uploading: {problem}"); return; }
        var started = new List<FolderUploader>();
        foreach (var kind in PictureKinds.All)
        {
            var settings = Copy(s).For(kind);
            string what = kind.Name();
            try { Directory.CreateDirectory(settings.Folder); }
            catch (Exception ex) { Add($"Not uploading {what} pictures: couldn't use the folder {settings.Folder} ({ex.Message})."); continue; }
            var uploader = new FolderUploader(settings, RemoteFolders.Connect);
            uploader.Log += m => Add($"{what}: {m}");
            started.Add(uploader);
        }
        lock (Lock) _uploaders.AddRange(started);
        foreach (var u in started) u.Start();
    }

    public static void Stop()
    {
        List<FolderUploader> old;
        lock (Lock) { old = _uploaders.ToList(); _uploaders.Clear(); }
        foreach (var u in old) u.Dispose();
    }

    // The uploaders work from their own copy, so settings being typed don't change under them.
    private static UploadSettings Copy(UploadSettings s) =>
        System.Text.Json.JsonSerializer.Deserialize<UploadSettings>(System.Text.Json.JsonSerializer.Serialize(s))!;

    /// <summary>Saves a JPEG copy of a picture in the upload folder (its Digital, Analog or RF-Hybrid
    /// subfolder), stamped with the time (if that's set), for the website. Returns the path, or
    /// null if copies are off.</summary>
    /// <param name="sent">True for a picture you sent (copied only if that's ticked).</param>
    public static string? SaveCopy(DecodedPicture picture, DateTime when, PictureKind kind, bool sent = false)
    {
        var s = AppSettings.Current.Upload;
        if (!s.SaveCopies || (sent && !s.CopySent)) return null;
        string folder = s.CopyFolder(kind);
        try
        {
            Directory.CreateDirectory(folder);
            var stamped = s.StampCopies ? TimeStamp.Stamp(picture, TimeStamp.Text(when)) : picture;
            var jpeg = Pictures.EncodeJpeg(stamped, 90);
            return SaveAs(folder, $"{when:yyyyMMdd_HHmmss}", jpeg);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PictureException)
        {
            Add($"Couldn't save a copy in {folder}: {ex.Message}");
            return null;
        }
    }

    /// <summary>Saves a copy as "<paramref name="name"/>.jpg" (or name_2.jpg, name_3.jpg... if that's
    /// taken). It's written under a name of its own first (the uploader only takes .jpg files, so it never
    /// sees half a file), then given its real name. Two copies made in the same second (a picture received
    /// as one is sent, say) each get their own: before, both could pick the same name, and one failed,
    /// leaving its ".part" file behind.
    /// The name is claimed by making an empty file that must be new (the system does that in one step,
    /// so two copies can't both have it), and the picture then takes its place. (Moving straight to the
    /// name isn't enough: on Linux, "move unless it's there" can check, then move, with a gap between.)
    /// The uploader passes over an empty file, so it never sees the placeholder either.</summary>
    internal static string SaveAs(string folder, string name, byte[] jpeg)
    {
        string part = Path.Combine(folder, $"{name}.{Guid.NewGuid():N}.part");
        try
        {
            File.WriteAllBytes(part, jpeg);   // inside the try: a half-written .part is removed too
            for (int n = 1; n <= 1000; n++)
            {
                string path = Path.Combine(folder, n == 1 ? name + ".jpg" : $"{name}_{n}.jpg");
                try { using (new FileStream(path, FileMode.CreateNew, FileAccess.Write)) { } }
                catch (IOException) when (File.Exists(path)) { continue; }   // taken: the next number
                // Windows can also say "access denied" for a name another copy is just then moving into.
                catch (UnauthorizedAccessException) when (File.Exists(path)) { continue; }
                try
                {
                    MoveOver(part, path);   // the picture replaces our own placeholder
                }
                catch
                {
                    try { File.Delete(path); } catch (IOException) { }   // no empty placeholder left behind
                    throw;
                }
                return path;
            }
            throw new IOException($"Too many copies named {name} in {folder}.");
        }
        finally
        {
            // Nothing left behind if it couldn't be saved (and a failure here mustn't hide the first one).
            try { if (File.Exists(part)) File.Delete(part); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>Moves a file onto a name, replacing what's there. Tried a few times over a quarter of a
    /// second: on Windows, a virus checker (or the uploader) can look at a new file for a moment, and
    /// replacing it then fails with "access denied" or "in use".</summary>
    private static void MoveOver(string from, string to)
    {
        for (int attempt = 1; ; attempt++)
        {
            try { File.Move(from, to, overwrite: true); return; }
            catch (Exception ex) when (attempt < 6 && ex is (IOException or UnauthorizedAccessException)
                                                     and not (FileNotFoundException or DirectoryNotFoundException))
            {
                Thread.Sleep(50);
            }
        }
    }

    /// <summary>A picture drawn again (Receive tab, "Weak signals"): its website copy at <paramref name="path"/> is
    /// replaced, if it's still waiting there to be uploaded. Once uploaded it has been moved to Archives, and the
    /// website keeps it as it was: true if replaced.</summary>
    public static bool ReplaceCopy(string path, DecodedPicture picture, DateTime when)
    {
        if (!File.Exists(path)) return false;
        var s = AppSettings.Current.Upload;
        string part = path + $".{Guid.NewGuid():N}.part";
        try
        {
            var stamped = s.StampCopies ? TimeStamp.Stamp(picture, TimeStamp.Text(when)) : picture;
            File.WriteAllBytes(part, Pictures.EncodeJpeg(stamped, 90));
            if (!File.Exists(path)) return false;   // uploaded meanwhile
            MoveOver(part, path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PictureException)
        {
            Add($"Couldn't replace the copy {Path.GetFileName(path)}: {ex.Message}");
            return false;
        }
        finally
        {
            try { if (File.Exists(part)) File.Delete(part); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>The same for a picture's file (decoded first).</summary>
    public static string? SaveCopy(byte[] pictureFile, DateTime when, PictureKind kind, bool sent = false)
    {
        var s = AppSettings.Current.Upload;
        if (!s.SaveCopies || (sent && !s.CopySent)) return null;
        try { return SaveCopy(Pictures.Decode(pictureFile), when, kind, sent); }
        catch (PictureException ex) { Add($"Couldn't make a copy for the website: {ex.Message}"); return null; }
    }
}
