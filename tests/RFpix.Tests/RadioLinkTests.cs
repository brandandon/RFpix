using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using RFpix.Analog;
using RFpix.Audio;
using RFpix.Imaging;
using RFpix.Radio;
using RFpix.Settings;
using RFpix.Upload;
using RFpix.Views;
using Xunit;

namespace RFpix.Tests;

/// <summary>The radio's link is kept busy whichever pages are open (0.9.5; Dan, Dec 24, 2026): a remote station un-keys
/// when its link goes quiet, and RFpix only asked the radio anything once Settings had been opened.</summary>
[Collection("Radio sharing, on its own")]
public class RadioLinkTests
{
    /// <summary>A pretend remote station: enough of Hamlib's rigctld for RFpix to connect, read and key.</summary>
    private sealed class PretendRemote : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly List<TcpClient> _clients = new();
        private readonly List<(double At, string Line)> _heard = new();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        public volatile bool Keyed;
        public volatile bool Dead;   // answers nothing more, and hangs up
        public volatile bool ModeFails;   // gives the frequency, but not the mode

        public PretendRemote()
        {
            _listener.Start();
            Address = $"127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}";
            _ = Task.Run(async () =>
            {
                try
                {
                    while (true)
                    {
                        var client = await _listener.AcceptTcpClientAsync();
                        lock (_clients) _clients.Add(client);
                        _ = Task.Run(() => Serve(client));
                    }
                }
                catch (Exception) { /* the test is over */ }
            });
        }

        public string Address { get; }
        public double Now => _clock.Elapsed.TotalSeconds;

        /// <summary>The longest the link was silent between two times.</summary>
        public double LongestSilence(double from, double to)
        {
            lock (_heard)
            {
                double last = from, longest = 0;
                foreach (var (at, _) in _heard.Where(h => h.At >= from && h.At <= to)) { longest = Math.Max(longest, at - last); last = at; }
                return Math.Max(longest, to - last);
            }
        }

        private const string State = "1\n2\n2\n150000 1500000000 0x1ff -1 -1 0x10000003 0x3\n0 0 0 0 0 0 0\n150000 1500000000 0x1ff 5000 100000 0x10000003 0x3\n0 0 0 0 0 0 0\n" +
            "0x1ff 1\n0x1ff 0\n0 0\n0x1e 2400\n0x2 500\n0x1 8000\n0x1 2400\n0x20 15000\n0x20 8000\n0x40 230000\n0 0\n9990\n9990\n10000\n0\n10 \n10 20 30 \n" +
            "0xffffffff\n0xffffffff\n0xf7ffffff\n0x83ffffff\n0xffffffff\n0xffffffbf\nptt_type=0x1\ntargetable_vfo=0x0\nhas_set_vfo=1\nhas_get_vfo=1\n" +
            "has_set_freq=1\nhas_get_freq=1\ntimeout=0\nrig_model=1035\nrigctld_version=Hamlib 4.6\ndone\n";

        private void Serve(TcpClient client)
        {
            try
            {
                using var reader = new StreamReader(client.GetStream());
                while (reader.ReadLine() is { } line)
                {
                    if (Dead) { client.Close(); return; }
                    lock (_heard) _heard.Add((Now, line));
                    string command = line.TrimStart('\\', '+');
                    string answer;
                    if (command.StartsWith("chk_vfo")) answer = "0\n";
                    else if (command.StartsWith("dump_state")) answer = State;
                    else if (command.StartsWith('T')) { Keyed = !command.TrimEnd().EndsWith('0'); answer = "RPRT 0\n"; }
                    else if (command.StartsWith('t')) answer = Keyed ? "1\n" : "0\n";
                    else if (command.StartsWith('f')) answer = "14230000\n";
                    else if (command.StartsWith('m')) answer = ModeFails ? "RPRT -1\n" : "USB\n2700\n";
                    else if (command.StartsWith('v')) answer = "VFOA\n";
                    else if (command.StartsWith('s')) answer = "0\nVFOA\n";
                    else answer = "RPRT 0\n";
                    client.GetStream().Write(Encoding.ASCII.GetBytes(answer));
                }
            }
            catch (Exception) { /* closed */ }
        }

        public void HangUp()
        {
            Dead = true;
            _listener.Stop();
            lock (_clients) foreach (var client in _clients) client.Close();
        }

        public void Dispose() => HangUp();
    }

    private static async Task Until(Func<bool> done, double seconds, string what)
    {
        var clock = Stopwatch.StartNew();
        while (!done())
        {
            Assert.True(clock.Elapsed.TotalSeconds < seconds, what);
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(20);
        }
    }

    /// <summary>A picture still arriving as a played recording ends is finished after the player has stopped: its
    /// website copy must not say it came in on the frequency the radio is on now (review of 0.9.6, Dec 27, 2026).</summary>
    [AvaloniaFact]
    public async Task A_picture_a_played_recording_ends_on_gets_no_frequency()
    {
        var folder = Directory.CreateTempSubdirectory("rfpix-recording-");
        var settings = AppSettings.Current;   // in memory only: put back below
        var (upload, pictures, mode) = (settings.Upload, settings.PicturesFolder, settings.Mode);
        using var remote = new PretendRemote();
        try
        {
            settings.PicturesFolder = Path.Combine(folder.FullName, "pictures");
            settings.Upload = new UploadSettings { Folder = Path.Combine(folder.FullName, "web"), SaveCopies = true, Upload = false, StampFrequency = true };
            settings.SetMode(PictureMode.Analog, save: false);

            // The first four fifths of a Robot 36 picture: the recording stops before the picture does.
            var grey = new byte[320 * 240 * 4];
            Array.Fill(grey, (byte)128);
            var audio = SstvEncoder.Audio(new DecodedPicture(320, 240, grey), SstvModes.Get(SstvMode.Robot36));
            string wav = Path.Combine(folder.FullName, "cut.wav");
            using (var writer = new WavWriter(wav, 48000)) writer.Write(audio.AsSpan(0, audio.Length * 4 / 5));

            await RadioService.ConnectIfNeededAsync(new RadioSettings { Choice = "rigctld", Port = remote.Address });
            await Until(() => RadioService.Last is not null, 10, "The radio was never asked what it's on.");

            using var page = new ReceivePage();
            var player = (WavFileAudioInput)Private(page, "_player");
            var kept = (System.Collections.IList)Private(page, "_kept");
            player.Speed = 8;
            player.Start(wav);
            await Until(() => kept.Count > 0, 60, "No picture came out of the recording.");

            var facts = (StampFacts?)kept[0]!.GetType().GetProperty("Facts")!.GetValue(kept[0]);
            Assert.NotNull(facts);
            Assert.Null(facts.FrequencyHz);
            await (Task)kept[0]!.GetType().GetProperty("WebsiteCopy")!.GetValue(kept[0])!;
        }
        finally
        {
            await RadioService.DisconnectAsync(evenIfKeyed: true);
            (settings.Upload, settings.PicturesFolder) = (upload, pictures);
            settings.SetMode(mode, save: false);
            try { folder.Delete(recursive: true); } catch (IOException) { /* still in use: the system clears it later */ }
        }
    }

    private static object Private(object of, string field) =>
        of.GetType().GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(of)!;

    /// <summary>A mode that can't be read is said once for the connection, however often reads that work come in
    /// between (KA9SQQ's log, Dec 31, 2026: 71 times in 7 minutes).</summary>
    [Fact]
    public async Task A_mode_that_cant_be_read_is_logged_once()
    {
        using var remote = new PretendRemote();
        var said = new List<string>();
        void Written(string area, string message) { if (message.Contains("but not its mode")) lock (said) said.Add(message); }
        RFpix.Diagnostics.AppLog.Written += Written;
        try
        {
            await RadioService.ConnectIfNeededAsync(new RadioSettings { Choice = "rigctld", Port = remote.Address });
            await Until(() => RadioService.Last is { Mode: not 0 }, 10, "The mode was never read.");
            for (int time = 0; time < 2; time++)
            {
                remote.ModeFails = true;
                await Until(() => RadioService.Last is { Mode: 0 }, 10, "The mode never failed.");
                remote.ModeFails = false;
                await Until(() => RadioService.Last is { Mode: not 0 }, 10, "The mode never came back.");
            }
            lock (said) Assert.Single(said);
        }
        finally
        {
            RFpix.Diagnostics.AppLog.Written -= Written;
            await RadioService.DisconnectAsync(evenIfKeyed: true);
        }
    }

    [Fact]
    public async Task With_no_page_open_the_link_is_never_quiet_even_while_keyed()
    {
        using var remote = new PretendRemote();
        try
        {
            // As Send does it: connect with the saved settings, then key.
            var radio = await RadioService.ConnectIfNeededAsync(new RadioSettings { Choice = "rigctld", Port = remote.Address });
            await Until(() => RadioService.Last is not null, 10, "The radio was never asked what it's on.");
            Assert.Equal(14_230_000, RadioService.Last!.Value.Hz);

            radio.Key(TimeSpan.FromSeconds(60));
            Assert.True(remote.Keyed);
            double from = remote.Now;
            await Task.Delay(TimeSpan.FromSeconds(6));
            double to = remote.Now;
            Assert.True(remote.Keyed);
            Assert.True(remote.LongestSilence(from, to) < 4, $"The link was silent for {remote.LongestSilence(from, to):0.0} s while keyed.");
            radio.Unkey();
            Assert.False(remote.Keyed);
        }
        finally { await RadioService.DisconnectAsync(evenIfKeyed: true); }
        Assert.Null(RadioService.Last);
    }

    [Fact]
    public async Task A_radio_that_goes_away_is_noticed_with_no_page_open()
    {
        using var remote = new PretendRemote();
        string? why = null;
        void Lost(string message) => why = message;
        RadioService.Lost += Lost;
        try
        {
            await RadioService.ConnectAsync(new RadioSettings { Choice = "rigctld", Port = remote.Address });
            await Until(() => RadioService.Last is not null, 10, "The radio was never asked what it's on.");
            remote.HangUp();
            await Until(() => why is not null, 40, "The lost radio wasn't noticed.");
            Assert.StartsWith("Lost contact with the radio.", why);
            Assert.Null(RadioService.Current);
        }
        finally
        {
            RadioService.Lost -= Lost;
            await RadioService.DisconnectAsync(evenIfKeyed: true);
        }
    }

    [AvaloniaFact]
    public async Task Settings_opened_after_Send_connected_shows_the_radio()
    {
        using var remote = new PretendRemote();
        try
        {
            await RadioService.ConnectIfNeededAsync(new RadioSettings { Choice = "rigctld", Port = remote.Address });
            await Until(() => RadioService.Last is not null, 10, "The radio was never asked what it's on.");
            using var page = new RadioPage();   // opened only now
            Assert.Contains("14.230.000 MHz", page.FindControl<TextBlock>("FrequencyText")!.Text);
            Assert.Equal("Disconnect", page.FindControl<Button>("ConnectButton")!.Content);

            await RadioService.DisconnectAsync();
            await Until(() => page.FindControl<TextBlock>("FrequencyText")!.Text == "", 5, "The frequency stayed after disconnecting.");
            Assert.Equal("Connect", page.FindControl<Button>("ConnectButton")!.Content);
        }
        finally { await RadioService.DisconnectAsync(evenIfKeyed: true); }
    }
}
