// KnownServersTests.cs - remembering the website's server the first time (KnownServers, RF-005, 0.8.2).

using RFpix.Upload;
using Xunit;

namespace RFpix.Tests;

public class KnownServersTests
{
    private static (KnownServers Known, string Path) Fresh()
    {
        string folder = Path.Combine(Path.GetTempPath(), "rfpix-known-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(folder, "known servers.json");
        return (new KnownServers(path), path);
    }

    [Fact]
    public void The_first_connection_is_remembered_and_the_same_server_passes_after()
    {
        var (known, path) = Fresh();
        string key = KnownServers.Key("SFTP", "Example.com ", 22);
        Assert.Equal("SFTP example.com:22", key);
        Assert.Equal(ServerCheck.First, known.Check(key, "SHA256:abc"));
        Assert.Equal(ServerCheck.Same, known.Check(key, "SHA256:abc"));
        Assert.Equal("SHA256:abc", new KnownServers(path).Remembered(key));   // kept in the file
    }

    [Fact]
    public void A_changed_server_is_refused_and_not_remembered_in_its_place()
    {
        var (known, _) = Fresh();
        string key = KnownServers.Key("SFTP", "example.com", 22);
        known.Check(key, "SHA256:abc");
        Assert.Equal(ServerCheck.Changed, known.Check(key, "SHA256:xyz"));
        Assert.Equal(ServerCheck.Changed, known.Check(key, "SHA256:xyz"));   // still refused next time
        Assert.Equal("SHA256:abc", known.Remembered(key));
    }

    [Fact]
    public void A_new_certificate_the_computer_trusts_replaces_the_old_one()
    {
        // FTPS: hosts renew certificates every few months; one the computer trusts for the name is fine.
        var (known, _) = Fresh();
        string key = KnownServers.Key("FTPS", "example.com", 21);
        known.Check(key, "SHA256:old", trusted: true);
        Assert.Equal(ServerCheck.Renewed, known.Check(key, "SHA256:new", trusted: true));
        Assert.Equal(ServerCheck.Same, known.Check(key, "SHA256:new"));
        Assert.Equal(ServerCheck.Changed, known.Check(key, "SHA256:other", trusted: false));
    }

    [Fact]
    public void Forgetting_a_server_lets_the_next_connection_remember_it_again()
    {
        var (known, _) = Fresh();
        string key = KnownServers.Key("SFTP", "example.com", 22);
        known.Check(key, "SHA256:abc");
        Assert.True(known.Forget(key));
        Assert.False(known.Forget(key));
        Assert.Equal(ServerCheck.First, known.Check(key, "SHA256:xyz"));
    }

    [Fact]
    public void Each_server_and_port_is_kept_apart()
    {
        var (known, _) = Fresh();
        known.Check(KnownServers.Key("SFTP", "example.com", 22), "SHA256:abc");
        Assert.Equal(ServerCheck.First, known.Check(KnownServers.Key("SFTP", "example.com", 2222), "SHA256:xyz"));
        Assert.Equal(ServerCheck.First, known.Check(KnownServers.Key("FTPS", "example.com", 22), "SHA256:xyz"));
        Assert.Equal(ServerCheck.First, known.Check(KnownServers.Key("SFTP", "example.org", 22), "SHA256:xyz"));
    }

    [Fact]
    public void With_a_damaged_file_RFpix_stops_until_the_servers_are_forgotten()
    {
        var (known, path) = Fresh();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string key = KnownServers.Key("SFTP", "example.com", 22);
        foreach (string damaged in new[] { "{ not json", "", "null" })
        {
            File.WriteAllText(path, damaged);
            Assert.Equal(ServerCheck.Unreadable, known.Check(key, "SHA256:abc"));
            Assert.Equal(ServerCheck.Unreadable, known.Check(key, "SHA256:abc", trusted: true));
            Assert.Null(known.Remembered(key));
            Assert.Equal(damaged, File.ReadAllText(path));   // not written over
        }
        Assert.True(known.Forget(key));                      // set aside, to start afresh
        Assert.True(File.Exists(path + ".damaged"));
        Assert.Equal(ServerCheck.First, known.Check(key, "SHA256:abc"));
        Assert.Equal(ServerCheck.Same, known.Check(key, "SHA256:abc"));
    }

    [Fact]
    public void A_file_another_program_has_for_a_moment_is_waited_for()
    {
        var (known, path) = Fresh();
        string key = KnownServers.Key("SFTP", "example.com", 22);
        known.Check(key, "SHA256:abc");
        var held = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.Equal(ServerCheck.Unreadable, known.Check(key, "SHA256:xyz"));   // held on to: RFpix stops
        var clock = System.Diagnostics.Stopwatch.StartNew();
        double released = 0;
        var letGo = new Thread(() => { Thread.Sleep(100); held.Dispose(); released = clock.Elapsed.TotalSeconds; });
        letGo.Start();
        var check = known.Check(key, "SHA256:xyz");                              // let go meanwhile: checked as usual
        double took = clock.Elapsed.TotalSeconds;
        letGo.Join();
        Assert.True(check == ServerCheck.Changed, $"{check} after {took:0.00} s; let go after {released:0.00} s");
    }

    [Fact]
    public void The_message_for_an_unreadable_file_says_what_to_do()
    {
        string message = new KnownServersUnreadableException("example.com").Message;
        Assert.Contains("before sending your password", message);
        Assert.Contains("Forget the remembered server", message);
    }

    [Fact]
    public void The_message_for_a_changed_server_says_the_password_wasnt_sent()
    {
        var ex = new ServerChangedException("SFTP", "example.com");
        Assert.Contains("host key", ex.Message);
        Assert.Contains("before sending your password", ex.Message);
        Assert.Contains("Forget the remembered server", ex.Message);
        Assert.Contains("certificate", new ServerChangedException("FTPS", "example.com").Message);
    }
}
