// ShackAudioLink.cs - one transmission's sound, sent to a remote station's radio over a WebSocket.
//
// The protocol is the FT-991A remote program's (v0.7.1, Dec 23, 2026); any program that speaks it can take RFpix's sound:
//   - Connect to ws://host:port/path or wss://... (no Origin header: ClientWebSocket sends none).
//   - Text, JSON, within 10 s: {"t":"hello","password":"...","rate":48000,"client":"RFpix 0.9.4"}.
//     The reply is {"t":"ready","rate":48000,"ahead":4.0} or {"t":"error","msg":"..."} (then it closes).
//   - The sound: 16-bit signed integers, little-endian, mono, in binary messages (50 ms each here).
//   - Then {"t":"end"}. The station answers {"t":"done","played":120.0,"gaps":0} once it has all been played.
//   - Stopping: {"t":"stop"}; it answers {"t":"stopped","msg":"..."} and closes. It may also stop by itself (unkeyed,
//     its transmit timer, never keyed, too far ahead) with the same message.
//   - Meanwhile, 4 times a second: {"t":"status","buffered":1.02,"played":12.50,"keyed":true,"gaps":0}.
// The sending is paced from "played": about 1 s ahead of the radio, never more than the station's "ahead" (it stops
// a transmission above 8 s). The WebSocket doesn't key the radio: RFpix keys it through Hamlib, as with a sound card.

using System.Buffers.Binary;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using RFpix.Diagnostics;

namespace RFpix.Audio.Network;

public sealed class ShackAudioLink : IDisposable
{
    /// <summary>The rates the protocol takes.</summary>
    public static readonly int[] Rates = [8000, 11025, 12000, 16000, 22050, 24000, 32000, 44100, 48000, 96000];

    /// <summary>How far ahead of the radio the sound is kept (seconds).</summary>
    public static double AheadTarget { get; set; } = 1.0;
    /// <summary>How long to wait for the station to answer (connecting, logging in, a status while waiting).</summary>
    public static TimeSpan AnswerTimeout { get; set; } = TimeSpan.FromSeconds(10);

    private readonly ClientWebSocket _socket;
    private readonly string _address;
    private readonly Task _reading;
    private readonly object _lock = new();
    private readonly SemaphoreSlim _heard = new(0);
    private double _played, _buffered;
    private int _gaps;
    private long _lastHeard = Stopwatch.GetTimestamp();
    private TaskCompletionSource<(double Played, int Gaps)> _done = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private string? _stopped;                      // the station's reason, once it has stopped
    private readonly CancellationTokenSource _closing = new();

    public int Rate { get; }
    public double MostAhead { get; }

    private ShackAudioLink(ClientWebSocket socket, string address, int rate, double mostAhead)
    {
        _socket = socket;
        _address = address;
        Rate = rate;
        MostAhead = mostAhead;
        _reading = Task.Run(ReadAsync);
    }

    /// <summary>Connects and logs in: on any problem, an <see cref="AudioException"/> saying what to fix (so the radio
    /// is never keyed for a send that can't go out).</summary>
    public static async Task<ShackAudioLink> ConnectAsync(string address, string password, int rate, CancellationToken cancel)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme is not ("ws" or "wss"))
            throw new AudioException(address.Length == 0
                ? "Type the remote station's address in Settings (Radio tab), under the Send list, e.g. ws://shack:8073/api/txaudio."
                : $"\"{address}\" isn't a WebSocket address: it starts ws:// or wss://, e.g. ws://shack:8073/api/txaudio.");
        if (!Rates.Contains(rate)) throw new AudioException($"The network output can't send {rate} Hz sound.");
        var socket = new ClientWebSocket();
        socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(AnswerTimeout);
        try
        {
            await socket.ConnectAsync(uri, timeout.Token);
            string version = AppLog.Version.Length > 0 ? $"RFpix {AppLog.Version}" : "RFpix";
            await SendTextAsync(socket, JsonSerializer.Serialize(new { t = "hello", password, rate, client = version }), timeout.Token);
            var reply = await ReadTextAsync(socket, timeout.Token)
                        ?? throw new AudioException($"{address} closed the connection without answering.");
            using var json = JsonDocument.Parse(reply);
            string kind = Text(json, "t") ?? "";
            if (kind == "error")
                throw new AudioException($"The remote station refused the sound: {Text(json, "msg") ?? "no reason given"}.");
            if (kind != "ready") throw new AudioException($"{address} answered something RFpix doesn't know (\"{kind}\").");
            double ahead = Number(json, "ahead") ?? 4.0;
            AppLog.Info("Send", $"Network sound: connected to {Shown(address)} ({rate} Hz, up to {ahead:0.#} s ahead).");
            return new ShackAudioLink(socket, address, rate, ahead);
        }
        catch (Exception ex) when (ex is not AudioException && !cancel.IsCancellationRequested)
        {
            socket.Dispose();
            throw new AudioException(ex is OperationCanceledException
                ? $"{Shown(address)} didn't answer within {AnswerTimeout.TotalSeconds:0} s. Is the remote program running, the whole address right (with the part after the port, such as /api/txaudio), and the network connected?"
                : $"Couldn't reach {Shown(address)}: {Inner(ex).Message} Is the remote program running, the whole address right (with the part after the port, such as /api/txaudio), and the network connected?");
        }
        catch (Exception ex)
        {
            socket.Dispose();
            // Stop was clicked while connecting: the socket may say so with an error of its own.
            if (ex is not AudioException && cancel.IsCancellationRequested) throw new OperationCanceledException(cancel);
            throw;
        }
    }

    /// <summary>Sends the sound at the pace the radio plays it, then waits until the station has played it all.</summary>
    public async Task SendAsync(float[] samples, Func<double>? level, IProgress<double>? progress, CancellationToken cancel)
    {
        int chunk = Rate / 20;                                    // 50 ms
        double total = samples.Length / (double)Rate;
        double target = Math.Min(AheadTarget, Math.Max(0.5, MostAhead - 0.5));
        var bytes = new byte[chunk * 2];
        try
        {
            for (int at = 0; at < samples.Length; at += chunk)
            {
                double sent = at / (double)Rate;
                // Paced: no further ahead of the radio than the target.
                while (true)
                {
                    ThrowIfStopped();
                    double played;
                    lock (_lock) played = _played;
                    progress?.Report(Math.Min(1, played / Math.Max(total, 1e-9)));
                    if (sent - played <= target) break;
                    if (Since(_lastHeard) > AnswerTimeout.TotalSeconds)
                        throw new AudioException($"{Shown(_address)} stopped answering during the transmission.");
                    await _heard.WaitAsync(TimeSpan.FromMilliseconds(100), cancel);
                }
                int n = Math.Min(chunk, samples.Length - at);
                float gain = level is null ? 1f : (float)Math.Clamp(level(), 0, 1);
                for (int i = 0; i < n; i++)
                {
                    float v = Math.Clamp(samples[at + i] * gain, -1f, 1f);
                    BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(i * 2), (short)Math.Round(v * 32767));
                }
                await _socket.SendAsync(bytes.AsMemory(0, n * 2), WebSocketMessageType.Binary, true, cancel);
            }
            await SendTextAsync(_socket, "{\"t\":\"end\"}", cancel);

            // Until all of it has been played (the station's buffer, a few seconds at most, plus room to spare).
            while (!_done.Task.IsCompleted)
            {
                ThrowIfStopped();
                double played;
                lock (_lock) played = _played;
                progress?.Report(Math.Min(1, played / Math.Max(total, 1e-9)));
                if (Since(_lastHeard) > AnswerTimeout.TotalSeconds)
                    throw new AudioException($"{Shown(_address)} stopped answering at the end of the transmission.");
                await Task.WhenAny(_done.Task, Task.Delay(100, cancel));
                cancel.ThrowIfCancellationRequested();
            }
            ThrowIfStopped();
            var (playedAll, gaps) = await _done.Task;
            progress?.Report(1);
            AppLog.Info("Send", $"Network sound: {playedAll:0.0} s played at the remote station"
                                + (gaps > 0 ? $", with {gaps} gap(s) where the network fell behind." : ", no gaps."));
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            // Stop: the station throws the rest away and closes.
            try
            {
                using var quick = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                await SendTextAsync(_socket, "{\"t\":\"stop\"}", quick.Token);
                await Task.WhenAny(_reading, Task.Delay(2000, CancellationToken.None));
            }
            catch (Exception) { /* closing anyway */ }
            throw;
        }
        catch (Exception ex) when (ex is not AudioException)
        {
            // The connection dropped: the socket's own errors in plain words (the Send tab shows an AudioException).
            if (cancel.IsCancellationRequested) throw new OperationCanceledException(cancel);
            string? why;
            lock (_lock) why = _stopped;
            throw new AudioException(why is not null and not Closed ? $"The remote station stopped the transmission: {why}"
                                     : $"The connection to {Shown(_address)} dropped during the transmission.", ex);
        }
    }

    private const string Closed = "the connection closed";

    private void ThrowIfStopped()
    {
        string? why;
        lock (_lock) why = _stopped;
        if (why is not null) throw new AudioException($"The remote station stopped the transmission: {why}");
    }

    // The station's messages, the whole time.
    private async Task ReadAsync()
    {
        try
        {
            while (!_closing.IsCancellationRequested)
            {
                var text = await ReadTextAsync(_socket, _closing.Token);
                if (text is null) break;
                _lastHeard = Stopwatch.GetTimestamp();
                try
                {
                    using var json = JsonDocument.Parse(text);
                    switch (Text(json, "t"))
                    {
                        case "status":
                            lock (_lock)
                            {
                                _played = Number(json, "played") ?? _played;
                                _buffered = Number(json, "buffered") ?? _buffered;
                                _gaps = (int)(Number(json, "gaps") ?? _gaps);
                            }
                            break;
                        case "done":
                            lock (_lock) { _played = Number(json, "played") ?? _played; _gaps = (int)(Number(json, "gaps") ?? _gaps); }
                            _done.TrySetResult((_played, _gaps));
                            break;
                        case "stopped":
                        case "error":
                            lock (_lock) _stopped = Text(json, "msg") ?? "no reason given";
                            break;
                    }
                }
                catch (JsonException) { /* not JSON: ignored */ }
                _heard.Release();
            }
        }
        catch (Exception) { /* closed */ }
        lock (_lock) _stopped ??= _done.Task.IsCompleted ? null : Closed;
        _heard.Release();
    }

    private static async Task SendTextAsync(ClientWebSocket socket, string text, CancellationToken cancel) =>
        await socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, cancel);

    // The next text message (binary ones are skipped), or null once the connection has closed.
    /// <summary>The station's messages are short (a few hundred bytes): one this long means something's wrong at its end,
    /// and mustn't fill the computer's memory (found in ChatGPT's review of Dec 23, 2026).</summary>
    internal const int LongestMessage = 64 * 1024;

    private static async Task<string?> ReadTextAsync(ClientWebSocket socket, CancellationToken cancel)
    {
        var buffer = new byte[4096];
        while (true)
        {
            using var message = new MemoryStream();
            WebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(buffer, cancel);
                if (result.MessageType == WebSocketMessageType.Close) return null;
                if (message.Length + result.Count > LongestMessage)   // (what the caller does with any other broken connection)
                    throw new WebSocketException($"it sent a message over {LongestMessage / 1024} kB, which isn't one of its own.");
                message.Write(buffer, 0, result.Count);
            } while (!result.EndOfMessage);
            if (result.MessageType == WebSocketMessageType.Text) return Encoding.UTF8.GetString(message.ToArray());
        }
    }

    private static string? Text(JsonDocument json, string name) =>
        json.RootElement.ValueKind == JsonValueKind.Object && json.RootElement.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() : null;

    private static double? Number(JsonDocument json, string name) =>
        json.RootElement.ValueKind == JsonValueKind.Object && json.RootElement.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number
            ? v.GetDouble() : null;

    private static double Since(long timestamp) => Stopwatch.GetElapsedTime(timestamp).TotalSeconds;

    private static Exception Inner(Exception ex) => ex.InnerException is { } inner && ex is WebSocketException ? inner : ex;

    // The address as messages and the log show it.
    private static string Shown(string address) => address;

    public void Dispose()
    {
        try
        {
            if (_socket.State == WebSocketState.Open)
            {
                using var quick = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "done", quick.Token).Wait(1000);
            }
        }
        catch (Exception) { /* closing anyway */ }
        _closing.Cancel();
        try { _reading.Wait(1000); } catch (Exception) { /* closed */ }
        _socket.Dispose();
        _closing.Dispose();
    }
}
