// HybridLiveReceiver.cs - listens for RF-Hybrid pictures in the radio's sound as it comes in, beside the
// HamDRM, RFpix FM and analog receivers.
//
// It does what HybridPicture.Receive does for a whole recording, as the sound arrives:
//   - the sound goes into a store of the last 20 seconds or so more than the longest speed (DD60W, 2:00);
//   - every 2 seconds, while nothing is arriving, a quick look over the last 8 seconds for the hybrid's
//     symbols (the guard at the start of each symbol repeats its end: the match comes round every symbol);
//     when it's there, HybridPicture.Find says which speed it is and where it started;
//   - if Find can't tell from those 8 seconds (a weak signal), a longer look: Find over the last 40 seconds,
//     whose pilots show the speed and the start several dB further down (no more often than every 6 seconds);
//   - while it arrives, the picture is decoded from what has come so far, every few seconds once about a
//     quarter is in: every part of the picture is spread over the whole transmission, so a grainy whole
//     picture shows early and sharpens as more arrives;
//   - when the transmission's time is up, the last decode gives the finished picture.
// Decoding takes a few seconds, so it runs away from the sound's thread, one decode at a time.
// It needs 48 kHz sound, as RFpix's sound devices give.

namespace RFpix.Hybrid;

/// <summary>An RF-Hybrid transmission being received.</summary>
/// <param name="Mode">Its speed.</param>
/// <param name="Share">How much of it has arrived (0 to 1).</param>
/// <param name="Latest">The latest decode, if there has been one that came through.</param>
public sealed record HybridHeard(HybridMode Mode, double Share, HybridReception? Latest);

public sealed class HybridLiveReceiver
{
    public const int Rate = HybridPicture.Rate;
    private const int LookEvery = 2 * Rate, LookBack = 8 * Rate;
    private const int LongLookEvery = 6 * Rate;
    private const int MostLate = 10 * Rate;                    // the most its end is waited for beyond its usual time
    private const int Margin = Rate / 2;                       // sound kept either side of a transmission
    private const int PartWayGrace = 5 * Rate;                 // a part-way decode's time to end, once all has arrived

    private readonly object _lock = new();
    // The longest speed plus 20 s (the look back and the margins). Was a fixed 100 s, shorter than DD60W (0.9.0).
    private float[] _sound = new float[HybridMode.Speeds.Max(HybridPicture.Length) + 20 * Rate];
    private long _soundStart;                                 // the sample number of _sound[0]
    private int _soundCount;
    private long End => _soundStart + _soundCount;
    private long _nextLook = LookBack;
    private long _nextLongLook;
    private long _lastEnd = long.MinValue / 2;              // where the last transmission ended

    // The transmission being received.
    private HybridMode? _mode;
    private long _start, _length;
    private long _late;                                      // sound gained at jumps in its timing: it ends this much later
    private double _nextDecodeShare;
    private bool _decoding, _finishing;
    private HybridReception? _latest;
    private Task _work = Task.CompletedTask;
    // Stops the search or decode that's running, when it's given up on (Dec 27, 2026: it was only ignored, and went on
    // using the processor beside the next one).
    private CancellationTokenSource _cancel = new();

    // The safety net (Dan, Dec 20, 2026: on the air, pictures sent minutes apart weren't found, though the sound was
    // fine, until RFpix was restarted). Each search or decode has a number; one that runs past StuckSeconds is given
    // up on (logged), and its result, if it ever comes, is ignored, so the receiver keeps looking. A picture's last decode
    // has longer (LastDecodeStuckSeconds).
    private int _job;                                         // the number of the search or decode running
    private long _busySince;                                  // when it started (Environment.TickCount64)
    // For the log: searches that saw something like RF-Hybrid but couldn't find its start, since the last note.
    private int _unfound;
    private double _unfoundLongest;
    private long _unfoundSince;

    /// <summary>A transmission was found: its speed (on a worker thread or the audio thread).</summary>
    public event Action<HybridMode>? Started;

    /// <summary>A decode from what has arrived so far came through: the picture so far and how much has
    /// arrived (0 to 1).</summary>
    public event Action<HybridReception, double>? Progress;

    /// <summary>The transmission is over: the final decode (its Picture is null if the digital part never
    /// came through).</summary>
    public event Action<HybridMode, HybridReception?>? Finished;

    /// <summary>A line for the log, about how the search and decodes are going (Dec 20, 2026): how long after its
    /// start a transmission was found and how long the search took, searches that run long, something like RF-Hybrid
    /// heard whose start couldn't be found, and a search or decode given up on.</summary>
    public event Action<string>? Note;

    /// <summary>How long a search or decode may run before it's given up on and the receiver looks afresh.</summary>
    public double StuckSeconds { get; init; } = 60;

    /// <summary>The same for a picture's last decode, which is the longest and isn't tried twice: on a slow computer a
    /// long picture's takes more than a minute (Dec 28, 2026, a tester's i5 M 540: given up at 60 s and started again
    /// three times, by when the sound store had dropped the start of the picture).</summary>
    public double LastDecodeStuckSeconds { get; init; } = 300;

    /// <summary>How far back the longer look goes, in seconds, when the quick look sees something but the last 8 seconds
    /// can't say which speed it is or where it started (0: no longer look). Benched Dec 11, 2026 (white noise through a
    /// radio's 250-2850 Hz filter, no fading): over 8 seconds DD20W was found at -6 dB but not -7, and DD60W at -7 but
    /// not -8, though both decode further down (DD20W every time at -7, DD60W at -8); over 40 seconds DD20W was
    /// found at -7 and -8, and DD60W at -8 and -9. On noise alone the quick look almost never passes, so the longer
    /// look runs only while something like RF-Hybrid is there.</summary>
    public int LongLookSeconds { get; init; } = 40;

    /// <summary>Decode on the calling thread (tests), not on a worker.</summary>
    public bool Inline { get; init; }

    /// <summary>The transmission arriving, if any.</summary>
    public HybridHeard? Heard
    {
        get
        {
            lock (_lock)
                return _mode is null ? null : new HybridHeard(_mode, Math.Clamp((End - _start) / (double)_length, 0, 1), _latest);
        }
    }

    /// <summary>Why the signal can't be received, if it can't.</summary>
    public string? Problem { get; private set; }

    public void AddSamples(float[] samples, int count, int sampleRate)
    {
        lock (_lock)
        {
            if (sampleRate != Rate)
            {
                Problem = $"RF-Hybrid needs 48000 Hz sound (this is {sampleRate} Hz).";
                return;
            }
            Problem = null;
            MakeRoom(count);
            Array.Copy(samples, 0, _sound, _soundCount, count);
            _soundCount += count;
        }
        Step(atEnd: false);
    }

    /// <summary>The sound has ended (a recording finished): finish whatever is arriving.</summary>
    public void EndOfAudio()
    {
        Step(atEnd: true);      // (a part-way decode that's still running is stopped, and the last one started)
        if (!WaitForWork()) return;
        // A search that was running when the sound ended has had its turn: one more step for what it found. (Dec 29,
        // 2026: the last step was only tried at once, so a recording could end with its picture unfinished and unsaved.)
        Step(atEnd: true);
        WaitForWork();
    }

    // Waits for the search or decode running, and any that it starts. Not for ever: one that's stuck is given up on, as
    // in Step (this is the sound's own thread), and then this is false.
    private bool WaitForWork()
    {
        while (true)
        {
            var work = _work;
            double limit;
            lock (_lock) limit = Limit;
            if (!work.Wait(TimeSpan.FromSeconds(limit)))
            {
                HybridMode? unfinished;
                HybridReception? best;
                lock (_lock)
                {
                    (unfinished, best) = Drop();
                    _mode = null; _latest = null;
                }
                Note?.Invoke($"RF-Hybrid: a search or decode was still running {limit:0} s after the sound ended; given up on.");
                if (unfinished is not null) Finished?.Invoke(unfinished, best);
                return false;
            }
            lock (_lock) if (!_decoding && _work == work) return true;
        }
    }

    /// <summary>Forget everything (switching between the radio and a recording).</summary>
    public void Reset()
    {
        // A search or part-way decode isn't wanted any more: stopped. A picture's last decode is waited for, but not one
        // that's stuck: it's given up on below.
        lock (_lock) if (!(_decoding && _finishing)) GiveUp();
        _work.Wait(TimeSpan.FromSeconds(Inline ? 0 : 5));
        lock (_lock)
        {
            _soundStart = 0; _soundCount = 0; _nextLook = LookBack; _nextLongLook = 0; _lastEnd = long.MinValue / 2;
            _mode = null; _latest = null; _decoding = _finishing = false;
            GiveUp(); _unfound = 0; _unfoundLongest = 0;
        }
    }

    // (Called inside the lock.) How long what's running may take.
    private double Limit => _finishing ? LastDecodeStuckSeconds : StuckSeconds;

    // (Called inside the lock.) The transmission being received is over: the receiver looks for the next.
    private void Over()
    {
        _lastEnd = _start + _length + _late;
        _nextLook = End + LookEvery;
        _mode = null;
        _latest = null;
        _finishing = false;
    }

    // (Called inside the lock.) What's running has taken too long, and is given up on. A picture's last decode isn't tried
    // again (the sound store has moved on past the picture's start by then): the picture is finished with the latest
    // decode that came through, and returned here for Finished to be told.
    private (HybridMode? Unfinished, HybridReception? Best) Drop()
    {
        (HybridMode?, HybridReception?) last = (null, null);
        if (_finishing) { last = (_mode, _latest); Over(); }
        GiveUp();
        _decoding = false;
        return last;
    }

    // (Called inside the lock.) The running search or decode is stopped, and its result, if it still comes, ignored.
    private void GiveUp()
    {
        _job++;
        _cancel.Cancel();
        _cancel = new CancellationTokenSource();
    }

    private void MakeRoom(int count)
    {
        if (_soundCount + count <= _sound.Length) return;
        // Keep the transmission being received (from its start), or else the longer look's worth.
        long keepFrom = _mode is not null ? _start - Margin : End - Math.Max(LookBack, LongLookSeconds * (long)Rate);
        int drop = (int)Math.Clamp(keepFrom - _soundStart, 0, _soundCount);
        if (_soundCount - drop + count > _sound.Length) drop = _soundCount + count - _sound.Length;
        Array.Copy(_sound, drop, _sound, 0, _soundCount - drop);
        _soundStart += drop;
        _soundCount -= drop;
    }

    private float[] Copy(long from, long to)
    {
        // (From beyond the end: a recording that stopped partway through a picture, whose time would end later.)
        from = Math.Clamp(from, _soundStart, End);
        to = Math.Clamp(to, from, End);
        var a = new float[to - from];
        Array.Copy(_sound, from - _soundStart, a, 0, a.Length);
        return a;
    }

    private void Step(bool atEnd)
    {
        Action? job = null;
        string? note = null;
        HybridMode? unfinished = null;                 // a picture whose last decode is given up on
        HybridReception? best = null;
        lock (_lock)
        {
            if (_decoding && !Inline && (Environment.TickCount64 - _busySince) / 1000.0 > Limit)
            {
                string what = _mode is null ? "search" : _finishing ? "picture's last decode" : "decode";
                note = $"RF-Hybrid: a {what} has taken over {Limit:0} s; given up on, looking afresh.";
                (unfinished, best) = Drop();
            }
            else if (_decoding && !_finishing && _mode is not null
                     && (atEnd || End >= _start + _length + _late + Margin + PartWayGrace))
            {
                // All that's coming is here and a part-way decode is still running (a slow computer): the last decode
                // gets the sound now, before the store drops the start of it.
                note = $"RF-Hybrid {_mode.Name}: {(atEnd ? "the sound has ended" : "all of it has arrived")}; the part-way decode still running is stopped for the last one.";
                GiveUp();
                _decoding = false;
            }
        }
        if (note is not null) Note?.Invoke(note);
        if (unfinished is not null) Finished?.Invoke(unfinished, best);
        lock (_lock)
        {
            if (_decoding) return;                     // one decode at a time; the next step looks again
            if (_mode is null)
            {
                if (End < _nextLook && !atEnd) return;
                _nextLook = End + LookEvery;
                var look = Copy(Math.Max(End - LookBack, _lastEnd), End);   // never the last transmission again
                long lookStart = End - look.Length;
                if (look.Length < Rate || !LooksLikeHybrid(look)) return;
                // The longer look's sound too, if it's due and there's more of it.
                float[]? longer = null;
                long longerStart = 0;
                if (LongLookSeconds * Rate > LookBack && End >= _nextLongLook)
                {
                    longer = Copy(Math.Max(End - LongLookSeconds * (long)Rate, _lastEnd), End);
                    longerStart = End - longer.Length;
                    if (longer.Length <= look.Length) longer = null;
                }
                _decoding = true;
                _busySince = Environment.TickCount64;
                int number = ++_job;
                var cancel = _cancel.Token;
                job = () => Look(number, look, lookStart, longer, longerStart, atEnd, cancel);
            }
            else
            {
                double share = (End - _start) / (double)_length;
                bool over = End >= _start + _length + _late + Margin || atEnd;
                if (!over && share < _nextDecodeShare) return;
                _decoding = true;
                _busySince = Environment.TickCount64;
                _finishing = over;
                _nextDecodeShare = share + DecodeEvery;
                var mode = _mode;
                long from = _start - Margin;
                var audio = Copy(from, Math.Min(End, _start + _length + _late + Margin));
                int number = ++_job;
                var cancel = _cancel.Token;
                job = () => Decode(number, mode, audio, over, cancel);
            }
        }
        Run(job);
    }

    private void Run(Action job)
    {
        if (Inline) Guarded(job);
        else _work = Task.Run(() => Guarded(job));
    }

    // An error in a search or decode is noted in the log and forgotten, so it can't stop the receiving (or, waited for
    // later, switching to another kind of picture): code review, Dec 23, 2026.
    private void Guarded(Action job)
    {
        try { job(); }
        catch (OperationCanceledException) { }          // given up on (GiveUp): nothing to say
        catch (Exception ex)
        {
            lock (_lock)
            {
                if (Environment.TickCount64 - _errorNotedAt < 30_000) return;   // the next look may well meet it again
                _errorNotedAt = Environment.TickCount64;
            }
            Note?.Invoke($"RF-Hybrid: a search went wrong: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private long _errorNotedAt = long.MinValue / 2;

    /// <summary>The search (tests put one that fails or hangs in its place).</summary>
    internal Func<float[], CancellationToken, (HybridMode Mode, double Start)?> Finder { get; init; } =
        (sound, cancel) => HybridPicture.Find(sound, null, cancel);

    /// <summary>How much more must arrive before the picture is decoded again (a share of the transmission).</summary>
    public double DecodeEvery { get; init; } = 0.12;

    /// <summary>The decode (tests put one that's slow or hangs in its place).</summary>
    internal Func<float[], HybridMode, CancellationToken, HybridReception> Decoder { get; init; } =
        (sound, mode, cancel) => HybridPicture.Receive(sound, mode, cancel);

    /// <summary>The share of the transmission that must have arrived before the first try at a picture.</summary>
    public double FirstDecodeAt { get; init; } = 0.25;

    private void Look(int number, float[] look, long lookStart, float[]? longer, long longerStart, bool atEnd,
                      CancellationToken cancel)
    {
        HybridMode? started = null;
        var notes = new List<string>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var found = Finder(look, cancel);
            double quick = clock.Elapsed.TotalSeconds, slow = 0;
            if (found is null && longer is not null)
            {
                found = Finder(longer, cancel);
                slow = clock.Elapsed.TotalSeconds - quick;
                lookStart = longerStart;
                lock (_lock) if (number == _job) _nextLongLook = End + LongLookEvery;   // from when it finished: it takes a few seconds
            }
            double took = clock.Elapsed.TotalSeconds;
            lock (_lock)
            {
                if (number != _job) return;              // given up on (Step): a newer search is running
                if (found is { } f)
                {
                    _mode = f.Mode;
                    _start = lookStart + (long)Math.Round(f.Start);
                    _length = HybridPicture.Length(f.Mode);
                    _nextDecodeShare = FirstDecodeAt;
                    _latest = null;
                    _late = 0;
                    started = f.Mode;
                    notes.Add($"RF-Hybrid {f.Mode.Name}: found {(End - _start) / (double)Rate:0} s after it started (the search took {took:0.0} s"
                              + (slow > 0 ? $", {LongLookSeconds} s back" : "") + ").");
                    if (_unfound > 0) notes.Add(UnfoundNote());
                }
                else
                {
                    // On a slow computer the next search waits as long as this one took, so searching leaves at least
                    // half the time for everything else (the sound above all).
                    if (!Inline) _nextLook = Math.Max(_nextLook, End + (long)(took * Rate));
                    // Something like RF-Hybrid, but no start found: noted at most every 30 s.
                    if (_unfound++ == 0) _unfoundSince = Environment.TickCount64;
                    _unfoundLongest = Math.Max(_unfoundLongest, took);
                    if ((Environment.TickCount64 - _unfoundSince) / 1000.0 >= 30) notes.Add(UnfoundNote());
                }
                if (quick > 6 || slow > 20) notes.Add($"RF-Hybrid: a slow search ({quick:0.0} s over {look.Length / (double)Rate:0} s of sound"
                                                      + (slow > 0 ? $", {slow:0.0} s over {LongLookSeconds} s" : "") + "): is the computer busy?");
            }
        }
        finally { lock (_lock) if (number == _job) _decoding = false; }
        foreach (var note in notes) Note?.Invoke(note);
        if (started is not null)
        {
            Started?.Invoke(started);
            Step(atEnd);
        }
    }

    // (Called inside the lock.) The searches since the last note that saw something like RF-Hybrid but found no start.
    private string UnfoundNote()
    {
        var note = $"RF-Hybrid: something like it heard {_unfound} time(s) in the last {(Environment.TickCount64 - _unfoundSince) / 1000.0:0} s, "
                   + $"but its start couldn't be found (the longest search took {_unfoundLongest:0.0} s).";
        _unfound = 0;
        _unfoundLongest = 0;
        return note;
    }

    private void Decode(int number, HybridMode mode, float[] audio, bool final, CancellationToken cancel)
    {
        HybridReception? r = null;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        string? failed = null;
        try { r = Decoder(audio, mode, cancel); }
        catch (Exception ex) { r = null; failed = ex.Message; }
        double took = clock.Elapsed.TotalSeconds;
        double share;
        lock (_lock)
        {
            if (number != _job) return;                  // given up on (Step): a newer decode is running
            share = Math.Clamp((End - _start) / (double)_length, 0, 1);
            if (r?.Picture is not null) { _latest = r; _late = (long)Math.Clamp(r.LateBy, 0, MostLate); }
            if (final)
            {
                r = r?.Picture is not null ? r : _latest;
                Over();
            }
            _decoding = false;
        }
        if (failed is not null) Note?.Invoke($"RF-Hybrid {mode.Name}: a decode failed: {failed}");
        if (final) Note?.Invoke($"RF-Hybrid {mode.Name}: the last decode took {took:0.0} s.");
        if (final) Finished?.Invoke(mode, r);
        else if (r?.Picture is not null) Progress?.Invoke(r, share);
    }

    /// <summary>A quick look: does the guard's match come round every hybrid symbol, clearly above the rest?
    /// Matched as complex sound (the sound with its quarter-turn partner), so the match shows however the radios are
    /// tuned (matched as plain sound, it turns with the tuning, and a part-tone off, it faded to nothing or turned
    /// negative and was missed: seen Nov 29, 2026, an IC-9700 heard on an FT-991A); and with what's the same at every
    /// timing taken off (a steady tone, such as a birdie, matches itself anywhere).</summary>
    private static bool LooksLikeHybrid(float[] audio)
    {
        var shape = HybridShape.Normal;
        int n = shape.FftSize, g = shape.Guard, period = n + g;
        if (audio.Length < 4 * period + n) return false;
        var (xr, xi) = HybridPicture.Analytic(audio);
        var fr = new double[period];
        var fi = new double[period];
        double sr = 0, si = 0;
        int count = audio.Length - n;
        for (int i = 0; i < count; i++)
        {
            sr += xr[i] * xr[i + n] + xi[i] * xi[i + n];
            si += xi[i] * xr[i + n] - xr[i] * xi[i + n];
            if (i >= g)
            {
                int o = i - g;
                sr -= xr[o] * xr[o + n] + xi[o] * xi[o + n];
                si -= xi[o] * xr[o + n] - xr[o] * xi[o + n];
            }
            if (i >= g - 1) { int t = (i - g + 1) % period; fr[t] += sr; fi[t] += si; }
        }
        double mr = fr.Average(), mi = fi.Average();
        var mag = new double[period];
        for (int t = 0; t < period; t++) mag[t] = Math.Sqrt((fr[t] - mr) * (fr[t] - mr) + (fi[t] - mi) * (fi[t] - mi));
        return mag.Max() > LookThreshold * mag.Average();
    }

    /// <summary>How far the folded match's peak must stand above its average for a closer look.</summary>
    public static double LookThreshold { get; set; } = 3;
}
