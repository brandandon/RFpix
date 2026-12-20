using RFpix.Dsp;
using Xunit;

namespace RFpix.Tests;

// Sound at 44 100 Hz (KF5KWO's SignaLink, Dec 19, 2026) or any other rate, converted to the 48 000 the receivers use.
public class RateConverterTests
{
    private static float[] Tone(double hz, int rate, double seconds, double amplitude = 0.5) =>
        Enumerable.Range(0, (int)(rate * seconds)).Select(i => (float)(amplitude * Math.Sin(2 * Math.PI * hz * i / rate))).ToArray();

    // The tone's amplitude and its phase at sample 0, measured over the middle of the sound at 48 kHz.
    private static (double Amplitude, double Phase) Measure(float[] s, int count, double hz)
    {
        int from = count / 4, to = 3 * count / 4;
        double re = 0, im = 0;
        for (int i = from; i < to; i++)
        {
            double a = 2 * Math.PI * hz * i / RateConverter.OutputRate;
            re += s[i] * Math.Cos(a); im += s[i] * Math.Sin(a);
        }
        return (2 * Math.Sqrt(re * re + im * im) / (to - from), Math.Atan2(re, im));
    }

    private static float[] ConvertAll(float[] input, int rate, int chunk)
    {
        var rc = new RateConverter();
        var all = new List<float>();
        for (int i = 0; i < input.Length; i += chunk)
        {
            int n = Math.Min(chunk, input.Length - i);
            var (s, c) = rc.Convert(input[i..(i + n)], n, rate);
            all.AddRange(s.Take(c));
        }
        return all.ToArray();
    }

    [Theory]
    [InlineData(44100, 300)]
    [InlineData(44100, 1900)]
    [InlineData(44100, 2900)]
    [InlineData(96000, 1200)]
    [InlineData(22050, 2300)]
    [InlineData(8000, 1500)]
    public void A_tone_keeps_its_frequency_level_and_timing(int rate, double hz)
    {
        var output = ConvertAll(Tone(hz, rate, 2), rate, 441);
        // All of it, less the last 24 input samples (waiting for the samples after them).
        Assert.InRange(output.Length, 2 * RateConverter.OutputRate - 25 * RateConverter.OutputRate / rate, 2 * RateConverter.OutputRate);
        var (amplitude, phase) = Measure(output, output.Length, hz);
        Assert.InRange(amplitude, 0.499, 0.501);     // within 0.02 dB
        Assert.InRange(phase, -0.02, 0.02);          // no delay: sample 0 is still sample 0
    }

    [Fact]
    public void The_chunk_sizes_change_nothing()
    {
        var input = Tone(1700, 44100, 1);
        var a = ConvertAll(input, 44100, 441);
        var b = ConvertAll(input, 44100, 1000);
        var c = ConvertAll(input, 44100, 17);
        int n = Math.Min(a.Length, Math.Min(b.Length, c.Length));
        for (int i = 0; i < n; i++)
        {
            Assert.Equal(a[i], b[i], 5);
            Assert.Equal(a[i], c[i], 5);
        }
    }

    [Fact]
    public void Going_down_in_rate_filters_out_what_48000_cannot_hold()
    {
        var output = ConvertAll(Tone(30000, 96000, 1), 96000, 960);
        var (amplitude, _) = Measure(output, output.Length, 18000);   // where 30 kHz would fold back to
        Assert.True(amplitude < 0.5 * 0.001, $"{amplitude}");          // more than 60 dB down
    }
}
