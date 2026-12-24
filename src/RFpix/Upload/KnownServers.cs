// KnownServers.cs - remembering the website's server the first time (Code Review RF-005; decided by
// Dan, Dec 6, 2026). FTPS and SFTP are encrypted, but until 0.8.2 RFpix didn't check who it was
// talking to, so in theory something in the middle could pose as the server and collect the password.
//
// Now the first connection saves the server's identity: its certificate (FTPS) or host key (SFTP), as a
// SHA-256 fingerprint. Later connections must match it, or RFpix stops before sending the password
// (both checks happen before logging in). The way SSH programs work ("trust on first use"):
//  - SFTP: the host key must stay the same. Servers rarely change it.
//  - FTPS: a certificate the computer trusts, for the server's own name, is accepted even when it's new,
//    and remembered (hosts renew certificates every few months). Any other certificate (a host's own,
//    or one for another name: the reason RFpix didn't check before) must match the one remembered.
// Plain FTP has no identity to check (and no encryption).
//
// Kept in "known servers.json" beside settings.json, one line per server (protocol, host and port).
// If that file is there but can't be read (damaged, or held by another program), RFpix stops rather than take the
// server for a new one, which would accept a changed server and forget all the others (found in ChatGPT's review of
// Dec 23, 2026). Before then a damaged file counted as empty.
// Settings > FTP server's "Forget the remembered server" clears it, for a server that really changed (and sets a damaged file
// aside, to start afresh).

using System.Text.Json;

namespace RFpix.Upload;

/// <summary>What a server's identity was, against the one remembered.</summary>
public enum ServerCheck
{
    /// <summary>Never connected before: remembered now.</summary>
    First,
    /// <summary>The same as remembered.</summary>
    Same,
    /// <summary>New, but a certificate the computer trusts for that name (FTPS): remembered instead.</summary>
    Renewed,
    /// <summary>Different, and not vouched for: RFpix stops before sending the password.</summary>
    Changed,
    /// <summary>The file of remembered servers can't be read, so there's no telling: RFpix stops before sending the password.</summary>
    Unreadable,
}

/// <summary>The servers' identities RFpix has seen, kept in a small file.</summary>
public sealed class KnownServers
{
    /// <summary>The file beside settings.json.</summary>
    public static KnownServers Default { get; } = new(Path.Combine(RFpix.Settings.AppSettings.Folder, "known servers.json"));

    private readonly string _path;
    private readonly object _lock = new();   // the digital and analog uploaders, and Test, may check at once

    public KnownServers(string path) => _path = path;

    /// <summary>The name a server is kept under: "SFTP example.com:22".</summary>
    public static string Key(string protocol, string host, int port) => $"{protocol} {host.Trim().ToLowerInvariant()}:{port}";

    /// <summary>The fingerprint remembered for a server, or null.</summary>
    public string? Remembered(string key)
    {
        lock (_lock) return Load() is { } known && known.TryGetValue(key, out var fp) ? fp : null;
    }

    /// <summary>Checks a server's identity, remembering it if it's the first time (or a trusted renewal).</summary>
    /// <param name="trusted">FTPS only: the certificate is one the computer trusts, for the server's name.</param>
    public ServerCheck Check(string key, string fingerprint, bool trusted = false)
    {
        lock (_lock)
        {
            if (Load() is not { } known) return ServerCheck.Unreadable;
            if (!known.TryGetValue(key, out var saved))
            {
                known[key] = fingerprint;
                Save(known);
                return ServerCheck.First;
            }
            if (string.Equals(saved, fingerprint, StringComparison.OrdinalIgnoreCase)) return ServerCheck.Same;
            if (!trusted) return ServerCheck.Changed;
            known[key] = fingerprint;
            Save(known);
            return ServerCheck.Renewed;
        }
    }

    /// <summary>Forgets a server (the next connection remembers it again). True if there was one. If the file is damaged,
    /// it's set aside (as .damaged) and every server forgotten: true. Throws <see cref="IOException"/> if it can't be got at.</summary>
    public bool Forget(string key)
    {
        lock (_lock)
        {
            if (Load() is not { } known)
            {
                try { File.Move(_path, _path + ".damaged", overwrite: true); }
                catch (UnauthorizedAccessException ex) { throw new IOException(ex.Message, ex); }
                return true;
            }
            if (!known.Remove(key)) return false;
            Save(known);
            return true;
        }
    }

    // What's remembered (nothing, if there's no file yet), or null if the file is there but can't be read.
    private Dictionary<string, string>? Load()
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                if (!File.Exists(_path)) return new(StringComparer.Ordinal);
                var read = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_path));
                return new(read ?? throw new JsonException("it's empty"), StringComparer.Ordinal);
            }
            catch (IOException) when (attempt < 5)
            {
                Thread.Sleep(100);   // another program (a backup, say) has it for a moment
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                RFpix.Diagnostics.AppLog.Error("Upload", $"Couldn't read {Path.GetFileName(_path)}: {ex.Message}");
                return null;
            }
        }
    }

    private void Save(Dictionary<string, string> known)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            // A new file that replaces the old in one step, as settings.json (RF-010).
            string temp = _path + ".new";
            File.WriteAllText(temp, JsonSerializer.Serialize(known, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, _path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            RFpix.Diagnostics.AppLog.Error("Upload", $"Couldn't save {Path.GetFileName(_path)}: {ex.Message}");
        }
    }
}

/// <summary>The server's identity isn't the one remembered: RFpix stopped before logging in.</summary>
public sealed class ServerChangedException(string protocol, string host)
    : IOException($"{host} isn't the server RFpix remembered: its {(protocol == "SFTP" ? "host key" : "certificate")} has changed " +
                  "since the first upload, so RFpix stopped before sending your password. If your web host changed it (a new " +
                  "certificate, or a move to a new server), click Forget the remembered server on Settings > FTP server, then " +
                  "test or upload again. If you don't know why it changed, ask your host first: something may be posing as your server.")
{
    public string Protocol { get; } = protocol;
    public string Host { get; } = host;
}

/// <summary>The remembered servers can't be read: RFpix stopped before logging in.</summary>
public sealed class KnownServersUnreadableException(string host)
    : IOException($"RFpix can't read its file of remembered servers, so it can't check that {host} is the same one as before, and " +
                  "stopped before sending your password. Test or upload again in a moment. If this keeps happening, the file is " +
                  "damaged: click Forget the remembered server on Settings > FTP server to start a new one (it forgets every server).")
{
}
