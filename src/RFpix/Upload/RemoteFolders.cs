// RemoteFolders.cs - the three ways of reaching the website's folder: FTP, FTPS (FTP with
// encryption, "explicit TLS") and SFTP (file transfer over SSH). FTP and FTPS use the
// FluentFTP library, SFTP uses SSH.NET (both MIT licence).

using System.Net.Security;
using System.Security.Cryptography;
using FluentFTP;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace RFpix.Upload;

public static class RemoteFolders
{
    /// <summary>Logs in with the settings (and changes to the server folder, if one is set). For FTPS and SFTP the
    /// server's identity is checked against the one remembered first (KnownServers), before the password goes.</summary>
    public static IRemoteFolder Connect(UploadSettings s) => Connect(s, KnownServers.Default);

    public static IRemoteFolder Connect(UploadSettings s, KnownServers known)
    {
        string password = Secrets.Reveal(s.ProtectedPassword);
        IRemoteFolder remote = s.Protocol == "SFTP" ? new Sftp(s, password, known) : new Ftp(s, password, known);
        return remote;
    }

    /// <summary>Notes in the log what the identity check found (only when it's news).</summary>
    private static void LogCheck(ServerCheck check, string protocol, string host, string fingerprint)
    {
        string what = protocol == "SFTP" ? "host key" : "certificate";
        switch (check)
        {
            case ServerCheck.First:
                RFpix.Diagnostics.AppLog.Info("Upload", $"First {protocol} connection to {host}: its {what} remembered ({fingerprint}).");
                break;
            case ServerCheck.Renewed:
                RFpix.Diagnostics.AppLog.Info("Upload", $"{host} has a new {what}, trusted by this computer for its name: remembered instead ({fingerprint}).");
                break;
            case ServerCheck.Changed:
                RFpix.Diagnostics.AppLog.Error("Upload", $"{host}'s {what} isn't the one remembered ({fingerprint}); stopped before logging in.");
                break;
        }
    }

    private sealed class Ftp : IRemoteFolder
    {
        private readonly FtpClient _client;

        public Ftp(UploadSettings s, string password, KnownServers known)
        {
            _client = new FtpClient(s.Host, s.Username, password, s.Port);
            _client.Config.ConnectTimeout = 30000;
            _client.Config.DataConnectionType = FtpDataConnectionType.AutoPassive;
            bool changed = false, unreadable = false;
            if (s.Protocol == "FTPS")
            {
                _client.Config.EncryptionMode = FtpEncryptionMode.Explicit;
                // Many hosts use certificates of their own, or for their own name, so a strict check would fail
                // for many (why RFpix checked nothing before 0.8.2). Now: remembered the first time (KnownServers).
                // The check comes as the encryption starts, before the user name and password are sent.
                _client.Config.ValidateAnyCertificate = false;
                string key = KnownServers.Key(s.Protocol, s.Host, s.Port);
                _client.ValidateCertificate += (_, e) =>
                {
                    string fingerprint = "SHA256:" + e.Certificate.GetCertHashString(HashAlgorithmName.SHA256);
                    var check = known.Check(key, fingerprint, trusted: e.PolicyErrors == SslPolicyErrors.None);
                    LogCheck(check, s.Protocol, s.Host, fingerprint);
                    changed |= check == ServerCheck.Changed;
                    unreadable |= check == ServerCheck.Unreadable;
                    e.Accept = check is not (ServerCheck.Changed or ServerCheck.Unreadable);
                };
            }
            try { _client.Connect(); }
            catch (Exception) when (changed || unreadable)
            {
                _client.Dispose();
                if (!changed) throw new KnownServersUnreadableException(s.Host);
                throw new ServerChangedException(s.Protocol, s.Host);
            }
            catch (Exception)
            {
                _client.Dispose();
                throw;
            }
            // (Hung up if the folder isn't there: every retry logs in again, and a host allows only so many.)
            try { if (!string.IsNullOrWhiteSpace(s.RemoteFolder)) _client.SetWorkingDirectory(s.RemoteFolder.Trim()); }
            catch (Exception)
            {
                Dispose();
                throw;
            }
        }

        public string WorkingFolder() => _client.GetWorkingDirectory();
        public IReadOnlyList<string> List() =>
            _client.GetNameListing().Select(n => n.Replace('\\', '/').Split('/')[^1]).ToList();
        public void Put(string localPath, string remoteName)
        {
            var status = _client.UploadFile(localPath, remoteName, FtpRemoteExists.Overwrite);
            if (status == FtpStatus.Failed) throw new IOException("The server refused the upload.");
        }
        public long? Size(string remoteName) => _client.GetFileSize(remoteName) is long n && n >= 0 ? n : null;
        public void Delete(string remoteName) => _client.DeleteFile(remoteName);
        public void Rename(string from, string to) => _client.Rename(from, to);
        public void Dispose()
        {
            try { _client.Disconnect(); } catch (Exception) { }
            _client.Dispose();
        }
    }

    private sealed class Sftp : IRemoteFolder
    {
        private readonly SftpClient _client;

        public Sftp(UploadSettings s, string password, KnownServers known)
        {
            var sent = new PasswordAuthenticationMethod(s.Username, password);
            try { _client = LogIn(s, sent, known); }
            // A server that won't take a password that way, only by asking for it ("keyboard-interactive"; FileZilla and
            // WinSCP answer that too): ask again like that. Only then, so a wrong password is still one try.
            catch (SshAuthenticationException) when (sent.AllowedAuthentications is null)
            {
                var asked = new KeyboardInteractiveAuthenticationMethod(s.Username);
                asked.AuthenticationPrompt += (_, e) =>
                {
                    foreach (var prompt in e.Prompts.Where(q => !q.IsEchoed)) prompt.Response = password;
                };
                _client = LogIn(s, asked, known);
            }
            // (Hung up if the folder isn't there: every retry logs in again, and a host allows only so many.)
            try { if (!string.IsNullOrWhiteSpace(s.RemoteFolder)) _client.ChangeDirectory(s.RemoteFolder.Trim()); }
            catch (Exception)
            {
                Dispose();
                throw;
            }
        }

        private static SftpClient LogIn(UploadSettings s, AuthenticationMethod how, KnownServers known)
        {
            var client = new SftpClient(new ConnectionInfo(s.Host, s.Port, s.Username, how));
            client.ConnectionInfo.Timeout = TimeSpan.FromSeconds(30);
            // The host key is checked during the key exchange, before the password is sent; it must stay the one
            // remembered the first time (KnownServers).
            string key = KnownServers.Key(s.Protocol, s.Host, s.Port);
            bool changed = false, unreadable = false;
            client.HostKeyReceived += (_, e) =>
            {
                string fingerprint = "SHA256:" + e.FingerPrintSHA256;
                var check = known.Check(key, fingerprint);
                LogCheck(check, s.Protocol, s.Host, fingerprint);
                changed |= check == ServerCheck.Changed;
                unreadable |= check == ServerCheck.Unreadable;
                e.CanTrust = check is not (ServerCheck.Changed or ServerCheck.Unreadable);
            };
            try { client.Connect(); }
            catch (Exception) when (changed || unreadable)
            {
                client.Dispose();
                if (!changed) throw new KnownServersUnreadableException(s.Host);
                throw new ServerChangedException(s.Protocol, s.Host);
            }
            catch (Exception)
            {
                client.Dispose();
                throw;
            }
            return client;
        }

        public string WorkingFolder() => _client.WorkingDirectory;
        public IReadOnlyList<string> List() =>
            _client.ListDirectory(".").Select(f => f.Name).Where(n => n is not "." and not "..").ToList();
        public void Put(string localPath, string remoteName)
        {
            using var file = File.OpenRead(localPath);
            _client.UploadFile(file, remoteName, canOverride: true);
        }
        public long? Size(string remoteName) => _client.GetAttributes(remoteName).Size;
        public void Delete(string remoteName) => _client.DeleteFile(remoteName);
        public void Rename(string from, string to)
        {
            try { _client.RenameFile(from, to, isPosix: true); }
            catch (Exception) { _client.RenameFile(from, to); }
        }
        public void Dispose()
        {
            try { _client.Disconnect(); } catch (Exception) { }
            _client.Dispose();
        }
    }
}
