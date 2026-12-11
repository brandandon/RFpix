// HybridToneNoiseTests.cs - RF-Hybrid's receiver measuring the noise tone by tone, when it's clearly uneven
// (Dan, Dec 11, 2026; benched in RFpix-Fast).

using RFpix.Analog;
using RFpix.Hybrid;
using RFpix.Tests.Bench;
using Xunit;

namespace RFpix.Tests;

// It reads HybridPicture.LastUnevenness, which any RF-Hybrid reception sets: so it runs with no other test alongside.
[CollectionDefinition("RF-Hybrid unevenness, on its own", DisableParallelization = true)]
public class HybridUnevennessCollection { }

[Collection("RF-Hybrid unevenness, on its own")]
public class HybridToneNoiseTests
{
    [Fact]
    public void Noise_by_tone_is_on_and_used_only_when_the_noise_is_clearly_uneven()
    {
        Assert.True(HybridPicture.ToneNoise);
        var mode = HybridMode.Quick;
        var sent = SstvEncoder.Fit(HfPictureBench.Pictures()[0].Picture, mode.Width, mode.Height);
        var sound = HybridPicture.Transmit(sent, mode);
        var heard = HfPictureBench.Heard(sound, HfCondition.Moderate, 12, seed: 1);

        // Even noise: one noise figure, as before.
        var even = HybridPicture.Receive(heard, mode);
        Assert.NotNull(even.Picture);
        Assert.True(HybridPicture.LastUnevenness < HybridPicture.UnevenThreshold, $"even: {HybridPicture.LastUnevenness:0.0}");

        // A steady carrier at 1075 Hz (like KD9DD's birdie), 6 dB below the band's noise: clearly uneven.
        double signalPower = sound.Average(v => (double)v * v);
        double a = Math.Sqrt(2 * signalPower / Math.Pow(10, 12 / 10.0) * Math.Pow(10, -6 / 10.0));
        var birdie = heard.Select((v, i) => (float)(v + a * Math.Sin(2 * Math.PI * 1075.0 * i / 48000 + 0.3))).ToArray();
        var byTone = HybridPicture.Receive(birdie, mode);
        Assert.True(HybridPicture.LastUnevenness > HybridPicture.UnevenThreshold, $"birdie: {HybridPicture.LastUnevenness:0.0}");
        Assert.NotNull(byTone.Picture);
        double one = PictureQuality.Psnr(sent, HybridPicture.Receive(birdie, mode, null, false).Picture ?? PictureQuality.Blank(sent.Width, sent.Height));
        Assert.True(PictureQuality.Psnr(sent, byTone.Picture!) > one - 0.5);
    }
}
