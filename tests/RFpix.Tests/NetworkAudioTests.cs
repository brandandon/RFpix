// NetworkAudioTests.cs - the network output (Dec 23, 2026), against a pretend remote station that speaks the FT-991A
// remote program's WebSocket protocol (v0.7.1): log in, the sound as 16-bit samples, paced by "played", "end" and
// "done", "stop" and "stopped".

using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using RFpix.Audio;
using RFpix.Audio.Network;
using Xunit;

namespace RFpix.Tests;

/// <summary>Run on their own: the pretend station is in the test program too, and with the decoding tests going at the
/// same time neither end got a turn for over 10 s on GitHub's Windows computer (Dec 23, 2026).</summary>
[CollectionDefinition("Network audio", DisableParallelization = true)]
public class NetworkAudioAlone { }

[Collection("Network audio")]   // ShackAudioLink's timing settings are shared
public class NetworkAudioTests
{
    [Fact]
    public async Task The_sound_arrives_exactly_with_the_level_and_paced_to_the_radio()
    {
        await using var shack = await FakeShack.StartAsync(speed: 4);
        var sound = new float[48000 * 2];                          // 2 s, a ramp from -1.2 to 1.2 (clipped at the ends)
        for (int i = 0; i < sound.Length; i++) sound[i] = -1.2f + 2.4f * i / sound.Length;
        var reports = new List<double>();
        using (var link = await ShackAudioLink.ConnectAsync(shack.Address, "secret", 48000, CancellationToken.None))
            await link.SendAsync(sound, () => 0.5, new Progress<double>(reports.Add), CancellationToken.None);

        Assert.Equal("RFpix", shack.Client!.Split(' ')[0]);
        Assert.Equal(sound.Length, shack.Received.Count);
        for (int i = 0; i < sound.Length; i++)
            Assert.Equal((short)Math.Round(Math.Clamp(sound[i] * 0.5f, -1f, 1f) * 32767), shack.Received[i]);
        Assert.True(shack.EndReceived);
        Assert.True(shack.MostAhead <= 1.3, $"{shack.MostAhead:0.00} s ahead of the radio");   // the target, 1 s, plus a message
        Assert.True(shack.Messages.Count > 30, "sent in short messages");
        Assert.All(shack.Messages, n => Assert.True(n <= 2400));     // 50 ms each
    }

    [Fact]
    public async Task A_wrong_password_is_refused_with_the_stations_reason()
    {
        await using var shack = await FakeShack.StartAsync();
        var ex = await Assert.ThrowsAsync<AudioException>(() =>
            ShackAudioLink.ConnectAsync(shack.Address, "guess", 48000, CancellationToken.None));
        Assert.Contains("wrong password", ex.Message);
    }

    [Fact]
    public async Task A_bad_address_or_no_station_says_what_to_fix()
    {
        var ex = await Assert.ThrowsAsync<AudioException>(() => ShackAudioLink.ConnectAsync("", "x", 48000, CancellationToken.None));
        Assert.Contains("Type the remote station's address", ex.Message);
        ex = await Assert.ThrowsAsync<AudioException>(() => ShackAudioLink.ConnectAsync("http://shack/api/txaudio", "x", 48000, CancellationToken.None));
        Assert.Contains("ws://", ex.Message);
        ex = await Assert.ThrowsAsync<AudioException>(() =>
            ShackAudioLink.ConnectAsync($"ws://127.0.0.1:{FakeShack.FreePort()}/api/txaudio", "x", 48000, CancellationToken.None));
        Assert.Contains("Is the remote program running", ex.Message);
    }

    [Fact]
    public async Task The_station_stopping_the_transmission_is_an_error_with_its_reason()
    {
        await using var shack = await FakeShack.StartAsync(speed: 4, stopAfter: 0.5);
        using var link = await ShackAudioLink.ConnectAsync(shack.Address, "secret", 48000, CancellationToken.None);
        var ex = await Assert.ThrowsAsync<AudioException>(() => link.SendAsync(new float[48000 * 3], null, null, CancellationToken.None));
        Assert.Contains("unkeyed at the radio", ex.Message);
    }

    // An endless message mustn't fill the computer's memory (ChatGPT's review, Dec 23, 2026): the link is dropped instead.
    [Fact]
    public async Task A_far_too_long_message_from_the_station_ends_the_link()
    {
        await using var shack = await FakeShack.StartAsync(tooLong: true);
        var ex = await Assert.ThrowsAsync<AudioException>(() =>
            ShackAudioLink.ConnectAsync(shack.Address, "secret", 48000, CancellationToken.None));
        Assert.Contains("over 64 kB", ex.Message);
    }

    [Fact]
    public async Task Stop_tells_the_station_to_stop()
    {
        await using var shack = await FakeShack.StartAsync(speed: 4);
        using var link = await ShackAudioLink.ConnectAsync(shack.Address, "secret", 48000, CancellationToken.None);
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(400));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => link.SendAsync(new float[48000 * 5], null, null, stop.Token));
        await shack.StopReceived.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.True(shack.Received.Count < 48000 * 5);
    }

    // Code review, Dec 23, 2026: on the window's thread, a window busy for a second made a gap in the sound.
    [Fact]
    public async Task The_sound_is_sent_away_from_the_windows_thread()
    {
        await using var shack = await FakeShack.StartAsync(speed: 4);
        var settings = RFpix.Settings.AppSettings.Current;      // in memory only: not saved
        var (address, password) = (settings.NetworkAudioAddress, settings.NetworkAudioProtectedPassword);
        try
        {
            settings.NetworkAudioAddress = shack.Address;
            settings.NetworkAudioProtectedPassword = "plain:" + Convert.ToBase64String("secret"u8);
            var window = new SynchronizationContext();
            var seen = new System.Collections.Concurrent.ConcurrentBag<SynchronizationContext?>();
            SynchronizationContext.SetSynchronizationContext(window);
            var playing = new NetworkAudioOutput(new Cards()).PlayAsync(NetworkAudioOutput.DeviceId, new float[48000], 48000,
                () => { seen.Add(SynchronizationContext.Current); return 1; }, null, CancellationToken.None);
            SynchronizationContext.SetSynchronizationContext(null);
            await playing;
            Assert.NotEmpty(seen);
            Assert.DoesNotContain(window, seen);
            Assert.Equal(48000, shack.Received.Count);
        }
        finally { (settings.NetworkAudioAddress, settings.NetworkAudioProtectedPassword) = (address, password); }
    }

    [Fact]
    public async Task The_network_choice_is_listed_after_the_sound_cards_and_needs_no_calibration()
    {
        var output = new NetworkAudioOutput(new Cards());
        var devices = output.GetDevices();
        Assert.Equal(new[] { "card", NetworkAudioOutput.DeviceId }, devices.Select(d => d.Id));
        Assert.True(NetworkAudioOutput.Is(devices[1].Id));
        var ex = await Assert.ThrowsAsync<AudioException>(() =>
            output.MeasureClockAsync(NetworkAudioOutput.DeviceId, TimeSpan.FromSeconds(1), (_, _, _) => { }, CancellationToken.None));
        Assert.Contains("needs no calibration", ex.Message);
    }

    private sealed class Cards : IAudioOutput
    {
        public IReadOnlyList<AudioDeviceInfo> GetDevices() => new[] { new AudioDeviceInfo("card", "Speakers (USB Audio CODEC)") };
        public Task PlayAsync(string deviceId, float[] samples, int sampleRate, Func<double>? level, IProgress<double>? progress,
                              CancellationToken cancel) => Task.CompletedTask;
        public void Dispose() { }
    }

    /// <summary>A pretend remote station: takes the sound and "plays" it <c>speed</c> times faster than real time.</summary>
    private sealed class FakeShack : IAsyncDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly double _speed;
        private readonly double? _stopAfter;
        private bool _tooLong;                    // answers the login with a message that's far too long
        private Task _serving = Task.CompletedTask;

        public string Address { get; private set; } = "";
        public string? Client { get; private set; }
        public List<short> Received { get; } = new();
        public List<int> Messages { get; } = new();
        public bool EndReceived { get; private set; }
        public double MostAhead { get; private set; }
        public TaskCompletionSource StopReceived { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private FakeShack(double speed, double? stopAfter) { _speed = speed; _stopAfter = stopAfter; }

        public static int FreePort()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return port;
        }

        public static Task<FakeShack> StartAsync(double speed = 1, double? stopAfter = null, bool tooLong = false)
        {
            var shack = new FakeShack(speed, stopAfter) { _tooLong = tooLong };
            int port = FreePort();
            shack._listener.Prefixes.Add($"http://127.0.0.1:{port}/api/txaudio/");
            shack._listener.Start();
            shack.Address = $"ws://127.0.0.1:{port}/api/txaudio/";
            shack._serving = Task.Run(shack.ServeAsync);
            return Task.FromResult(shack);
        }

        private async Task ServeAsync()
        {
            var context = await _listener.GetContextAsync();
            var ws = (await context.AcceptWebSocketAsync(null)).WebSocket;
            var hello = JsonDocument.Parse(await ReadAsync(ws) ?? "{}").RootElement;
            Client = hello.GetProperty("client").GetString();
            if (hello.GetProperty("password").GetString() != "secret")
            {
                await SendAsync(ws, "{\"t\":\"error\",\"msg\":\"wrong password\"}");
                await ws.CloseAsync(WebSocketCloseStatus.PolicyViolation, "", CancellationToken.None);
                return;
            }
            if (_tooLong)
            {
                await SendAsync(ws, "{\"t\":\"ready\",\"x\":\"" + new string('x', ShackAudioLink.LongestMessage) + "\"}");
                return;
            }
            await SendAsync(ws, "{\"t\":\"ready\",\"rate\":48000,\"ahead\":4.0}");

            var clock = Stopwatch.StartNew();
            bool started = false, ended = false;
            double startedAt = 0;
            var sending = new SemaphoreSlim(1);
            double Played()
            {
                if (!started) return 0;
                return Math.Min(Received.Count / 48000.0, (clock.Elapsed.TotalSeconds - startedAt) * _speed);
            }
            async Task Say(string text)
            {
                await sending.WaitAsync();
                try { await SendAsync(ws, text); } finally { sending.Release(); }
            }
            using var quit = new CancellationTokenSource();
            var statuses = Task.Run(async () =>
            {
                while (!quit.IsCancellationRequested)
                {
                    await Task.Delay(50);
                    double played;
                    lock (Received) played = Played();
                    if (_stopAfter is { } at && played >= at)
                    {
                        await Say("{\"t\":\"stopped\",\"msg\":\"unkeyed at the radio\"}");
                        await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None);
                        return;
                    }
                    if (ended && played >= Received.Count / 48000.0)
                    {
                        await Say($"{{\"t\":\"done\",\"played\":{played:0.000},\"gaps\":0}}");
                        return;
                    }
                    await Say($"{{\"t\":\"status\",\"buffered\":0.5,\"played\":{played:0.000},\"keyed\":true,\"gaps\":0}}");
                }
            });

            var buffer = new byte[65536];
            try
            {
                while (ws.State == WebSocketState.Open)
                {
                    using var message = new MemoryStream();
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await ws.ReceiveAsync(buffer, CancellationToken.None);
                        message.Write(buffer, 0, result.Count);
                    } while (!result.EndOfMessage && result.MessageType != WebSocketMessageType.Close);
                    if (result.MessageType == WebSocketMessageType.Close) break;
                    var bytes = message.ToArray();
                    if (result.MessageType == WebSocketMessageType.Binary)
                    {
                        lock (Received)
                        {
                            if (!started) { started = true; startedAt = clock.Elapsed.TotalSeconds; }
                            Messages.Add(bytes.Length / 2);
                            for (int i = 0; i + 1 < bytes.Length; i += 2) Received.Add(BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(i)));
                            MostAhead = Math.Max(MostAhead, Received.Count / 48000.0 - Played());
                        }
                        continue;
                    }
                    string kind = JsonDocument.Parse(Encoding.UTF8.GetString(bytes)).RootElement.GetProperty("t").GetString()!;
                    if (kind == "end") { EndReceived = true; ended = true; }
                    if (kind == "stop")
                    {
                        StopReceived.TrySetResult();
                        await Say("{\"t\":\"stopped\",\"msg\":\"stopped by the sender\"}");
                        await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None);
                        break;
                    }
                }
            }
            catch (WebSocketException) { /* the sender hung up */ }
            await statuses.WaitAsync(TimeSpan.FromSeconds(5)).ContinueWith(_ => { });
            quit.Cancel();
        }

        private static Task SendAsync(WebSocket ws, string text) =>
            ws.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, CancellationToken.None);

        private static async Task<string?> ReadAsync(WebSocket ws)
        {
            var buffer = new byte[4096];
            var result = await ws.ReceiveAsync(buffer, CancellationToken.None);
            return result.MessageType == WebSocketMessageType.Text ? Encoding.UTF8.GetString(buffer, 0, result.Count) : null;
        }

        public async ValueTask DisposeAsync()
        {
            try { await _serving.WaitAsync(TimeSpan.FromSeconds(5)); } catch (Exception) { /* finished or failed */ }
            _listener.Close();
        }
    }
}
