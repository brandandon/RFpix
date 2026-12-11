// TuneTests.cs - the Send tab's Tune button: a steady 750 Hz tone (Dan, Dec 11, 2026).

using RFpix.Send;
using Xunit;

namespace RFpix.Tests;

public class TuneTests
{
    [Fact]
    public void Tune_is_a_steady_750_Hz_tone_at_the_CW_level_with_soft_ends_and_a_30_second_limit()
    {
        Assert.Equal(TimeSpan.FromSeconds(30), MorseCode.TuneLimit);
        var tone = MorseCode.Tune(TimeSpan.FromSeconds(2));
        Assert.Equal(96000, tone.Length);
        Assert.Equal(0, tone[0], 6);                                       // starts from silence (no click)
        Assert.True(Math.Abs(tone[^1]) < 0.01);                            // and ends there
        Assert.InRange(tone.Max(), MorseCode.Amplitude * 0.99, MorseCode.Amplitude * 1.0001);
        // The same level as the CW: RMS of a sine at that amplitude.
        double rms = Math.Sqrt(tone.Skip(4800).Take(48000).Average(v => (double)v * v));
        Assert.InRange(rms, MorseCode.Amplitude / Math.Sqrt(2) * 0.99, MorseCode.Amplitude / Math.Sqrt(2) * 1.01);
        // 750 Hz: 750 upward zero crossings in one second.
        int ups = 0;
        for (int i = 48001; i < 96000 - 4800; i++) if (tone[i - 1] < 0 && tone[i] >= 0) ups++;
        Assert.InRange(ups, 674, 676);   // 0.9 s of the middle
    }
}
