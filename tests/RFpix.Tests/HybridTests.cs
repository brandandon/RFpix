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

    [Theory]
    [InlineData(4, 0)]   // DD20W, over moderate fading at 0 dB: not taken for DD20, the same size
    [InlineData(5, 0)]   // DD60W: not taken for DD60
    public void The_receiver_tells_a_weak_path_speed_from_its_normal_speed(int id, double snrDb)
    {
        var mode = HybridMode.Speeds.First(m => m.Id == id);
        var sound = HybridPicture.Transmit(Picture(mode), mode, "N0CALL", "test");
        var heard = HfPictureBench.Heard(sound, HfCondition.Moderate, snrDb, seed: 3);
        Assert.Equal(mode, HybridPicture.Identify(heard));
    }

    [Fact]
    public void The_weak_path_speeds_send_their_normal_speeds_picture_in_twice_the_time()
    {
        // Decided by Dan, Dec 7-8, 2026: fill 0.75, the digital part twice as often, peaks cut to 6 dB; listed under their speed.
        Assert.Equal(new[] { "DD20", "DD20W", "DD60", "DD60W", "DD90" }, HybridMode.Speeds.Select(m => m.Name));
        foreach (var (normal, weak) in new[] { (HybridMode.Quick, HybridMode.QuickWeak), (HybridMode.Everyday, HybridMode.EverydayWeak) })
        {
            Assert.Equal((normal.Width, normal.Height), (weak.Width, weak.Height));
            Assert.Equal(2 * normal.Seconds, weak.Seconds);
            Assert.Equal(2 * normal.Repeats, weak.Repeats);
            Assert.Equal((0.75, 6.0), (weak.Fill, weak.PeakCut));
            Assert.True(weak.WeakPath && !normal.WeakPath);
        }
        Assert.Equal(new[] { "DD20W", "DD60W" }, HybridMode.Speeds.Where(m => m.PeakCut > 0).Select(m => m.Name));
        Assert.Equal(HybridMode.Speeds.Count, HybridMode.Speeds.Select(m => m.Id).Distinct().Count());
    }

    [Fact]
    public void A_weak_path_speed_brings_a_picture_through_where_its_normal_speed_gives_none()
    {
        // As on the bench (Dec 8, 2026): flutter at -4 dB, where DD20 gave no picture and DD20W gave all of them.
        var normal = Receive(HybridMode.Quick, HfCondition.Flutter, -4);
        var weak = Receive(HybridMode.QuickWeak, HfCondition.Flutter, -4);
        Assert.Null(normal.Picture);
        Assert.NotNull(weak.Picture);
        Assert.Equal("N0CALL", weak.Callsign);
    }

    private static HybridReception Receive(HybridMode mode, HfCondition path, double snrDb)
    {
        var sound = HybridPicture.Transmit(Picture(mode), mode, "N0CALL", "weak");
        return HybridPicture.Receive(HfPictureBench.Heard(sound, path, snrDb, seed: 11), mode);
    }

    [Fact]
    public void The_weak_path_speeds_peaks_are_cut_and_the_others_are_not()
    {
        // The peak cut works before the final clip at 8 dB: with it, fewer samples reach the clip.
        static double Clipped(HybridMode mode)
        {
            var sound = HybridPicture.Transmit(Picture(mode), mode, "N0CALL", "peaks");
            double limit = sound.Max(v => Math.Abs(v)) * 0.999;
            return sound.Count(v => Math.Abs(v) >= limit) / (double)sound.Length;
        }
        var cut = HybridMode.QuickWeak;
        Assert.True(Clipped(cut) < Clipped(cut with { PeakCut = 0 }));
        Assert.Equal(0, HybridMode.Quick.PeakCut);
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
    public void The_Video_ID_writes_RF_Hybrid_before_the_picture_and_the_picture_still_comes_through()
    {
        // Dan, Dec 16, 2026: "RF-Hybrid" on the waterfall before the picture, nothing else.
        Assert.Equal("RF-Hybrid", HybridVideoId.Text);
        var mode = HybridMode.Quick;
        var sent = Picture(mode);
        var picture = HybridPicture.Transmit(sent, mode, "N0CALL", "videoid.jpg");
        var sound = HybridVideoId.Before(picture);
        double extra = (sound.Length - picture.Length) / 48000.0;
        Assert.Equal(HybridVideoId.Time.TotalSeconds, extra, 2);
        Assert.InRange(extra, 1, 8);
        // The text is first: the picture's sound is the end of it, unchanged.
        Assert.Equal(picture, sound[^picture.Length..]);
        Assert.Contains(sound[..(int)(0.5 * 48000)], v => v != 0);

        var (events, final) = Listen(HfPictureBench.Heard(sound, HfCondition.Moderate, 6, seed: 6));
        Assert.Equal(1, events.Count(e => e.StartsWith("started")));
        Assert.Equal("finished with a picture", events[^1]);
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

    /// <summary>White noise through a radio's filter (250-2850 Hz), so the signal-to-noise over 2.5 kHz is
    /// <paramref name="snrDb"/> as on the air (the bench's noise spreads over 0-24 kHz, which a radio never passes).</summary>
    private static float[] InRadioNoise(float[] signal, double snrDb, int lead, int total, int seed)
    {
        double sp = signal.Average(v => (double)v * v);
        double sigma = Math.Sqrt(sp / Math.Pow(10, snrDb / 10) * 24000 / 2500.0);
        var random = new Random(seed);
        int n = 1;
        while (n < total) n *= 2;
        var re = new double[n];
        var im = new double[n];
        for (int i = 0; i < total; i++)
        {
            double u = 1 - random.NextDouble(), v = random.NextDouble();
            re[i] = sigma * Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v);
        }
        RFpix.Dsp.Fft.Transform(re, im);
        for (int k = 0; k < n; k++)
        {
            double f = (k <= n / 2 ? k : n - k) * 48000.0 / n;
            if (f < 250 || f > 2850) { re[k] = 0; im[k] = 0; }
        }
        for (int k = 0; k < n; k++) im[k] = -im[k];
        RFpix.Dsp.Fft.Transform(re, im);
        var heard = new float[total];
        for (int i = 0; i < total; i++) heard[i] = (float)(re[i] / n);
        for (int i = 0; i < signal.Length; i++) heard[lead + i] += signal[i];
        return heard;
    }

    [Fact]
    public void Live_a_weak_DD20W_too_weak_to_find_in_8_seconds_is_found_by_the_longer_look()
    {
        // At -7 dB DD20W decodes, but 8 seconds aren't enough to tell its speed and start: the longer look (40 s) is.
        var mode = HybridMode.QuickWeak;
        var sound = HybridPicture.Transmit(Picture(mode), mode, "N0CALL", "weak");
        var heard = InRadioNoise(sound, -7, 12 * 48000, sound.Length + 15 * 48000, seed: 101);
        string Heard(int longLook)
        {
            // Decoded once, at the end (the test's time goes on finding it, not on the pictures along the way).
            var rx = new HybridLiveReceiver { Inline = true, LongLookSeconds = longLook, FirstDecodeAt = 2 };
            string result = "not found";
            rx.Started += m => result = "started " + m.Name;
            rx.Finished += (m, r) => result = r?.Picture is null ? "finished without a picture" : "finished with a picture";
            for (int pos = 0; pos < heard.Length; pos += 4800) rx.AddSamples(heard[pos..Math.Min(heard.Length, pos + 4800)], Math.Min(4800, heard.Length - pos), 48000);
            rx.EndOfAudio();
            return result;
        }
        Assert.Equal("not found", Heard(0));
        Assert.Equal("finished with a picture", Heard(40));
    }

    [Fact]
    public void Live_the_longest_speed_DD60W_comes_through_whole()
    {
        // DD60W is 2:00, longer than the live receiver's store before 0.9.0 (100 s): its start would have been lost.
        var mode = HybridMode.EverydayWeak;
        var sent = Picture(mode);
        var (events, final) = Listen(HfPictureBench.Heard(HybridPicture.Transmit(sent, mode, "N0CALL", "long"), HfCondition.NoiseOnly, 10, seed: 12));
        Assert.Equal("started " + mode.Name, events[0]);
        Assert.Equal("finished with a picture", events[^1]);
        Assert.True(PictureQuality.Psnr(sent, PictureQuality.Align(sent, final!.Picture!)) > 20);
    }

    [Fact]
    public void Live_noise_alone_starts_nothing()
    {
        var (events, _) = Listen(TestAudio.Noise(40 * 48000, 0.1, seed: 8));
        Assert.Empty(events);
    }

    [Fact]
    public void Live_a_decode_running_when_the_sound_ends_is_followed_by_the_last_one()
    {
        // Dec 29, 2026 (a Surface Pro playing a recording): a part-way decode was still running when the sound ended,
        // so the last decode never ran and the picture was never finished or saved.
        var mode = HybridMode.Quick;
        var sound = SecondOfQuietThen(mode, after: 0);
        var rx = new HybridLiveReceiver();                              // decoding on a worker, as in RFpix
        int finished = 0;
        rx.Finished += (m, r) => { if (r?.Picture is not null) finished++; };
        rx.AddSamples(sound, sound.Length, 48000);
        rx.EndOfAudio();
        Assert.Equal(1, finished);
        Assert.Null(rx.Heard);
    }

    // A second of quiet, then a transmission of this speed, then more quiet.
    private static float[] SecondOfQuietThen(HybridMode mode, int after)
    {
        var whole = HybridPicture.Transmit(Picture(mode), mode, "N0CALL", "end.jpg");
        var sound = new float[48000 + HybridPicture.Length(mode) + after * 48000];
        Array.Copy(whole, 0, sound, 48000, HybridPicture.Length(mode));
        return sound;
    }

    // The sound as the radio gives it, a tenth of a second at a time (the search is put in its place, so the first look,
    // at 8 s, finds the transmission where it is: a second in).
    private static void Feed(HybridLiveReceiver rx, float[] sound)
    {
        for (int pos = 0; pos < sound.Length; pos += 4800) rx.AddSamples(sound[pos..Math.Min(sound.Length, pos + 4800)], Math.Min(4800, sound.Length - pos), 48000);
    }

    // What comes after: quiet (on the air), or the sound ending (a recording). False if it doesn't finish in time.
    private static async Task<bool> CarriesOnUntil(HybridLiveReceiver rx, bool recording, Func<bool> done)
    {
        var run = Task.Run(() =>
        {
            if (recording) { rx.EndOfAudio(); return; }
            var quiet = new float[4800];
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (!done() && clock.Elapsed < TimeSpan.FromMinutes(2)) { rx.AddSamples(quiet, quiet.Length, 48000); Thread.Sleep(100); }
        });
        return await Task.WhenAny(run, Task.Delay(TimeSpan.FromMinutes(3))) == run && done();
    }

    // Dec 28, 2026 (a tester's slow laptop, DD90): the last decode was given up at the 60 s limit and started again,
    // and again, on sound that by then had lost the start of the picture.
    [Theory]
    [InlineData(false)]    // on the air
    [InlineData(true)]     // a recording that ends
    public async Task Live_a_slow_last_decode_is_waited_for(bool recording)
    {
        var mode = HybridMode.Quick;
        var notes = new System.Collections.Concurrent.ConcurrentQueue<string>();
        int decodes = 0, finished = 0;
        var rx = new HybridLiveReceiver
        {
            StuckSeconds = 0.5,
            LastDecodeStuckSeconds = 120,
            FirstDecodeAt = 2,      // no part-way decodes
            Finder = (_, _) => (mode, 48000),
            Decoder = (audio, m, cancel) =>
            {
                Interlocked.Increment(ref decodes);
                cancel.WaitHandle.WaitOne(2000);      // longer than the limit for anything else
                return HybridPicture.Receive(audio, m, cancel);
            },
        };
        rx.Note += notes.Enqueue;
        rx.Finished += (_, r) => { if (r?.Picture is not null) Interlocked.Increment(ref finished); };
        Feed(rx, SecondOfQuietThen(mode, after: 0));
        Assert.True(await CarriesOnUntil(rx, recording, () => Volatile.Read(ref finished) > 0), string.Join("\n", notes));
        Assert.Equal(1, decodes);
        Assert.Equal(1, finished);
        Assert.DoesNotContain(notes, n => n.Contains("given up"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Live_a_last_decode_that_hangs_is_given_up_on_and_not_tried_again(bool recording)
    {
        var mode = HybridMode.Quick;
        var notes = new System.Collections.Concurrent.ConcurrentQueue<string>();
        int decodes = 0, finished = 0;
        HybridReception? got = null;
        var rx = new HybridLiveReceiver
        {
            StuckSeconds = 120,
            LastDecodeStuckSeconds = 0.5,
            FirstDecodeAt = 2,
            Finder = (_, _) => (mode, 48000),
            Decoder = (_, _, cancel) =>
            {
                Interlocked.Increment(ref decodes);
                cancel.WaitHandle.WaitOne(TimeSpan.FromMinutes(1));
                cancel.ThrowIfCancellationRequested();
                throw new InvalidOperationException("never ends");
            },
        };
        rx.Note += notes.Enqueue;
        rx.Finished += (_, r) => { got = r; Interlocked.Increment(ref finished); };
        Feed(rx, SecondOfQuietThen(mode, after: 0));
        Assert.True(await CarriesOnUntil(rx, recording, () => Volatile.Read(ref finished) > 0), string.Join("\n", notes));
        for (int i = 0; i < 20; i++) rx.AddSamples(new float[4800], 4800, 48000);
        Assert.Equal(1, decodes);
        Assert.Equal(1, finished);
        Assert.Null(got);           // nothing had come through part-way
        Assert.Null(rx.Heard);
        Assert.Contains(notes, n => n.Contains("given up on"));
    }

    // All of the picture has arrived and a part-way decode is still running: the last one doesn't wait for it, or the
    // store drops the start of a long picture while a slow computer is still on the part-way one.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Live_a_part_way_decode_still_running_when_all_has_arrived_makes_way_for_the_last(bool recording)
    {
        var mode = HybridMode.Quick;
        var notes = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var first = new TaskCompletionSource<CancellationToken>();
        int decodes = 0, finished = 0;
        var rx = new HybridLiveReceiver
        {
            StuckSeconds = 600,
            Finder = (_, _) => (mode, 48000),
            Decoder = (audio, m, cancel) =>
            {
                if (Interlocked.Increment(ref decodes) > 1) return HybridPicture.Receive(audio, m, cancel);
                first.SetResult(cancel);
                cancel.WaitHandle.WaitOne(TimeSpan.FromMinutes(5));
                cancel.ThrowIfCancellationRequested();
                throw new InvalidOperationException("not stopped");
            },
        };
        rx.Note += notes.Enqueue;
        rx.Finished += (_, r) => { if (r?.Picture is not null) Interlocked.Increment(ref finished); };
        var sound = SecondOfQuietThen(mode, after: 0);
        Feed(rx, sound[..(48000 + HybridPicture.Length(mode) / 2)]);     // half of it: the part-way decode starts
        var part = await first.Task.WaitAsync(TimeSpan.FromMinutes(1));
        Feed(rx, sound[(48000 + HybridPicture.Length(mode) / 2)..]);
        Assert.True(await CarriesOnUntil(rx, recording, () => Volatile.Read(ref finished) > 0), string.Join("\n", notes));
        Assert.True(part.IsCancellationRequested);
        Assert.Equal(2, decodes);
        Assert.Equal(1, finished);
        Assert.Contains(notes, n => n.Contains("is stopped for the last one"));
    }

    [Fact]
    public void Live_a_recording_that_ends_partway_through_a_picture_finishes_what_came()
    {
        // Two minutes into listening, so the picture's time would end well beyond what the sound store holds.
        var mode = HybridMode.Quick;
        var whole = HybridPicture.Transmit(Picture(mode), mode, "N0CALL", "part.jpg");
        var rx = new HybridLiveReceiver();
        int finished = 0;
        rx.Finished += (_, _) => Interlocked.Increment(ref finished);
        rx.AddSamples(new float[125 * 48000], 125 * 48000, 48000);
        Feed(rx, whole[..(HybridPicture.Length(mode) * 6 / 10)]);
        Assert.True(SpinWait.SpinUntil(() => rx.Heard is not null, TimeSpan.FromMinutes(1)), "Not found.");
        rx.EndOfAudio();
        Assert.Equal(1, finished);
        Assert.Null(rx.Heard);
    }

    // ---- the test transmissions (18 to 20, 22 and 23) ----

    [Fact]
    public void The_RF_Hybrid_tests_are_one_for_each_speed_with_its_own_picture_at_that_size()
    {
        var tests = RFpix.Send.TestTransmissions.Hybrid;
        Assert.Equal(new[] { 18, 19, 20, 22, 23 }, tests.Select(t => t.Number));
        Assert.Equal(HybridMode.Speeds.OrderBy(m => m.Id), tests.Select(t => t.Hybrid!));
        foreach (var t in tests)
        {
            var picture = Pictures.Decode(t.Picture());
            Assert.Equal((t.Hybrid!.Width, t.Hybrid.Height), (picture.Width, picture.Height));
            Assert.Equal($"rfpix-test-{t.Number}.png", t.FileName);
            Assert.Equal(HybridPicture.Length(t.Hybrid) / 48000.0, t.Duration.TotalSeconds, 3);
        }
        // Not among the HamDRM and FM tests (whose own tests go through All), but on the Beta Testing page.
        Assert.DoesNotContain(RFpix.Send.TestTransmissions.All, t => t.Hybrid is not null);
        Assert.Equal(RFpix.Send.TestTransmissions.All.Count + 5, RFpix.Send.TestTransmissions.Everything.Count);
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
        Assert.Equal("RF-Hybrid DD60: no picture (the digital part didn't come through)", result.Text);
        // A picture that isn't a test isn't logged.
        var mode = HybridMode.Quick;
        var r = HybridPicture.Receive(HfPictureBench.Heard(HybridPicture.Transmit(Picture(mode), mode, "N0CALL", "holiday"), HfCondition.NoiseOnly, 25, seed: 10), mode);
        Assert.Null(RFpix.Receive.HybridTestResults.Recognise(mode, r, null, DateTime.Now));
    }

    // ---- the log's notes and the safety net (Dec 20, 2026) ----

    [Fact]
    public void Live_the_log_says_how_soon_a_picture_was_found_and_how_long_its_last_decode_took()
    {
        var mode = HybridMode.Quick;
        var heard = HfPictureBench.Heard(HybridPicture.Transmit(Picture(mode), mode, "N0CALL", "notes"), HfCondition.NoiseOnly, 10, seed: 21);
        var notes = new List<string>();
        var rx = new HybridLiveReceiver { Inline = true };
        rx.Note += notes.Add;
        for (int pos = 0; pos < heard.Length; pos += 4800) rx.AddSamples(heard[pos..Math.Min(heard.Length, pos + 4800)], Math.Min(4800, heard.Length - pos), 48000);
        rx.EndOfAudio();
        Assert.Contains(notes, n => n.StartsWith("RF-Hybrid DD20: found ") && n.Contains(" s after it started (the search took "));
        Assert.Contains(notes, n => n.StartsWith("RF-Hybrid DD20: the last decode took "));
    }

    [Fact]
    public async Task Live_a_search_that_runs_too_long_is_given_up_on_and_logged()
    {
        // With no time allowed, every search running when more sound arrives is given up on: the receiver doesn't
        // wait on it (on the air, Dec 20, 2026, pictures weren't found until RFpix was restarted).
        var mode = HybridMode.Quick;
        var heard = HfPictureBench.Heard(HybridPicture.Transmit(Picture(mode), mode, "N0CALL", "stuck"), HfCondition.NoiseOnly, 10, seed: 22);
        var notes = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var rx = new HybridLiveReceiver { StuckSeconds = 0 };
        rx.Note += notes.Enqueue;
        var run = Task.Run(() =>
        {
            for (int pos = 0; pos < heard.Length; pos += 4800)
            {
                rx.AddSamples(heard[pos..Math.Min(heard.Length, pos + 4800)], Math.Min(4800, heard.Length - pos), 48000);
                Thread.Sleep(20);
            }
            rx.EndOfAudio();
            rx.Reset();
        });
        Assert.Same(run, await Task.WhenAny(run, Task.Delay(TimeSpan.FromMinutes(3))));   // (else it waited on a search)
        await run;
        Assert.Contains(notes, n => n.Contains("has taken over 0 s; given up on, looking afresh"));
    }

    // Dec 27, 2026: a search given up on was only ignored, and went on using the processor beside the next one.
    [Fact]
    public void A_cancelled_search_or_decode_stops()
    {
        var mode = HybridMode.Quick;
        var sound = HybridPicture.Transmit(Picture(mode), mode, "N0CALL", "stop");
        var cancelled = new CancellationToken(canceled: true);
        Assert.ThrowsAny<OperationCanceledException>(() => HybridPicture.Find(sound, null, cancelled));
        Assert.ThrowsAny<OperationCanceledException>(() => HybridPicture.Receive(sound, mode, cancelled));
    }

    [Theory]
    [InlineData(false)]    // given up on after StuckSeconds
    [InlineData(true)]     // forgotten: listening stopped, or another kind of picture picked
    public async Task Live_a_search_given_up_on_is_told_to_stop(bool reset)
    {
        var mode = HybridMode.Quick;
        var sound = HybridPicture.Transmit(Picture(mode), mode, "N0CALL", "slow");
        var searches = new System.Collections.Concurrent.ConcurrentQueue<CancellationToken>();
        var rx = new HybridLiveReceiver
        {
            StuckSeconds = reset ? 600 : 0.2,
            Finder = (_, cancel) =>
            {
                searches.Enqueue(cancel);
                cancel.WaitHandle.WaitOne(TimeSpan.FromMinutes(1));
                cancel.ThrowIfCancellationRequested();
                return null;
            },
        };
        var notes = new System.Collections.Concurrent.ConcurrentQueue<string>();
        rx.Note += notes.Enqueue;
        int pos = 0;
        void Feed() { rx.AddSamples(sound[pos..(pos + 4800)], 4800, 48000); pos += 4800; }
        while (searches.IsEmpty && pos < sound.Length / 2) { Feed(); await Task.Delay(1); }
        Assert.True(searches.TryPeek(out var first), "No search started.");
        Assert.False(first.IsCancellationRequested);
        if (reset) rx.Reset();
        else
        {
            await Task.Delay(400);
            Feed();
        }
        Assert.True(first.IsCancellationRequested);
        rx.Reset();
        Assert.DoesNotContain(notes, n => n.Contains("went wrong"));
    }

    // The pilots' signs are matched by FFT (Dec 27, 2026: place by place took most of a search's time): the same
    // figures as working each place by itself.
    [Fact]
    public void The_pilot_match_is_the_same_as_adding_it_up_place_by_place()
    {
        var mode = HybridMode.Everyday;
        var random = new Random(5);
        var turns = Enumerable.Range(0, 300).Select(_ => new System.Numerics.Complex(random.NextDouble() - 0.5, random.NextDouble() - 0.5)).ToArray();
        var signs = HybridPicture.SpecPilotSigns(mode, 20000);
        int total = HybridPicture.SyncSymbols + HybridPicture.DataSymbols(mode), before = turns.Length + 1;
        var fast = HybridPicture.MatchSigns(turns, mode);
        Assert.Equal(before + total, fast.Length);
        for (int i = 0; i < fast.Length; i++)
        {
            System.Numerics.Complex sum = 0;
            for (int j = 0; j < turns.Length; j++)
            {
                int a = j + i - before;
                if (a < HybridPicture.SyncSymbols || a + 1 >= total) continue;
                sum += turns[j] * (signs[a - HybridPicture.SyncSymbols] * signs[a + 1 - HybridPicture.SyncSymbols]);
            }
            Assert.Equal(sum.Magnitude, fast[i], tolerance: 1e-9);
        }
    }

    // Code review, Dec 23, 2026: an error in the search wasn't logged, and upset switching to another kind of picture; one
    // that hung held up the sound's thread for good when the sound ended.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Live_a_search_that_fails_or_hangs_is_logged_and_the_receiver_carries_on(bool hangs)
    {
        var mode = HybridMode.Quick;
        var sound = HybridPicture.Transmit(Picture(mode), mode, "N0CALL", "broken");
        var notes = new System.Collections.Concurrent.ConcurrentQueue<string>();
        using var never = new ManualResetEventSlim();
        var rx = new HybridLiveReceiver
        {
            StuckSeconds = 1,
            Finder = (_, _) => { if (hangs) never.Wait(); throw new InvalidOperationException("broken on purpose"); },
        };
        rx.Note += notes.Enqueue;
        var run = Task.Run(() =>
        {
            for (int pos = 0; pos + 4800 <= sound.Length / 2; pos += 4800) rx.AddSamples(sound[pos..(pos + 4800)], 4800, 48000);
            rx.EndOfAudio();
            if (!hangs) rx.Reset();
        });
        Assert.Same(run, await Task.WhenAny(run, Task.Delay(TimeSpan.FromMinutes(1))));
        await run;                                              // no error came out
        Assert.Contains(notes, n => n.Contains(hangs ? "given up on" : "broken on purpose"));
        never.Set();
    }
}
