using RFpix.Audio;
using Xunit;

namespace RFpix.Tests;

/// <summary>Where the sound processing's time went, as the log says it when the processing falls behind
/// (Dan, Dec 31, 2026).</summary>
public class SoundTimingTests
{
    private long _time;                                   // in thousandths of a second
    private TimeSpan _processor;

    private SoundTiming Timing() => new()
    {
        Clock = () => _time,
        TicksPerSecond = 1000,
        ProcessorTime = () => _processor,
        Processors = 4,
    };

    // One chunk of sound: `milliseconds` of sound, taking `analog` of them on the analog receiver.
    private void Chunk(SoundTiming timing, int milliseconds, int analog)
    {
        long began = timing.Begin();
        _time += analog;
        timing.Lap(SoundTiming.Part.Analog, began);
        timing.Done(began, 48 * milliseconds, 48000);
    }

    [Fact]
    public void Says_what_took_the_time_slowest_first_and_how_much_of_the_processor_RFpix_used()
    {
        var timing = Timing();
        Assert.Null(timing.Summary());

        long began = timing.Begin();
        long at = timing.Now();
        _time = 100;
        at = timing.Lap(SoundTiming.Part.Waterfall, at);
        _time = 900;
        timing.Lap(SoundTiming.Part.Analog, at);
        _time = 1000;
        timing.Done(began, 24000, 48000);
        _processor = TimeSpan.FromSeconds(2);              // 2 s of processor time in 1 s, on 4 processors

        Assert.Equal("Where the time went: in the last 1 s, 1.0 s of work on 0.5 s of sound " +
                     "(analog SSTV 0.8 s, waterfall 0.1 s, everything else 0.1 s). " +
                     "RFpix used 50% of the computer's processor.", timing.Summary());
    }

    [Fact]
    public void Covers_the_last_15_to_30_seconds_and_forgets_when_the_sound_stops()
    {
        var timing = Timing();
        for (int i = 0; i < 400; i++) Chunk(timing, 100, 100);          // 40 s, without a break
        Assert.Contains("in the last 25 s, 25.0 s of work on 25.0 s of sound", timing.Summary());

        _time += 10_000;                                                // listening stopped for 10 s
        Chunk(timing, 1000, 500);
        Assert.Contains("in the last 1 s, 0.5 s of work on 1.0 s of sound", timing.Summary());
    }
}
