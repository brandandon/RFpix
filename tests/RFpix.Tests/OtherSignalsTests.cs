// OtherSignalsTests.cs - the Receive tab's note when another kind of picture is heard (Dan, Dec 11, 2026):
// each kind is told only as itself, whatever is listened for, and noise alone tells nothing.

using RFpix.Analog;
using RFpix.Audio;
using RFpix.FmSignal;
using RFpix.Hybrid;
using RFpix.Receive;
using RFpix.Settings;
using Xunit;

namespace RFpix.Tests;

public class OtherSignalsTests
{
    private const int Rate = 48000;

    private static List<PictureMode> Heard(float[] audio, PictureMode listening)
    {
        var others = new OtherSignals(inline: true);
        var heard = new List<PictureMode>();
        others.Heard += m => heard.Add(m);
        var padded = new float[Rate].Concat(audio).Concat(new float[3 * Rate]).ToArray();
        for (int i = 0; i < padded.Length; i += 4800)
        {
            int n = Math.Min(4800, padded.Length - i);
            others.AddSamples(padded[i..(i + n)], n, Rate, listening, holdAnalog: false);
        }
        return heard;
    }

    private static float[] Sound(PictureMode kind)
    {
        var picture = RFpix.Tests.Bench.HfPictureBench.Pictures().First(p => p.Name == "astronaut").Picture;
        switch (kind)
        {
            case PictureMode.Analog:
                var mode = SstvModes.Get(SstvMode.Martin1);
                var analog = SstvEncoder.Audio(SstvEncoder.Fit(picture, mode), mode);
                return analog[..(25 * Rate)];   // the VIS code and about 50 lines
            case PictureMode.Drm:
                return WavFile.Read(Recordings.Path("04_modeB_2p5khz_qam16_long_high_rs0.wav")).Samples;
            case PictureMode.Fm:
                var bytes = new byte[6000];
                new Random(5).NextBytes(bytes);
                var fmMode = FmSignalMode.All[2];
                var (data, k) = FmSignalTransmitter.Wrap(bytes, "jpg", fmMode, 20);
                return FmSignalTransmitter.Audio(data, k, fmMode, fileNumber: 3, new FmFileInfo("N0CALL", "test.jpg", 20));
            default:
                var hybrid = HybridMode.Quick;
                return HybridPicture.Transmit(SstvEncoder.Fit(picture, hybrid.Width, hybrid.Height), hybrid, "N0CALL", "test");
        }
    }

    [Theory]
    [InlineData(PictureMode.Analog)]
    [InlineData(PictureMode.Drm)]
    [InlineData(PictureMode.Fm)]
    [InlineData(PictureMode.Hybrid)]
    public void Each_kind_is_told_as_itself_whatever_is_listened_for(PictureMode kind)
    {
        var sound = TestAudio.AddNoise(Sound(kind), 20, seed: 11);
        foreach (var listening in Enum.GetValues<PictureMode>().Where(m => m != kind))
        {
            var heard = Heard(sound, listening);
            Assert.True(heard.Contains(kind), $"{kind} while listening for {listening}: heard {string.Join(", ", heard)}");
            Assert.All(heard, m => Assert.Equal(kind, m));
        }
    }

    [Theory]
    [InlineData("offair/analog_doubling_scottie2_then_martin2.wav", PictureMode.Analog)]
    [InlineData("offair/analog_voice_over_weak_scottie2.wav", PictureMode.Analog)]
    [InlineData("offair/offair1_modeE_2p5khz_qam16_long_low_rs0_fm70cm.wav", PictureMode.Drm)]
    public void Real_off_air_pictures_are_told_as_their_kind(string file, PictureMode kind)
    {
        var sound = WavFile.Read(Recordings.Path(file)).Samples;
        var listening = kind == PictureMode.Analog ? PictureMode.Drm : PictureMode.Analog;
        var heard = Heard(sound, listening);
        Assert.True(heard.Contains(kind), $"heard {string.Join(", ", heard)}");
        Assert.All(heard, m => Assert.Equal(kind, m));
    }

    [Fact]
    public void The_kind_listened_for_isnt_told_and_noise_alone_tells_nothing()
    {
        Assert.Empty(Heard(TestAudio.AddNoise(Sound(PictureMode.Drm), 20, seed: 3), PictureMode.Drm));
        var noise = TestAudio.Noise(60 * Rate, 0.1, seed: 9);
        foreach (var listening in Enum.GetValues<PictureMode>())
            Assert.Empty(Heard(noise, listening));
    }

    [Fact]
    public void The_note_is_short()
    {
        Assert.Equal("Analog Signal Detected", OtherSignals.Note(PictureMode.Analog));
        Assert.Equal("DRM Signal Detected", OtherSignals.Note(PictureMode.Drm));
        Assert.Equal("RF-FM+ Signal Detected", OtherSignals.Note(PictureMode.Fm));
        Assert.Equal("RF-Hybrid Signal Detected", OtherSignals.Note(PictureMode.Hybrid));
    }
}
