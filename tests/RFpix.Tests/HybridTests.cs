// HybridTests.cs - RF-Hybrid, the HF picture mode that's half analog, half digital (src/RFpix/Hybrid):
// what a receiver needs beyond the picture itself. Which speed it is (each speed's pilots change sign in
// their own pattern), and who sent it and the picture's name (the header in the digital part).
// The picture's quality over HF paths is measured on RFpix-Fast's bench (Bench/HfPictureBenchTests.cs there).

using RFpix.HamDrm;
using RFpix.HamDrm.Coding;
using RFpix.Hybrid;
using RFpix.Imaging;
using RFpix.Tests.Bench;
using Xunit;

namespace RFpix.Tests;

public class HybridTests
{
    private static DecodedPicture Picture(HybridMode mode) =>
        RFpix.Analog.SstvEncoder.Fit(HfPictureBench.Pictures().First(p => p.Name == "astronaut").Picture, mode.Width, mode.Height);

    [Fact]
    public void The_callsign_and_the_pictures_name_come_through_with_it()
    {
        var mode = HybridMode.Quick;
        var sound = HybridPicture.Transmit(Picture(mode), mode, "N0CALL", "field-day.jpg");
        var r = HybridPicture.Receive(HfPictureBench.Heard(sound, HfCondition.Moderate, 6, seed: 1), mode);
        Assert.NotNull(r.Picture);
        Assert.Equal("N0CALL", r.Callsign);
        Assert.Equal("FIELD-DAY.JPG", r.FileName);   // sent in capitals
    }

    [Fact]
    public void A_long_name_is_cut_to_16_characters_and_odd_characters_become_question_marks()
    {
        var mode = HybridMode.Quick;
        var sound = HybridPicture.Transmit(Picture(mode), mode, "n1call/p", "Café pictures from the hilltop.png");
        var r = HybridPicture.Receive(HfPictureBench.Heard(sound, HfCondition.NoiseOnly, 20, seed: 2), mode);
        Assert.Equal("N1CALL/P", r.Callsign);
        Assert.Equal("CAF? PICTURES FR", r.FileName);
    }

    [Theory]
    [InlineData(1, 0)]   // 320 x 240, over moderate fading at 0 dB
    [InlineData(1, -4)]  // and at -4 dB
    [InlineData(3, 6)]   // 800 x 616
    public void The_receiver_tells_which_speed_it_is(int id, double snrDb)
    {
        var mode = HybridMode.Speeds.First(m => m.Id == id);
        var sound = HybridPicture.Transmit(Picture(mode), mode, "N0CALL", "test");
        var heard = HfPictureBench.Heard(sound, HfCondition.Moderate, snrDb, seed: 3);
        Assert.Equal(mode, HybridPicture.Identify(heard));
    }

    [Fact]
    public void Noise_alone_or_a_HamDRM_picture_is_not_taken_for_RF_Hybrid()
    {
        var noise = TestAudio.Noise(30 * 48000, 0.1, seed: 4);
        Assert.Null(HybridPicture.Identify(noise));

        var data = new byte[3000];
        new Random(5).NextBytes(data);
        var settings = new TransmitSettings(HamDrmMode.B, HamDrmBandwidth.Wide, 16, HamDrmInterleave.Long, HamDrmProtection.High);
        var hamDrm = new HamDrmTransmitter("test.jpg", data, settings, "N0CALL").Audio();
        Assert.Null(HybridPicture.Identify(hamDrm));
    }

    // ---- the live receiver ----

    private static (List<string> Events, HybridReception? Final) Listen(float[] sound)
    {
        var events = new List<string>();
        HybridReception? final = null;
        var rx = new HybridLiveReceiver { Inline = true };
        rx.Started += m => events.Add("started " + m.Name);
        rx.Progress += (r, share) => events.Add($"progress {share:0.00}");
        rx.Finished += (m, r) => { events.Add("finished " + (r?.Picture is null ? "without a picture" : "with a picture")); final = r; };
        for (int pos = 0; pos < sound.Length; pos += 480) rx.AddSamples(sound[pos..Math.Min(sound.Length, pos + 480)], Math.Min(480, sound.Length - pos), 48000);
        rx.EndOfAudio();
        return (events, final);
    }

    [Fact]
    public void Live_a_picture_shows_early_sharpens_and_finishes_with_its_callsign()
    {
        var mode = HybridMode.Quick;
        var sent = Picture(mode);
        var sound = HybridPicture.Transmit(sent, mode, "N0CALL", "live.jpg");
        var heard = HfPictureBench.Heard(sound, HfCondition.Moderate, 6, seed: 6);   // with a second of noise either side
        var (events, final) = Listen(heard);
        Assert.Equal("started " + mode.Name, events[0]);
        Assert.True(events.Any(e => e.StartsWith("progress")), string.Join("; ", events));
        Assert.Equal("finished with a picture", events[^1]);
        Assert.Equal(1, events.Count(e => e.StartsWith("started")));
        Assert.Equal("N0CALL", final!.Callsign);
        Assert.True(PictureQuality.Psnr(sent, PictureQuality.Align(sent, final.Picture!)) > 20);
    }

    [Fact]
    public void Live_two_pictures_one_after_the_other_both_come_through()
    {
        var mode = HybridMode.Quick;
        var one = HybridPicture.Transmit(Picture(mode), mode, "N0CALL", "one");
        var two = HybridPicture.Transmit(Picture(mode), mode, "N1CALL", "two");
        var both = new float[one.Length + 3 * 48000 + two.Length];
        one.CopyTo(both, 0);
        two.CopyTo(both, one.Length + 3 * 48000);
        var (events, _) = Listen(HfPictureBench.Heard(both, HfCondition.NoiseOnly, 10, seed: 7));
        Assert.Equal(2, events.Count(e => e == "finished with a picture"));
        Assert.Equal(2, events.Count(e => e.StartsWith("started")));
    }

    [Theory]
    [InlineData(0.0, false)]
    [InlineData(-23.0, false)]   // half a tone off: the quick look missed it before Nov 29, 2026
    [InlineData(-225.0, true)]   // as an IC-9700 was heard on an FT-991A (Nov 29, 2026), with a birdie as there
    [InlineData(300.0, false)]
    [InlineData(-400.0, false)]
    public void Live_a_picture_comes_through_with_the_radios_tuned_hundreds_of_hertz_apart(double offsetHz, bool birdie)
    {
        // Two SSB radios on the same dial frequency can be a few hundred hertz apart (more on VHF and UHF).
        var mode = HybridMode.Quick;
        var sound = HybridPicture.Transmit(Picture(mode), mode, "N0CALL", "tuned");
        var heard = TestAudio.ShiftFrequency(HfPictureBench.Heard(sound, HfCondition.NoiseOnly, 12, seed: 9), offsetHz, 48000);
        if (birdie)
        {
            double rms = Math.Sqrt(heard.Average(v => (double)v * v));
            for (int i = 0; i < heard.Length; i++) heard[i] += (float)(0.35 * rms * Math.Sin(2 * Math.PI * 477.5 * i / 48000));   // 6% of the power, as there
        }
        var (events, final) = Listen(heard);
        Assert.Equal("started " + mode.Name, events.FirstOrDefault());
        Assert.Equal("finished with a picture", events[^1]);
        Assert.Equal("N0CALL", final!.Callsign);
    }

    [Fact]
    public void Live_noise_alone_starts_nothing()
    {
        var (events, _) = Listen(TestAudio.Noise(40 * 48000, 0.1, seed: 8));
        Assert.Empty(events);
    }

    // ---- the test transmissions (18 to 20) ----

    [Fact]
    public void The_RF_Hybrid_tests_are_one_for_each_speed_with_its_own_picture_at_that_size()
    {
        var tests = RFpix.Send.TestTransmissions.Hybrid;
        Assert.Equal(new[] { 18, 19, 20 }, tests.Select(t => t.Number));
        Assert.Equal(HybridMode.Speeds, tests.Select(t => t.Hybrid!));
        foreach (var t in tests)
        {
            var picture = Pictures.Decode(t.Picture());
            Assert.Equal((t.Hybrid!.Width, t.Hybrid.Height), (picture.Width, picture.Height));
            Assert.Equal($"rfpix-test-{t.Number}.png", t.FileName);
            Assert.Equal(HybridPicture.Length(t.Hybrid) / 48000.0, t.Duration.TotalSeconds, 3);
        }
        // Not among the HamDRM and FM tests (whose own tests go through All), but on the Beta Testing page.
        Assert.DoesNotContain(RFpix.Send.TestTransmissions.All, t => t.Hybrid is not null);
        Assert.Equal(RFpix.Send.TestTransmissions.All.Count + 3, RFpix.Send.TestTransmissions.Everything.Count);
    }

    [Fact]
    public void A_received_RF_Hybrid_test_is_scored_against_RFpixs_own_copy_and_logged()
    {
        var test = RFpix.Send.TestTransmissions.Hybrid[0];   // 18: 320 x 240
        var sound = test.Audio("N0CALL");
        var r = HybridPicture.Receive(HfPictureBench.Heard(sound, HfCondition.NoiseOnly, 25, seed: 9), test.Hybrid!);
        var result = RFpix.Receive.HybridTestResults.Recognise(test.Hybrid!, r, 0.3, new DateTime(2026, 11, 23, 14, 0, 0));
        Assert.NotNull(result);
        Assert.Equal(18, result!.Test!.Number);
        // The test picture's bars, stripes and text are hard for 320 x 240 (24.4 dB at 25 dB with noise only); a
        // missing or wrong picture would score near 10.
        Assert.True(result.Psnr > 20, $"PSNR {result.Psnr:0.0}");
        Assert.StartsWith("Test 18 from N0CALL: picture, ", result.Text);
        Assert.Contains("first shown at 30%", result.Text);

        string path = Path.Combine(Path.GetTempPath(), $"rfpix-hybrid-test-{Guid.NewGuid():N}.csv");
        try
        {
            RFpix.Receive.HybridTestResults.Append(result, path);
            var lines = File.ReadAllLines(path);
            Assert.Equal(2, lines.Length);   // the column titles, then the test
            Assert.StartsWith("2026-11-23,14:00:00,18,", lines[1].TrimStart('\uFEFF'));
            Assert.Contains("N0CALL", lines[1]);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void An_RF_Hybrid_transmission_that_didnt_come_through_is_logged_without_a_test_number()
    {
        var result = RFpix.Receive.HybridTestResults.Recognise(HybridMode.Everyday, null, null, DateTime.Now);
        Assert.NotNull(result);
        Assert.Null(result!.Test);
        Assert.Equal("RF-Hybrid 640 x 496: no picture (the digital part didn't come through)", result.Text);
        // A picture that isn't a test isn't logged.
        var mode = HybridMode.Quick;
        var r = HybridPicture.Receive(HfPictureBench.Heard(HybridPicture.Transmit(Picture(mode), mode, "N0CALL", "holiday"), HfCondition.NoiseOnly, 25, seed: 10), mode);
        Assert.Null(RFpix.Receive.HybridTestResults.Recognise(mode, r, null, DateTime.Now));
    }
}
