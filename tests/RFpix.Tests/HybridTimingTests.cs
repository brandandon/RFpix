// HybridTimingTests.cs - RF-Hybrid when the sound's timing jumps (src/RFpix/Hybrid/HybridTiming.cs; 0.9.5): sound that
// comes through a computer can lose or repeat a few milliseconds, as a web receiver's stream does when it stutters.
// Measured over every speed, path and strength on RFpix-Fast's bench (Bench/JumpBenchTests.cs there).

using RFpix.Hybrid;
using RFpix.Imaging;
using RFpix.Tests.Bench;
using Xunit;

namespace RFpix.Tests;

public class HybridTimingTests
{
    private const int R = 48000;
    private static readonly HybridMode Mode = HybridMode.Quick;
    private static readonly DecodedPicture Sent =
        RFpix.Analog.SstvEncoder.Fit(HfPictureBench.Pictures().First(p => p.Name == "astronaut").Picture, Mode.Width, Mode.Height);

    /// <summary>A DD20 picture as heard, before any jumps.</summary>
    private static float[] Heard(double snrDb, int seed, HfCondition? path = null) =>
        HfPictureBench.Heard(HybridPicture.Transmit(Sent, Mode, "N0CALL", "jumps"), path ?? HfCondition.NoiseOnly, snrDb, seed);

    /// <summary>The sound with a jump every so many seconds: lost and repeated by turns, or silence put in.</summary>
    private static float[] Jumps(float[] x, double everySeconds, int samples, bool silence = false)
    {
        var o = new List<float>(x.Length);
        double next = everySeconds * R;
        bool lost = true;
        for (int i = 0; i < x.Length; i++)
        {
            if (i >= next)
            {
                if (silence) o.AddRange(new float[samples]);
                else i += lost ? samples : -samples;
                lost = !lost;
                next = i + samples + everySeconds * R;
                if (i >= x.Length) break;
            }
            o.Add(x[i]);
        }
        return o.ToArray();
    }

    private static double Quality(HybridReception r) => r.Picture is null ? 0 : PictureQuality.Psnr(Sent, r.Picture);

    [Theory]
    [InlineData(3.7, 240, false)]    // 5 ms, lost or repeated
    [InlineData(4.3, 960, false)]    // 20 ms
    [InlineData(4.1, 4800, true)]    // 100 ms of silence put in
    [InlineData(9, 1216, false)]     // exactly one symbol: the timing looks unchanged, but every symbol after is another
    public void A_picture_comes_through_jumps_nearly_as_well_as_without_them(double everySeconds, int samples, bool silence)
    {
        var whole = Heard(12, seed: 3);
        double without = Quality(HybridPicture.Receive(whole, Mode));
        double with = Quality(HybridPicture.Receive(Jumps(whole, everySeconds, samples, silence), Mode));
        Assert.True(without > 24, $"Without jumps: {without:0.0} dB");
        Assert.True(with > without - 2, $"With jumps {with:0.0} dB, without {without:0.0} dB");
    }

    [Fact]
    public void Sound_without_jumps_is_read_in_one_line()
    {
        Assert.Equal(1, HybridPicture.CountPieces(Heard(12, seed: 4)));
        Assert.Equal(1, HybridPicture.CountPieces(Heard(0, seed: 4)));
        Assert.Equal(0, HybridPicture.Receive(Heard(12, seed: 4), Mode).LateBy);
    }

    [Fact]
    public void Silence_put_in_makes_the_picture_end_later()
    {
        var r = HybridPicture.Receive(Jumps(Heard(12, seed: 5), 5, 4800, silence: true), Mode);
        Assert.InRange(r.LateBy, 2 * 4800 - 200, 5 * 4800 + 200);   // three or four of them in a DD20 picture
    }

    [Fact]
    public void Which_speed_it_is_is_told_from_8_seconds_with_jumps()
    {
        var look = Jumps(Heard(10, seed: 6), 2.6, 960).AsSpan(6 * R, 8 * R).ToArray();
        Assert.Equal(Mode, HybridPicture.Find(look)?.Mode);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void A_signal_too_weak_to_read_is_only_not_read(int seed)
    {
        // The first bench run stopped here: refining moved the first piece to before the sound began.
        foreach (var path in new[] { HfCondition.Moderate, HfCondition.Poor, HfCondition.Flutter })
        {
            var r = HybridPicture.Receive(Heard(-8, seed + 100, path), Mode);
            Assert.True(double.IsFinite(r.OffsetHz));
        }
    }

    [Fact]
    public void Live_a_picture_comes_through_a_stuttering_stream()
    {
        var sound = HybridPicture.Transmit(Sent, Mode, "N0CALL", "stream");
        var all = new float[sound.Length + 16 * R];
        Array.Copy(sound, 0, all, 5 * R, sound.Length);
        all = Jumps(TestAudio.AddNoise(all, 12, 7), 4, 4800, silence: true);

        var receiver = new HybridLiveReceiver { Inline = true };
        HybridReception? got = null;
        receiver.Finished += (_, r) => got = r;
        var block = new float[4800];
        for (int i = 0; i + block.Length <= all.Length; i += block.Length)
        {
            Array.Copy(all, i, block, 0, block.Length);
            receiver.AddSamples(block, block.Length, R);
        }
        receiver.EndOfAudio();
        Assert.NotNull(got?.Picture);
        Assert.Equal("N0CALL", got!.Callsign);
        Assert.True(Quality(got) > 20, $"{Quality(got):0.0} dB");
    }
}
