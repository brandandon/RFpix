// SoundTiming.cs - where the sound processing's time goes, for the log when it falls behind.
//
// KA9SQQ's laptop fell up to 25 s behind while analog pictures arrived (Dec 31, 2026), and the log couldn't say
// what was using the time. So each part of the work on a chunk of sound is timed, over the last 15 to 30 seconds,
// and RFpix's share of the whole processor is noted beside it: work that takes long while RFpix uses little of the
// processor means the computer was busy with something else.
//
// Used on the sound processing's own thread only (AudioPump), so nothing here is locked.

using System.Diagnostics;

namespace RFpix.Audio;

public sealed class SoundTiming
{
    /// <summary>The parts of the work on a chunk of sound. What's in none of them is "everything else".</summary>
    public enum Part { Waterfall, Analog, HamDrm, RfFm, RfHybrid, OtherKinds, Recording }

    // As written in the log, in Part's order.
    private static readonly string[] Names =
        { "waterfall", "analog SSTV", "HamDRM", "RF-FM+", "RF-Hybrid", "checking for other kinds", "recording" };

    private const int StretchSeconds = 15;
    private const int StoppedSeconds = 2;   // no sound for this long: it had stopped, and what's before is forgotten

    private sealed class Stretch
    {
        public readonly long[] Ticks = new long[Names.Length];
        public long Start, Busy;
        public double Sound;              // seconds of it
        public TimeSpan? Processor;       // RFpix's processor time as it started
    }

    private Stretch? _now, _before;
    private long _lastDone;

    // (The clock and the processor time can be set, for tests.)
    internal Func<long> Clock { get; init; } = Stopwatch.GetTimestamp;
    internal long TicksPerSecond { get; init; } = Stopwatch.Frequency;
    internal Func<TimeSpan?> ProcessorTime { get; init; } = RFpixProcessorTime;
    internal int Processors { get; init; } = Environment.ProcessorCount;

    /// <summary>The time now, to give to <see cref="Lap"/>.</summary>
    public long Now() => Clock();

    /// <summary>Work on a chunk starts; returns the time, to give to <see cref="Done"/>.</summary>
    public long Begin()
    {
        long t = Clock();
        if (_now is null || t - _lastDone > StoppedSeconds * TicksPerSecond) { _before = null; _now = Started(t); }
        else if (t - _now.Start >= StretchSeconds * TicksPerSecond) { _before = _now; _now = Started(t); }
        return t;
    }

    /// <summary>The time since <paramref name="since"/> went on <paramref name="part"/>; returns the time now.</summary>
    public long Lap(Part part, long since)
    {
        long t = Clock();
        if (_now is not null) _now.Ticks[(int)part] += t - since;
        return t;
    }

    /// <summary>Work on the chunk begun at <paramref name="began"/> is done.</summary>
    public void Done(long began, int count, int sampleRate)
    {
        long t = Clock();
        _lastDone = t;
        if (_now is null || sampleRate <= 0) return;
        _now.Busy += t - began;
        _now.Sound += count / (double)sampleRate;
    }

    /// <summary>The last stretch in words, the slowest part first; null if there's nothing to say yet.</summary>
    public string? Summary()
    {
        if (_now is null) return null;
        var first = _before ?? _now;
        double second = TicksPerSecond;
        double span = (Clock() - first.Start) / second;
        double busy = ((_before?.Busy ?? 0) + _now.Busy) / second;
        double sound = (_before?.Sound ?? 0) + _now.Sound;
        if (span <= 0 || sound <= 0) return null;

        var parts = Enumerable.Range(0, Names.Length)
            .Select(i => (Name: Names[i], Seconds: ((_before?.Ticks[i] ?? 0) + _now.Ticks[i]) / second))
            .ToList();
        parts.Add(("everything else", busy - parts.Sum(p => p.Seconds)));
        string list = string.Join(", ", parts.Where(p => p.Seconds >= 0.05).OrderByDescending(p => p.Seconds)
                                             .Select(p => $"{p.Name} {p.Seconds:0.0} s"));

        string text = $"Where the time went: in the last {span:0} s, {busy:0.0} s of work on {sound:0.0} s of sound ({list}).";
        if (first.Processor is { } then && ProcessorTime() is { } now && Processors > 0)
            text += $" RFpix used {100 * (now - then).TotalSeconds / (span * Processors):0}% of the computer's processor.";
        return text;
    }

    private Stretch Started(long t) => new() { Start = t, Processor = ProcessorTime() };

    private static TimeSpan? RFpixProcessorTime()
    {
        try
        {
            using var rfpix = Process.GetCurrentProcess();
            return rfpix.TotalProcessorTime;
        }
        catch (Exception) { return null; }   // some system that won't say: left out of the log
    }
}
