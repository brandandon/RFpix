// SstvTests.cs - checks analog SSTV sending: the modes' timing, the VIS code and the tones.
// (Every mode was also checked by decoding RFpix's sound with an independent SSTV decoder,
// which recognised each mode from its VIS code and decoded the picture: Oct 20, 2026.)

using RFpix.Analog;
using RFpix.Imaging;
using Xunit;

namespace RFpix.Tests;

public class SstvTests
{
    private static DecodedPicture Flat(int w, int h, byte r, byte g, byte b)
    {
        var bgra = new byte[4 * w * h];
        for (int i = 0; i < w * h; i++) { bgra[4 * i] = b; bgra[4 * i + 1] = g; bgra[4 * i + 2] = r; bgra[4 * i + 3] = 255; }
        return new DecodedPicture(w, h, bgra);
    }

    /// <summary>The tone's frequency over a stretch, from its zero crossings.</summary>
    private static double FrequencyAt(float[] audio, double fromMs, double ms)
    {
        int from = (int)(fromMs * 48), n = (int)(ms * 48);
        int crossings = 0;
        double first = -1, last = -1;
        for (int i = from + 1; i < from + n; i++)
            if (audio[i - 1] < 0 && audio[i] >= 0)
            {
                double t = i - 1 + audio[i - 1] / (audio[i - 1] - audio[i]);
                if (first < 0) first = t; else crossings++;
                last = t;
            }
        return crossings * 48000.0 / (last - first);
    }

    private static void Near(double expected, double actual, double within) =>
        Assert.True(Math.Abs(expected - actual) <= within, $"expected {expected}, got {actual}");

    [Theory]
    [InlineData(SstvMode.Martin1, 114.3)]
    [InlineData(SstvMode.Martin2, 58.1)]
    [InlineData(SstvMode.Scottie1, 109.6)]
    [InlineData(SstvMode.Scottie2, 71.1)]
    [InlineData(SstvMode.ScottieDX, 268.9)]
    [InlineData(SstvMode.Robot36, 36.0)]
    [InlineData(SstvMode.Robot72, 72.0)]
    [InlineData(SstvMode.PD50, 49.7)]
    [InlineData(SstvMode.PD90, 90.0)]
    [InlineData(SstvMode.PD120, 126.1)]
    [InlineData(SstvMode.PD160, 160.9)]
    [InlineData(SstvMode.PD180, 187.1)]
    [InlineData(SstvMode.PD240, 248.0)]
    [InlineData(SstvMode.PD290, 288.7)]
    [InlineData(SstvMode.BW8, 8.0)]
    [InlineData(SstvMode.BW12, 12.0)]
    public void Each_mode_takes_its_standard_time(SstvMode mode, double seconds)
    {
        var m = SstvModes.Get(mode);
        Assert.Equal(seconds, m.PictureTime.TotalSeconds, 0);   // to the second: the standard figures
        Assert.True(Math.Abs(m.PictureTime.TotalSeconds - seconds) < 0.1);
        // The line's parts add up to the line time.
        double parts = m.Color switch
        {
            SstvColor.Gbr when m.Name.StartsWith("Martin") => m.SyncMs + m.PorchMs + 3 * (m.ScanMs + m.GapMs),
            SstvColor.Gbr => m.SyncMs + 3 * (m.GapMs + m.ScanMs),
            SstvColor.Robot when mode == SstvMode.Robot36 => m.SyncMs + m.PorchMs + m.ScanMs + m.GapMs + 1.5 + m.ScanMs / 2,
            SstvColor.Robot => m.SyncMs + m.PorchMs + m.ScanMs + 2 * (m.GapMs + 1.5 + m.ScanMs / 2),
            SstvColor.Mono => m.SyncMs + m.PorchMs + m.ScanMs + m.GapMs,
            _ => m.SyncMs + m.PorchMs + 4 * m.ScanMs,
        };
        Assert.Equal(m.LineMs, parts, 2);
    }

    [Fact]
    public void The_sound_lasts_exactly_as_long_as_the_mode_says()
    {
        var m = SstvModes.Get(SstvMode.Robot36);
        var audio = SstvEncoder.Audio(Flat(320, 240, 128, 128, 128), m);
        Assert.Equal(SstvEncoder.Duration(m).TotalSeconds * 48000, audio.Length, 0);
        Assert.Equal(0.910, SstvModes.VisTime.TotalSeconds, 3);
    }

    [Fact]
    public void The_VIS_code_says_which_mode_follows()
    {
        // Martin 1 is VIS 44 = 0101100: bits (lowest first) 0,0,1,1,0,1,0, three ones so parity 1.
        var audio = SstvEncoder.Audio(Flat(320, 256, 0, 0, 0), SstvModes.Get(SstvMode.Martin1));
        Assert.Equal(1900, FrequencyAt(audio, 20, 250), 0);    // leader
        Assert.Equal(1900, FrequencyAt(audio, 330, 250), 0);   // leader again, after the 1200 Hz break
        Near(1200, FrequencyAt(audio, 615, 20), 20);   // start bit
        int[] bits = { 0, 0, 1, 1, 0, 1, 0, 1 };               // 7 data bits, then parity
        for (int i = 0; i < bits.Length; i++)
            Near(bits[i] == 1 ? 1100 : 1300, FrequencyAt(audio, 640 + 30 * i + 3, 24), 20);
        Near(1200, FrequencyAt(audio, 885, 20), 20);   // stop bit
        Assert.Equal(SstvMode.Martin1, SstvModes.FromVis(44)!.Mode);
        Assert.Null(SstvModes.FromVis(1));
    }

    [Fact]
    public void Shades_become_frequencies_from_1500_to_2300_Hz()
    {
        Assert.Equal(1500, SstvModes.Frequency(0));
        Assert.Equal(2300, SstvModes.Frequency(255));
        Assert.Equal(1900, SstvModes.Frequency(127.5));

        // A Martin 1 line of pure green: green scan white, blue and red black.
        var m = SstvModes.Get(SstvMode.Martin1);
        var audio = SstvEncoder.Audio(Flat(320, 256, 0, 255, 0), m, vis: false);
        double line = 5 * m.LineMs;   // somewhere in the picture
        Near(1200, FrequencyAt(audio, line + 0.5, 4), 20);                                   // sync
        Assert.Equal(2300, FrequencyAt(audio, line + 10, 130), 0);                                   // green
        Assert.Equal(1500, FrequencyAt(audio, line + 5.434 + 146.432 + 0.572 + 10, 130), 0);         // blue
    }

    [Fact]
    public void The_tone_never_jumps()
    {
        // From sample to sample the wave moves smoothly (no clicks where the frequency changes).
        var audio = SstvEncoder.Audio(Flat(320, 240, 200, 30, 90), SstvModes.Get(SstvMode.Robot36));
        double most = 0;
        for (int i = 1; i < audio.Length; i++) most = Math.Max(most, Math.Abs(audio[i] - audio[i - 1]));
        // At 2300 Hz the steepest step is 2 pi f / fs x amplitude = 0.075.
        Assert.True(most < 0.08, $"largest step {most}");
        Assert.True(audio.Max(Math.Abs) <= SstvEncoder.Amplitude + 1e-6);
    }

    [Fact]
    public void A_picture_is_fitted_by_filling_the_mode_and_cutting_the_edges()
    {
        var wide = Flat(800, 400, 10, 20, 30);
        var fitted = SstvEncoder.Fit(wide, SstvModes.Get(SstvMode.Martin1));
        Assert.Equal(320, fitted.Width);
        Assert.Equal(256, fitted.Height);
        Assert.Equal(30, fitted.Bgra[0]);   // the same colour (blue first in BGRA)
        var small = SstvEncoder.Fit(Flat(100, 75, 1, 2, 3), SstvModes.Get(SstvMode.PD120));
        Assert.Equal(640, small.Width);
        Assert.Equal(496, small.Height);
        Assert.Throws<ArgumentException>(() => SstvEncoder.Audio(wide, SstvModes.Get(SstvMode.Martin1)));
    }

    // ---- receiving ----

    private static DecodedPicture Pattern(int w, int h)
    {
        var bgra = new byte[4 * w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = 4 * (y * w + x);
                double fx = (double)x / w, fy = (double)y / h;
                bgra[i] = (byte)(127 + 120 * Math.Sin(fx * 9 + fy * 3));
                bgra[i + 1] = (byte)(255 * fx);
                bgra[i + 2] = (byte)(255 * fy);
                bgra[i + 3] = 255;
            }
        return new DecodedPicture(w, h, bgra);
    }

    private static double Psnr(DecodedPicture a, DecodedPicture b)
    {
        double mse = 0;
        for (int i = 0; i < a.Bgra.Length; i++) if (i % 4 != 3) { double d = a.Bgra[i] - b.Bgra[i]; mse += d * d; }
        mse /= a.Bgra.Length * 3 / 4.0;
        return 10 * Math.Log10(255 * 255 / mse);
    }

    private static SstvPicture? Receive(float[] audio, out SstvModeInfo? started, bool autoSlant = true)
    {
        var rx = new SstvReceiver { AutoSlant = autoSlant };
        SstvPicture? got = null;
        SstvModeInfo? s = null;
        rx.Started += m => s = m;
        rx.Finished += p => got = p;
        var withSilence = new float[audio.Length + 96000];
        audio.CopyTo(withSilence, 48000);
        for (int at = 0; at < withSilence.Length; at += 4800)
            rx.AddSamples(withSilence.AsSpan(at, Math.Min(4800, withSilence.Length - at)));
        rx.End();
        started = s;
        return got;
    }

    [Theory]
    [InlineData(SstvMode.Robot36, 26)]
    [InlineData(SstvMode.Martin2, 30)]
    [InlineData(SstvMode.Scottie2, 30)]
    [InlineData(SstvMode.PD50, 30)]
    public void A_picture_sent_is_received_in_the_mode_its_VIS_code_names(SstvMode mode, double quality)
    {
        var m = SstvModes.Get(mode);
        var picture = SstvEncoder.Fit(Pattern(400, 300), m);
        var got = Receive(SstvEncoder.Audio(picture, m), out var started);
        Assert.Equal(mode, started!.Mode);
        Assert.NotNull(got);
        Assert.True(got!.Complete);
        Assert.Equal(m.Height, got.Lines);
        double psnr = Psnr(picture, got.Picture);
        Assert.True(psnr > quality, $"quality {psnr:0.0} dB");
    }

    [Fact]
    public void A_sender_whose_sound_card_runs_fast_doesnt_slant_the_picture()
    {
        var m = SstvModes.Get(SstvMode.Martin2);
        var picture = SstvEncoder.Fit(Pattern(400, 300), m);
        // 400 ppm fast: the sound plays 400 ppm shorter, so each line ends 0.09 ms early.
        var audio = RFpix.Audio.ClockCorrector.Resample(SstvEncoder.Audio(picture, m), 1 / (1 + 400e-6));
        var got = Receive(audio, out _);
        Assert.NotNull(got);
        Assert.True(Psnr(picture, got!.Picture) > 30);
    }

    [Fact]
    public void With_auto_slant_off_a_fast_sound_card_slants_the_picture_as_in_MMSSTV()
    {
        var m = SstvModes.Get(SstvMode.Martin2);
        var picture = SstvEncoder.Fit(Pattern(400, 300), m);
        var audio = RFpix.Audio.ClockCorrector.Resample(SstvEncoder.Audio(picture, m), 1 / (1 + 400e-6));
        var straight = Receive(audio, out _, autoSlant: true)!.Picture;
        var slanted = Receive(audio, out _, autoSlant: false)!.Picture;
        // Off, the lines drift across by 0.09 ms a line: 23 ms (about 100 pixels) by the bottom of Martin 2.
        Assert.True(Psnr(picture, straight) > 30);
        Assert.True(Psnr(picture, slanted) < Psnr(picture, straight) - 6, $"off {Psnr(picture, slanted):0.0} dB, on {Psnr(picture, straight):0.0} dB");
        // A steady sound card: the same either way.
        var steady = SstvEncoder.Audio(picture, m);
        Assert.True(Psnr(picture, Receive(steady, out _, autoSlant: false)!.Picture) > 30);
    }

    // ---- weak and fading signals (measured on the HF bench, Nov 2026) ----

    [Theory]
    [InlineData("analog_vis_martin1_weak_a.wav")]
    [InlineData("analog_vis_martin1_weak_b.wav")]
    public void Weak_VIS_codes_off_the_air_are_read_as_the_right_mode(string clip)
    {
        // Recorded on 20 m beside MMSSTV, Nov 28, 2026: two weak Martin 1 pictures that RFpix 0.7.4 read as
        // Robot 36 and Robot 72 (its input filter takes more off the code's 1s than its 0s, and the first look at
        // a code can come a few ms early).
        var audio = RFpix.Audio.WavFile.Read(Path.Combine(Recordings.Folder, "offair", clip)).Samples;
        Receive(audio, out var started);
        Assert.Equal(SstvMode.Martin1, started?.Mode);
    }

    [Theory]
    [InlineData(SstvMode.BW8)]
    [InlineData(SstvMode.BW12)]
    public void A_black_and_white_picture_is_sent_and_received_in_grey(SstvMode mode)
    {
        // B/W 8 and 12: brightness only (added Nov 28, 2026).
        var m = SstvModes.Get(mode);
        var picture = SstvEncoder.Fit(Pattern(400, 300), m);
        var got = Receive(SstvEncoder.Audio(picture, m), out var started);
        Assert.Equal(mode, started!.Mode);
        Assert.True(got!.Complete);
        var grey = new byte[picture.Bgra.Length];
        for (int i = 0; i < grey.Length; i += 4)
        {
            byte y = (byte)Math.Round(0.299 * picture.Bgra[i + 2] + 0.587 * picture.Bgra[i + 1] + 0.114 * picture.Bgra[i]);
            grey[i] = grey[i + 1] = grey[i + 2] = y; grey[i + 3] = 255;
            Assert.True(got.Picture.Bgra[i] == got.Picture.Bgra[i + 1] && got.Picture.Bgra[i + 1] == got.Picture.Bgra[i + 2]);   // no colour
        }
        double psnr = Psnr(new DecodedPicture(m.Width, m.Height, grey), got.Picture);
        Assert.True(psnr > 26, $"quality {psnr:0.0} dB");
    }

    [Fact]
    public void A_B_W_8_picture_off_the_air_is_received()
    {
        // Sent by MMSSTV after a Martin 2, recorded on 20 m on Nov 28, 2026 (only MMSSTV saved it then).
        var audio = RFpix.Audio.WavFile.Read(Path.Combine(Recordings.Folder, "offair", "analog_bw8_offair.wav")).Samples;
        var got = Receive(audio, out var started);
        Assert.Equal(SstvMode.BW8, started?.Mode);
        Assert.NotNull(got);
        Assert.True(got!.Complete);
        Assert.Equal(120, got.Lines);
    }

    [Fact]
    public void In_a_deep_fade_Robot_colour_fades_to_grey_not_green()
    {
        // Noise reads as the middle of the input filter, 1750 Hz, which on Robot's colour scale is green: in a
        // deep fade the colour went green (Dan's recordings, Nov 28, 2026). Now weak colour leans to grey.
        // (0.7.4: this picture's faded lines were 46 greener than grey on average; now about 19.)
        var m = SstvModes.Get(SstvMode.Robot72);
        var audio = SstvEncoder.Audio(Flat(m.Width, m.Height, 128, 128, 128), m);
        int from = audio.Length / 3, to = from + 8 * 48000;
        for (int i = from; i < to; i++) audio[i] *= 0.1f;   // 8 seconds, 20 dB down
        var got = Receive(Noisy(audio, 10, seed: 1), out _)!.Picture;
        double visMs = SstvModes.VisTime.TotalMilliseconds;
        int first = (int)((from / 48.0 - visMs) / m.LineMs) + 3, last = first + (int)(8000 / m.LineMs) - 6;
        double green = 0; int n = 0;
        for (int i = 4 * first * m.Width; i < 4 * last * m.Width; i += 4, n++) green += got.Bgra[i + 1] - (got.Bgra[i] + got.Bgra[i + 2]) / 2.0;
        Assert.True(green / n < 30, $"the faded lines are {green / n:0} greener than grey on average");
    }

    [Fact]
    public void A_received_picture_can_be_drawn_again_another_way()
    {
        // Receive tab, "Weak signals": a picture already received is drawn again from its measurements.
        var m = SstvModes.Get(SstvMode.Martin2);
        var audio = SstvEncoder.Audio(Flat(m.Width, m.Height, 128, 128, 128), m);
        var faded = RFpix.Tests.Bench.HfChannel.Apply(Noisy(audio, 30), RFpix.Tests.Bench.HfCondition.Moderate, seed: 1);
        var got = Receive(TestAudio.AddNoise(faded, 8, seed: 1), out _)!;
        Assert.Equal(AnalogDrawing.ShorterGuessing, got.Drawing);
        Assert.NotNull(got.Redraw);
        // The same way: the same picture, every time.
        Assert.Equal(got.Picture.Bgra, got.Redraw!(AnalogDrawing.ShorterGuessing).Bgra);
        // The noise left in a plain grey picture: no smoothing keeps the most, own share less, shorter guessing least.
        double Grain(AnalogDrawing d)
        {
            var b = got.Redraw!(d).Bgra;
            double sum = 0; int n = 0;
            for (int y = 20; y < m.Height - 20; y++)
                for (int x = 20; x < m.Width - 20; x++, n++) sum += Math.Abs(b[4 * (y * m.Width + x) + 1] - 128);
            return sum / n;
        }
        double none = Grain(AnalogDrawing.NoSmoothing), own = Grain(AnalogDrawing.OwnShare), shorter = Grain(AnalogDrawing.ShorterGuessing);
        Assert.True(none > own && own > shorter, $"grain: no smoothing {none:0.0}, own share {own:0.0}, shorter guessing {shorter:0.0}");
        Assert.Equal(got.Picture.Bgra, got.Redraw!(AnalogDrawing.ShorterGuessing).Bgra);   // and back again
    }

    /// <summary>The picture's sound with a second of silence either side and noise at
    /// <paramref name="snrDb"/> (in 2.5 kHz, as the HF bench).</summary>
    private static float[] Noisy(float[] audio, double snrDb, int seed = 3)
    {
        var padded = new float[audio.Length + 96000];
        audio.CopyTo(padded, 48000);
        return TestAudio.AddNoise(padded, snrDb, seed);
    }

    [Fact]
    public void A_VIS_code_in_heavy_noise_still_starts_the_picture_from_its_top()
    {
        // At 8 dB the frequency of each moment flickers wildly; the VIS code's tones still stand out.
        // (Before Nov 2026 RFpix missed it below about 16 dB and found the picture late, from its syncs.)
        var m = SstvModes.Get(SstvMode.PD50);
        var picture = SstvEncoder.Fit(Pattern(320, 256), m);
        var got = Receive(Noisy(SstvEncoder.Audio(picture, m), 8), out var started);
        Assert.Equal(SstvMode.PD50, started!.Mode);
        Assert.NotNull(got);
        Assert.False(got!.JoinedLate);
        Assert.True(got.Complete);
    }

    [Fact]
    public void A_short_dropout_in_the_VIS_code_doesnt_lose_it()
    {
        // A fade that takes out 12 ms of the stop bit and of two data bits.
        var m = SstvModes.Get(SstvMode.Martin2);
        var audio = SstvEncoder.Audio(SstvEncoder.Fit(Pattern(320, 256), m), m);
        double visEndMs = SstvModes.VisTime.TotalMilliseconds;
        foreach (double at in new[] { visEndMs - 20, visEndMs - 100, visEndMs - 190 })
            for (int i = (int)(at * 48); i < (int)((at + 12) * 48); i++) audio[i] = 0;
        var got = Receive(Noisy(audio, 25), out var started);
        Assert.Equal(SstvMode.Martin2, started!.Mode);
        Assert.False(got!.JoinedLate);
        Assert.True(got.Complete);
    }

    [Fact]
    public void Lines_lost_in_a_deep_fade_are_drawn_from_the_lines_around_them_not_as_random_colour()
    {
        // A plain picture, its sound faded 30 dB for two lines in the middle, in noise at 20 dB. (Until Nov 28,
        // 2026 RFpix reached up to 12 lines either way and this fade lasted two seconds; in a long fade that
        // blended letters past reading, so now it reaches 2 lines, and a longer fade shows what was heard.)
        var m = SstvModes.Get(SstvMode.Martin2);
        var picture = Flat(m.Width, m.Height, 150, 110, 70);
        var audio = SstvEncoder.Audio(picture, m);
        int from = audio.Length / 2, to = from + (int)(2 * m.LineMs * 48);
        for (int i = from; i < to; i++) audio[i] *= 0.03f;
        var got = Receive(Noisy(audio, 20), out _)!.Picture;
        // The faded lines stay close to the picture's colour.
        double lineMs = m.LineMs, visMs = SstvModes.VisTime.TotalMilliseconds;
        int first = (int)((from / 48.0 - visMs) / lineMs) + 1, last = (int)((to / 48.0 - visMs) / lineMs) - 1;
        double worst = 0;
        for (int y = first; y <= last; y++)
        {
            double sum = 0;
            for (int x = 20; x < m.Width - 20; x++)
            {
                int i = 4 * (y * m.Width + x);
                sum += Math.Abs(got.Bgra[i + 2] - 150) + Math.Abs(got.Bgra[i + 1] - 110) + Math.Abs(got.Bgra[i] - 70);
            }
            worst = Math.Max(worst, sum / (3 * (m.Width - 40)));
        }
        Assert.True(worst < 20, $"faded lines off by {worst:0} on average");
    }

    [Fact]
    public void A_weak_fading_signal_gives_grain_not_streaks_down_the_picture()
    {
        // A plain picture, weak and fading all the way through (as on a poor band): what noise is left should
        // be grain, not copied down the picture line after line (which shows as vertical streaks). Seen on
        // air, 23 November 2026: each weak line drawn mostly from the one before streaked whole pictures.
        // (Drawn that way, this one's noise was 0.15 alike 3 lines apart, 0.14 to 0.21 with other noise; now
        // it's 0.02, 0.01 to 0.06.)
        var m = SstvModes.Get(SstvMode.Martin2);
        var audio = SstvEncoder.Audio(Flat(m.Width, m.Height, 128, 128, 128), m);
        var padded = new float[audio.Length + 96000];
        audio.CopyTo(padded, 48000);
        var faded = RFpix.Tests.Bench.HfChannel.Apply(padded, RFpix.Tests.Bench.HfCondition.Moderate, seed: 1);
        var got = Receive(TestAudio.AddNoise(faded, 8, seed: 1), out _)!.Picture;
        // How alike the noise is from one line to the line 3 below, on the green (middle of each line).
        int w = m.Width, h = m.Height;
        double[,] g = new double[h, w];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) g[y, x] = got.Bgra[4 * (y * w + x) + 1];
        double sxy = 0, sxx = 0, syy = 0, mean = 0; int n = 0;
        for (int y = 20; y < h - 20; y++) for (int x = 20; x < w - 20; x++) { mean += g[y, x]; n++; }
        mean /= n;
        for (int y = 20; y < h - 23; y++)
            for (int x = 20; x < w - 20; x++)
            {
                double a = g[y, x] - mean, b = g[y + 3, x] - mean;
                sxy += a * b; sxx += a * a; syy += b * b;
            }
        double down3 = sxy / Math.Sqrt(sxx * syy);
        Assert.True(down3 < 0.09, $"noise 3 lines apart alike by {down3:0.00}");
    }

    // A picture heard as on the HF bench: a second of quiet either side, the fading path, then noise (the
    // same seeds the bench uses for that path, signal level and try).
    private static float[] OverHf(float[] audio, RFpix.Tests.Bench.HfCondition path, int pathIndex, double snrDb, int seed, int cutAt = -1)
    {
        var padded = new float[audio.Length + 96000];
        audio.CopyTo(padded, 48000);
        var heard = path.SpreadHz > 0 ? RFpix.Tests.Bench.HfChannel.Apply(padded, path, seed * 7919 + pathIndex) : padded;
        var noisy = TestAudio.AddNoise(heard, snrDb, seed * 104729 + (int)(snrDb * 31) + pathIndex);
        if (cutAt >= 0) for (int i = 48000 + cutAt; i < noisy.Length; i++) noisy[i] -= heard[i];   // the sender stops; the noise carries on
        return noisy;
    }

    [Fact]
    public void A_weak_picture_whose_syncs_are_lost_is_still_drawn_to_the_end()
    {
        // Seen on air, 23 November 2026: a weak Scottie 1 stopped at line 92 of 256 while MMSSTV drew it all.
        // RFpix lost the syncs and waited for them; they never came back clearly, so it kept only what came
        // before. On the bench, this one stopped at line 49; now it's drawn to the end on its timing.
        var m = SstvModes.Get(SstvMode.Scottie1);
        var audio = SstvEncoder.Audio(SstvEncoder.Fit(Pattern(320, 256), m), m);
        var got = Receive(OverHf(audio, RFpix.Tests.Bench.HfCondition.NoiseOnly, 0, 2, seed: 1), out _);
        Assert.NotNull(got);
        Assert.Equal(256, got!.Lines);
        Assert.True(got.Complete);
    }

    [Fact]
    public void A_sender_who_stops_part_way_gives_the_part_sent_not_noise_after_it()
    {
        // Drawn on its timing after the syncs go, a picture would otherwise fill up with noise to the end:
        // it ends where the sync tone could last be heard on its beat.
        var m = SstvModes.Get(SstvMode.Scottie1);
        var audio = SstvEncoder.Audio(SstvEncoder.Fit(Pattern(320, 256), m), m);
        int cutAt = (int)((SstvModes.VisTime.TotalMilliseconds + 0.4 * m.SoundLines * m.LineMs) * 48);   // at line 102
        var got = Receive(OverHf(audio, RFpix.Tests.Bench.HfCondition.Moderate, 2, 4, seed: 2, cutAt), out _);
        Assert.NotNull(got);
        Assert.False(got!.Complete);
        Assert.InRange(got.Lines, 95, 125);
    }

    [Fact]
    public void A_picture_whose_start_the_VIS_code_put_late_finds_its_syncs()
    {
        // In noise and echo the VIS code's end can come out 10-30 ms late, beyond the sync search: no sync was
        // ever found, the picture stopped at line 20, and a "joined partway" picture took over. The first lines'
        // syncs now put the start right. (This one's VIS code put it 15 ms late.)
        var m = SstvModes.Get(SstvMode.Scottie1);
        var audio = SstvEncoder.Audio(SstvEncoder.Fit(Pattern(320, 256), m), m);
        var heard = OverHf(audio, RFpix.Tests.Bench.HfCondition.Poor, 3, 8, seed: 2);
        var rx = new SstvReceiver();
        var pictures = new List<SstvPicture>();
        int started = 0;
        rx.Started += _ => started++;
        rx.Finished += p => pictures.Add(p);
        for (int at = 0; at < heard.Length; at += 4800) rx.AddSamples(heard.AsSpan(at, Math.Min(4800, heard.Length - at)));
        rx.End();
        Assert.Equal(1, started);
        var got = Assert.Single(pictures);
        Assert.True(got.Complete);
        Assert.False(got.JoinedLate);
    }

    [Fact]
    public void A_VIS_code_followed_by_noise_alone_gives_no_picture()
    {
        // Seen on air, 23 November 2026: the start of an RFpix FM transmission through a repeater was taken
        // for a VIS code (Robot 72, PD 180), and a "picture" of noise took over the screen and was saved. A
        // picture whose sync tone never stood out on its beat wasn't one: nothing is saved.
        var m = SstvModes.Get(SstvMode.Robot72);
        var audio = SstvEncoder.Audio(SstvEncoder.Fit(Pattern(320, 240), m), m);
        int visEnd = (int)(SstvModes.VisTime.TotalMilliseconds * 48);
        var got = Receive(OverHf(audio, RFpix.Tests.Bench.HfCondition.NoiseOnly, 0, 20, seed: 1, cutAt: visEnd), out var started);
        Assert.Equal(SstvMode.Robot72, started?.Mode);   // the VIS code was read...
        Assert.Null(got);                                // ...but no picture followed
    }

    [Fact]
    public void A_picture_cut_short_is_kept_as_far_as_it_got()
    {
        var m = SstvModes.Get(SstvMode.Robot36);
        var audio = SstvEncoder.Audio(SstvEncoder.Fit(Pattern(320, 240), m), m);
        var half = audio.AsSpan(0, (int)(SstvModes.VisTime.TotalSeconds * 48000 + audio.Length) / 2).ToArray();
        var got = Receive(half, out _);
        Assert.NotNull(got);
        Assert.False(got!.Complete);
        Assert.InRange(got.Lines, 100, 140);
        Assert.Null(Receive(new float[48000 * 3], out var nothing));   // silence: nothing
        Assert.Null(nothing);
    }

    [Fact]
    public void Robot_36_colour_lines_keep_taking_turns_when_the_separators_cannot_be_heard()
    {
        // Red above, blue below; from line 20 on, each separator reads as noise does (1750 Hz). Judged one line at a
        // time, all of those passed for R-Y lines, and the top's B-Y was repeated down the bottom half.
        var m = SstvModes.Get(SstvMode.Robot36);
        var picture = Flat(320, 240, 200, 60, 60);
        var blue = Flat(320, 120, 60, 60, 220);
        blue.Bgra.CopyTo(picture.Bgra, 4 * 320 * 120);
        var audio = SstvEncoder.Audio(picture, m);
        float loud = audio.Max(Math.Abs);
        for (int line = 20; line < 240; line++)
        {
            int from = (int)((SstvModes.VisTime.TotalMilliseconds + line * m.LineMs + m.SyncMs + m.PorchMs + m.ScanMs) * 48);
            for (int i = 0; i < (int)(m.GapMs * 48); i++) audio[from + i] = (float)(loud * Math.Sin(2 * Math.PI * 1750 * i / 48000));
        }
        var got = Receive(audio, out _)!.Picture;
        int at = 4 * (200 * 320 + 160);   // well into the blue
        Assert.InRange(got.Bgra[at], 195, 245);
        Assert.InRange(got.Bgra[at + 1], 35, 85);
        Assert.InRange(got.Bgra[at + 2], 35, 85);
    }

    [Theory]
    [InlineData(SstvMode.Robot36)]
    [InlineData(SstvMode.Robot72)]
    [InlineData(SstvMode.Martin1)]
    public void The_edges_of_the_picture_keep_their_colour(SstvMode mode)
    {
        // The sync after Robot's colour scan once turned the right-hand edge green.
        var m = SstvModes.Get(mode);
        var picture = Flat(m.Width, m.Height, 130, 120, 110);
        var got = Receive(SstvEncoder.Audio(picture, m), out _)!.Picture;
        int y = m.Height / 2;
        foreach (int x in new[] { 0, 1, m.Width - 2, m.Width - 1 })
        {
            int i = 4 * (y * m.Width + x);
            Assert.True(Math.Abs(got.Bgra[i + 2] - 130) <= 8 && Math.Abs(got.Bgra[i + 1] - 120) <= 8 && Math.Abs(got.Bgra[i] - 110) <= 8,
                        $"pixel {x}: ({got.Bgra[i + 2]}, {got.Bgra[i + 1]}, {got.Bgra[i]})");
        }
    }

    // ---- MMSSTV's preamble, and the FSK ID ----

    private static float[] Tones(IEnumerable<(double Hz, double Ms)> tones, double noise = 0, int seed = 1)
    {
        var rnd = new Random(seed);
        var audio = new List<float>();
        double phase = 0;
        foreach (var (hz, ms) in tones)
            for (int i = 0; i < (int)Math.Round(ms * 48); i++)
            {
                phase += 2 * Math.PI * hz / 48000;
                audio.Add((float)(0.25 * Math.Sin(phase) + noise * (rnd.NextDouble() * 2 - 1)));
            }
        return audio.ToArray();
    }

    private static List<string> Ids(float[] audio)
    {
        var rx = new SstvReceiver();
        var ids = new List<string>();
        rx.IdReceived += ids.Add;
        var padded = new float[audio.Length + 48000];
        audio.CopyTo(padded, 24000);
        for (int at = 0; at < padded.Length; at += 4800)
            rx.AddSamples(padded.AsSpan(at, Math.Min(4800, padded.Length - at)));
        return ids;
    }

    [Fact]
    public void The_FSK_ID_is_coded_as_MMSSTV_and_QSSTV_send_it()
    {
        // Header 0x2A, the characters less 0x20, the end 0x01, then the characters XORed.
        Assert.Equal(new[] { 0x2A, 0x21, 0x22, 0x01, 0x21 ^ 0x22 }, FskId.Symbols("ab"));
        Assert.Equal("N0CALL/P", FskId.Clean(" n0call/p "));
        Assert.Empty(FskId.Tones(""));
        var tones = FskId.Tones("AB");
        Assert.Equal((1500.0, 300.0), tones[0]);
        Assert.Equal((2100.0, 100.0), tones[1]);
        Assert.Equal(3 + 5 * 6 + 1, tones.Count);
        Assert.Equal(300 + 100 + 22 + 30 * 22 + 100, FskId.Duration("AB").TotalMilliseconds, 3);
    }

    [Fact]
    public void A_picture_goes_out_with_the_preamble_first_and_the_FSK_ID_after()
    {
        var m = SstvModes.Get(SstvMode.Robot36);
        var picture = SstvEncoder.Fit(Pattern(320, 240), m);
        var audio = SstvEncoder.Audio(picture, m, preamble: true, fskId: "N0CALL");
        Assert.Equal(SstvEncoder.Duration(m, preamble: true, fskId: "N0CALL").TotalSeconds * 48000, audio.Length, 0);
        double[] expected = { 1900, 1500, 1900, 1500, 2300, 1500, 2300, 1500 };
        for (int i = 0; i < 8; i++) Near(expected[i], FrequencyAt(audio, 100 * i + 20, 60), 5);
        Near(1900, FrequencyAt(audio, 820, 250), 5);   // then the VIS leader

        var rx = new SstvReceiver();
        SstvPicture? got = null;
        var ids = new List<string>();
        rx.Finished += p => got = p;
        rx.IdReceived += ids.Add;
        var padded = new float[audio.Length + 96000];
        audio.CopyTo(padded, 48000);
        for (int at = 0; at < padded.Length; at += 4800) rx.AddSamples(padded.AsSpan(at, Math.Min(4800, padded.Length - at)));
        rx.End();
        Assert.NotNull(got);
        Assert.True(Psnr(picture, got!.Picture) > 26);
        Assert.Equal(new[] { "N0CALL" }, ids);
    }

    [Theory]
    [InlineData(0.0, 0.0)]
    [InlineData(0.15, 0.0)]       // noisy
    [InlineData(0.3, 0.0)]        // very noisy (as loud as the signal)
    [InlineData(0.0, 500e-6)]     // the sender's sound card 500 ppm slow
    [InlineData(0.05, -500e-6)]
    public void The_FSK_ID_is_read(double noise, double ppm)
    {
        var audio = Tones(FskId.Tones("N0CALL/P"), noise);
        if (ppm != 0) audio = RFpix.Audio.ClockCorrector.Resample(audio, 1 + ppm);
        Assert.Equal(new[] { "N0CALL/P" }, Ids(audio));
    }

    [Fact]
    public void An_FSK_ID_with_the_wrong_check_is_ignored()
    {
        var tones = FskId.Tones("N0CALL").ToList();
        int lastCheckBit = tones.Count - 2;   // before the closing 100 ms of 1900 Hz
        tones[lastCheckBit] = (tones[lastCheckBit].Hz == FskId.OneHz ? FskId.ZeroHz : FskId.OneHz, FskId.BitMs);
        Assert.Empty(Ids(Tones(tones)));
        Assert.Empty(Ids(Tones(new[] { (1500.0, 2000.0), (2100.0, 500.0), (1900.0, 500.0) })));   // just tones
    }

    // ---- pictures whose VIS code was missed ----

    /// <summary>Quality of rows [from, to) of b against rows [from + shift, ...) of a.</summary>
    private static double PsnrRows(DecodedPicture a, DecodedPicture b, int shift, int from, int to)
    {
        double mse = 0;
        int n = 0;
        for (int y = from; y < to; y++)
            for (int x = 0; x < a.Width; x++)
                for (int c = 0; c < 3; c++)
                {
                    double d = a.Bgra[4 * ((y + shift) * a.Width + x) + c] - b.Bgra[4 * (y * b.Width + x) + c];
                    mse += d * d;
                    n++;
                }
        return 10 * Math.Log10(255 * 255 / (mse / n));
    }

    [Theory]
    [InlineData(SstvMode.Martin1, 40)]
    [InlineData(SstvMode.Martin2, 100)]
    [InlineData(SstvMode.Scottie1, 60)]
    [InlineData(SstvMode.Robot36, 50)]
    [InlineData(SstvMode.Robot72, 50)]
    [InlineData(SstvMode.PD90, 30)]
    [InlineData(SstvMode.PD120, 30)]
    public void A_picture_whose_VIS_code_was_missed_is_found_from_its_syncs(SstvMode mode, int joinLine)
    {
        var m = SstvModes.Get(mode);
        var picture = SstvEncoder.Fit(Pattern(400, 300), m);
        var audio = SstvEncoder.Audio(picture, m);
        bool scottie = mode is SstvMode.Scottie1 or SstvMode.Scottie2 or SstvMode.ScottieDX;
        // Listening starts 30% of the way into line joinLine.
        double cutMs = SstvModes.VisTime.TotalMilliseconds + (scottie ? m.SyncMs : 0) + (joinLine + 0.3) * m.LineMs;
        var late = audio.AsSpan((int)(cutMs * 48)).ToArray();

        var rx = new SstvReceiver();
        var started = new List<SstvModeInfo>();
        SstvPicture? got = null;
        rx.Started += started.Add;
        rx.Finished += p => got = p;
        var padded = new float[late.Length + 48000 * 12];   // silence after it, for the end to be noticed
        late.CopyTo(padded, 0);
        for (int at = 0; at < padded.Length; at += 4800) rx.AddSamples(padded.AsSpan(at, Math.Min(4800, padded.Length - at)));
        rx.End();

        Assert.Equal(new[] { mode }, started.Select(s => s.Mode));
        Assert.NotNull(got);
        Assert.True(got!.JoinedLate);
        Assert.False(got.Complete);
        // It starts at the top with the first whole line heard (for Scottie, the line whose sync came
        // first: its green and blue were cut, so it's skipped in the check).
        int firstLine = scottie ? joinLine : joinLine + 1;
        int rowsPerLine = m.Color == SstvColor.PD ? 2 : 1;
        int shift = firstLine * rowsPerLine;
        int rows = Math.Min(got.Lines, m.Height - shift);
        Assert.True(Math.Abs(rows - (m.Height - shift)) <= 2 * rowsPerLine, $"{rows} rows of {m.Height - shift}");
        double psnr = PsnrRows(picture, got.Picture, shift, 2, rows - 2);
        Assert.True(psnr > 24, $"quality {psnr:0.0} dB");
    }

    [Fact]
    public void A_picture_with_its_VIS_code_is_started_once_only()
    {
        foreach (var mode in new[] { SstvMode.Martin2, SstvMode.Robot36, SstvMode.Scottie2, SstvMode.PD50 })
        {
            var m = SstvModes.Get(mode);
            var audio = SstvEncoder.Audio(SstvEncoder.Fit(Pattern(320, 256), m), m, preamble: true, fskId: "N0CALL");
            var rx = new SstvReceiver();
            int starts = 0;
            rx.Started += _ => starts++;
            var padded = new float[audio.Length + 48000 * 10];
            audio.CopyTo(padded, 24000);
            for (int at = 0; at < padded.Length; at += 4800) rx.AddSamples(padded.AsSpan(at, Math.Min(4800, padded.Length - at)));
            rx.End();
            Assert.Equal(1, starts);
        }
    }

    [Fact]
    public void Noise_and_odd_tones_dont_start_a_picture()
    {
        var rnd = new Random(7);
        var noise = new float[48000 * 20];
        for (int i = 0; i < noise.Length; i++) noise[i] = (float)(0.2 * (rnd.NextDouble() * 2 - 1));
        // and 1200 Hz pulses at uneven spacing
        var tones = new List<(double, double)>();
        for (int k = 0; k < 30; k++) { tones.Add((1200, 9)); tones.Add((1700, 150 + 37 * (k % 5))); }
        foreach (var audio in new[] { noise, Tones(tones) })
        {
            var rx = new SstvReceiver();
            int starts = 0;
            rx.Started += _ => starts++;
            for (int at = 0; at < audio.Length; at += 4800) rx.AddSamples(audio.AsSpan(at, Math.Min(4800, audio.Length - at)));
            Assert.Equal(0, starts);
        }
    }

    [Fact]
    public void A_late_picture_is_found_in_noise_from_a_sound_card_that_runs_slow()
    {
        var m = SstvModes.Get(SstvMode.Martin2);
        var picture = SstvEncoder.Fit(Pattern(400, 300), m);
        var audio = SstvEncoder.Audio(picture, m);
        var late = audio.AsSpan((int)((SstvModes.VisTime.TotalMilliseconds + 60.3 * m.LineMs) * 48)).ToArray();
        late = RFpix.Audio.ClockCorrector.Resample(late, 1 + 300e-6);
        var rnd = new Random(3);
        for (int i = 0; i < late.Length; i++) late[i] += (float)(0.08 * (rnd.NextDouble() * 2 - 1));
        var rx = new SstvReceiver();
        SstvPicture? got = null;
        rx.Finished += p => got = p;
        var padded = new float[late.Length + 48000 * 8];
        late.CopyTo(padded, 0);
        for (int at = 0; at < padded.Length; at += 4800) rx.AddSamples(padded.AsSpan(at, Math.Min(4800, padded.Length - at)));
        rx.End();
        Assert.NotNull(got);
        Assert.Equal(SstvMode.Martin2, got!.Mode.Mode);
        double psnr = PsnrRows(picture, got.Picture, 61, 2, Math.Min(got.Lines, m.Height - 61) - 2);
        Assert.True(psnr > 22, $"quality {psnr:0.0} dB");
    }

    // ---- a fade: the signal goes for a while, then comes back ----

    private static void Feed(SstvReceiver rx, float[] audio)
    {
        for (int at = 0; at < audio.Length; at += 4800) rx.AddSamples(audio.AsSpan(at, Math.Min(4800, audio.Length - at)));
    }

    /// <summary>Where line <paramref name="line"/> of a picture starts in its sound, in samples.</summary>
    private static int LineSample(SstvModeInfo m, double line) =>
        (int)((SstvModes.VisTime.TotalMilliseconds + (m.IsScottie ? m.SyncMs : 0) + line * m.LineMs) * 48);

    [Theory]
    [InlineData(SstvMode.Scottie2, 70, 30)]
    [InlineData(SstvMode.Martin2, 60, 40)]
    [InlineData(SstvMode.Robot36, 80, 60)]
    [InlineData(SstvMode.PD90, 40, 25)]
    public void A_picture_that_fades_and_comes_back_carries_on_as_one_picture(SstvMode mode, int fadeLine, int fadeLines)
    {
        var m = SstvModes.Get(mode);
        var picture = SstvEncoder.Fit(Pattern(400, 300), m);
        var audio = SstvEncoder.Audio(picture, m);
        // The signal fades out completely for fadeLines lines (well over the 20 that end a picture now).
        Array.Clear(audio, LineSample(m, fadeLine + 0.4), LineSample(m, fadeLine + fadeLines + 0.4) - LineSample(m, fadeLine + 0.4));

        var rx = new SstvReceiver();
        var started = new List<SstvMode>();
        var finished = new List<SstvPicture>();
        int faded = 0, resumedAt = -1;
        rx.Started += s => started.Add(s.Mode);
        rx.Finished += finished.Add;
        rx.Faded += _ => faded++;
        rx.Resumed += line => resumedAt = line;
        var padded = new float[audio.Length + 48000 * 6];
        audio.CopyTo(padded, 24000);
        Feed(rx, padded);
        rx.End();

        Assert.Equal(new[] { mode }, started);            // started once: no second "joined partway" picture
        Assert.Equal(1, faded);
        Assert.InRange(resumedAt, fadeLine + fadeLines, fadeLine + fadeLines + 8);
        var got = Assert.Single(finished);                 // and saved once
        Assert.False(got.JoinedLate);
        Assert.True(got.Complete);
        // Before the fade, and after it, the picture is in its right place.
        int rows = m.Color == SstvColor.PD ? 2 : 1;
        double before = PsnrRows(picture, got.Picture, 0, 2 * rows, (fadeLine - 1) * rows);
        double after = PsnrRows(picture, got.Picture, 0, (fadeLine + fadeLines + 10) * rows, m.Height - 2 * rows);
        Assert.True(before > 24, $"before the fade: {before:0.0} dB");
        Assert.True(after > 24, $"after the fade: {after:0.0} dB");
    }

    [Theory]
    [InlineData(SstvMode.Martin1, -14.0)]
    [InlineData(SstvMode.Martin2, 10.0)]
    [InlineData(SstvMode.Scottie2, -20.0)]
    public void A_picture_whose_senders_timing_jumps_during_a_fade_carries_on_as_one_picture(SstvMode mode, double jumpMs)
    {
        // Seen on the air, Nov 28, 2026: during a fade a Martin 1's lines suddenly came 14 ms early (a hiccup on
        // the sending computer). MMSSTV carried on; RFpix took the rest for a new picture and saved two halves.
        var m = SstvModes.Get(mode);
        var picture = SstvEncoder.Fit(Pattern(400, 300), m);
        var sound = SstvEncoder.Audio(picture, m);
        int fadeLine = 100, fadeLines = 30;
        Array.Clear(sound, LineSample(m, fadeLine + 0.4), LineSample(m, fadeLine + fadeLines + 0.4) - LineSample(m, fadeLine + 0.4));
        // The jump, in the middle of the fade: sound taken out (early) or silence put in (late).
        int at = LineSample(m, fadeLine + fadeLines / 2), n = (int)Math.Round(Math.Abs(jumpMs) * 48);
        var audio = jumpMs < 0 ? sound[..at].Concat(sound[(at + n)..]).ToArray() : sound[..at].Concat(new float[n]).Concat(sound[at..]).ToArray();

        var rx = new SstvReceiver();
        var started = new List<SstvMode>();
        var finished = new List<SstvPicture>();
        rx.Started += s => started.Add(s.Mode);
        rx.Finished += finished.Add;
        var padded = new float[audio.Length + 48000 * 6];
        audio.CopyTo(padded, 24000);
        Feed(rx, padded);
        rx.End();

        Assert.Equal(new[] { mode }, started);   // no second "joined partway" picture
        var got = Assert.Single(finished);
        Assert.True(got.Complete);
        // After the fade the picture is in its right place, on the sender's new timing.
        double before = PsnrRows(picture, got.Picture, 0, 2, fadeLine - 1);
        double after = PsnrRows(picture, got.Picture, 0, fadeLine + fadeLines + 10, m.Height - 2);
        Assert.True(before > 24, $"before the fade: {before:0.0} dB");
        Assert.True(after > 24, $"after the fade: {after:0.0} dB");
    }

    [Fact]
    public void A_picture_whose_signal_never_comes_back_is_saved_at_its_planned_end()
    {
        var m = SstvModes.Get(SstvMode.Robot36);   // 36 seconds
        var audio = SstvEncoder.Audio(SstvEncoder.Fit(Pattern(320, 240), m), m);
        var rx = new SstvReceiver();
        SstvPicture? got = null;
        rx.Finished += p => got = p;
        Feed(rx, audio.AsSpan(0, LineSample(m, 100)).ToArray());
        Feed(rx, new float[48000 * 8]);            // 8 s of nothing: past the 20 lines (3 s), not yet its end
        Assert.Null(got);
        Assert.True(rx.Waiting);
        Assert.Equal(SstvMode.Robot36, rx.Receiving!.Mode);
        Feed(rx, new float[48000 * 25]);           // past where it would have ended
        Assert.NotNull(got);
        Assert.False(rx.Waiting);
        Assert.Null(rx.Receiving);
        Assert.False(got!.Complete);
        Assert.InRange(got.Lines, 100, 125);
    }

    [Fact]
    public void A_new_picture_while_one_waits_saves_the_waiting_one_first()
    {
        var robot = SstvModes.Get(SstvMode.Robot36);
        var martin = SstvModes.Get(SstvMode.Martin2);
        var rx = new SstvReceiver();
        var finished = new List<SstvMode>();
        rx.Finished += p => finished.Add(p.Mode.Mode);
        Feed(rx, SstvEncoder.Audio(SstvEncoder.Fit(Pattern(320, 240), robot), robot).AsSpan(0, LineSample(robot, 100)).ToArray());
        Feed(rx, new float[48000 * 5]);
        Assert.True(rx.Waiting);
        Feed(rx, SstvEncoder.Audio(SstvEncoder.Fit(Pattern(320, 256), martin), martin));   // with its VIS code
        Feed(rx, new float[48000 * 3]);
        rx.End();
        Assert.Equal(new[] { SstvMode.Robot36, SstvMode.Martin2 }, finished);
    }

    [Fact]
    public void Two_stations_sending_at_once_give_both_pictures()
    {
        // "Doubling": a Robot 36 starts, with its VIS code, at line 100 of a Martin 2 that carries on. Before Nov 28,
        // 2026 the Martin 2 just stopped there; MMSSTV carries it on (showing the doubling) and misses the Robot 36's
        // start. Now both are received to their end, and the first says where the other came in.
        var martin = SstvModes.Get(SstvMode.Martin2);
        var robot = SstvModes.Get(SstvMode.Robot36);
        var first = SstvEncoder.Audio(SstvEncoder.Fit(Pattern(320, 256), martin), martin);
        var second = SstvEncoder.Audio(SstvEncoder.Fit(Flat(320, 240, 60, 160, 200), robot), robot);
        // The other station a little louder (6 dB), starting anywhere in a line.
        int at = LineSample(martin, 100.37);
        var both = new float[Math.Max(first.Length, at + second.Length)];
        for (int i = 0; i < first.Length; i++) both[i] += 0.5f * first[i];
        for (int i = 0; i < second.Length; i++) both[at + i] += second[i];

        var rx = new SstvReceiver();
        var started = new List<SstvMode>();
        var finished = new List<SstvPicture>();
        rx.Started += m => started.Add(m.Mode);
        rx.Finished += finished.Add;
        Feed(rx, both);
        Feed(rx, new float[48000 * 3]);
        rx.End();

        Assert.Equal(new[] { SstvMode.Martin2, SstvMode.Robot36 }, started);
        Assert.Equal(2, finished.Count);
        var m2 = finished.Single(p => p.Mode.Mode == SstvMode.Martin2);
        var r36 = finished.Single(p => p.Mode.Mode == SstvMode.Robot36);
        Assert.True(m2.Complete);
        Assert.True(m2.Overlapped);
        Assert.InRange(m2.DoubledAt ?? -1, 95, 106);
        Assert.True(r36.Complete);
        Assert.False(r36.Overlapped);
    }

    [Theory]
    // On 20 m, Nov 28, 2026 (RFpix's "Record each picture"): a Scottie 2 (a car) with a Martin 2 starting on top of
    // it at line 129; MMSSTV showed the doubling, RFpix 0.7.5 stopped the Scottie 2 there. Both stations' syncs
    // carry on until the Scottie 2 ends.
    [InlineData("analog_doubling_scottie2_then_martin2.wav", SstvMode.Scottie2, SstvMode.Martin2, 129)]
    // Also Nov 28: a weak Scottie 2, then a Scottie 2 about 20 dB louder starting at its line 32. The weak one's
    // syncs carry on for at least 10 seconds after (then they're lost under the loud one).
    [InlineData("analog_doubling_weak_scottie2_under_strong.wav", SstvMode.Scottie2, SstvMode.Scottie2, 32)]
    public void Two_stations_sending_at_once_off_the_air_give_both_pictures(string clip, SstvMode firstMode, SstvMode secondMode, int line)
    {
        var audio = RFpix.Audio.WavFile.Read(Path.Combine(Recordings.Folder, "offair", clip)).Samples;
        var rx = new SstvReceiver();
        var started = new List<SstvMode>();
        var finished = new List<SstvPicture>();
        rx.Started += m => started.Add(m.Mode);
        rx.Finished += finished.Add;
        Feed(rx, audio);
        rx.End();

        Assert.Equal(new[] { firstMode, secondMode }, started);
        Assert.Equal(2, finished.Count);
        var first = finished.Single(p => p.Overlapped);
        var second = finished.Single(p => !p.Overlapped);
        Assert.Equal(firstMode, first.Mode.Mode);
        Assert.True(first.Complete);
        Assert.InRange(first.DoubledAt ?? -1, line - 4, line + 4);
        Assert.Equal(secondMode, second.Mode.Mode);
        Assert.True(second.Complete);
        Assert.Equal(second.Mode.Height, second.Lines);
    }

    [Fact]
    public void Voice_talking_over_a_weak_picture_isnt_taken_for_VIS_codes()
    {
        // On 20 m, Dec 5, 2026 (Dan's 08:39 recording): KB3RCO's weak Scottie 2 with someone talking over it. RFpix 0.8.0
        // read the voice as VIS codes (PD 240, Scottie DX and B/W 12 in these 80 seconds; 7 in the whole recording):
        // each started a picture of noise and cut the Scottie 2 off.
        var audio = RFpix.Audio.WavFile.Read(Path.Combine(Recordings.Folder, "offair", "analog_voice_over_weak_scottie2.wav")).Samples;
        var rx = new SstvReceiver();
        var started = new List<SstvMode>();
        var finished = new List<SstvPicture>();
        rx.Started += m => started.Add(m.Mode);
        rx.Finished += finished.Add;
        Feed(rx, audio);
        rx.End();

        Assert.Equal(new[] { SstvMode.Scottie2 }, started);
        var picture = Assert.Single(finished);
        Assert.True(picture.Complete);
    }

    [Theory]
    // A real code's bits sit on their tones (here 20 Hz low, as the leader says); voice's sit anywhere between.
    [InlineData(new[] { 1080.0, 1285, 1280, 1085, 1275, 1090, 1280, 1285 }, -20, true)]
    [InlineData(new[] { 1155.0, 1230, 1215, 1365, 1205, 1185, 1180, 1180 }, 5, false)]   // "PD 240", Dec 5
    public void A_VIS_codes_bits_must_sit_on_their_tones(double[] bits, double offset, bool accepted) =>
        Assert.Equal(accepted, SstvReceiver.BitSpread(bits, offset) <= SstvReceiver.MaxBitSpread);

    [Fact]
    public void A_louder_station_whose_VIS_code_was_lost_doesnt_cut_the_first_picture_short()
    {
        // On 20 m, Dec 5, 2026 (RFpix's "Record each picture"): N3CHX's Scottie 1, with K1LNF's Scottie 2 starting on
        // top of it about 16 s in, louder, its VIS code lost under the Scottie 1. RFpix 0.8.0 lost the Scottie 1's
        // syncs, waited, found the Scottie 2 from its syncs and cut the Scottie 1 off at line 75; MMSSTV kept it whole.
        var audio = RFpix.Audio.WavFile.Read(Path.Combine(Recordings.Folder, "offair", "analog_doubling_late_scottie2_over_scottie1.wav")).Samples;
        var rx = new SstvReceiver();
        var started = new List<(SstvMode, bool)>();
        var finished = new List<SstvPicture>();
        rx.Started += m => started.Add((m.Mode, rx.ReceivingLate));
        rx.Finished += finished.Add;
        Feed(rx, audio);
        rx.End();

        Assert.Equal(new[] { (SstvMode.Scottie1, false), (SstvMode.Scottie2, true) }, started);
        Assert.Equal(2, finished.Count);
        var first = finished.Single(p => p.Overlapped);
        Assert.Equal(SstvMode.Scottie1, first.Mode.Mode);
        Assert.True(first.Complete);
        Assert.InRange(first.DoubledAt ?? -1, 30, 80);   // its doubling counted from where its syncs went
        var second = finished.Single(p => !p.Overlapped);
        Assert.Equal(SstvMode.Scottie2, second.Mode.Mode);
        Assert.True(second.JoinedLate);
        Assert.True(second.Lines > 200);
    }

    [Fact]
    public void A_picture_whose_sender_stopped_when_another_started_is_kept_as_far_as_it_was_sent()
    {
        // The usual case on a net: one station stops partway, the next starts with its VIS code.
        var martin = SstvModes.Get(SstvMode.Martin2);
        var robot = SstvModes.Get(SstvMode.Robot36);
        var first = SstvEncoder.Audio(SstvEncoder.Fit(Pattern(320, 256), martin), martin);
        var second = SstvEncoder.Audio(SstvEncoder.Fit(Flat(320, 240, 60, 160, 200), robot), robot);
        var rx = new SstvReceiver();
        var finished = new List<SstvPicture>();
        rx.Finished += finished.Add;
        Feed(rx, first.AsSpan(0, LineSample(martin, 100)).ToArray());
        Feed(rx, second);
        Feed(rx, new float[48000 * 3]);
        rx.End();

        Assert.Equal(new[] { SstvMode.Martin2, SstvMode.Robot36 }, finished.Select(p => p.Mode.Mode));
        Assert.False(finished[0].Complete);
        Assert.Null(finished[0].DoubledAt);   // its syncs didn't carry on: not doubling
        Assert.InRange(finished[0].Lines, 90, 104);
        Assert.True(finished[1].Complete);
    }

    [Fact]
    public void The_same_mode_coming_back_off_the_beat_is_a_new_picture()
    {
        // Another station's Martin 2, joined partway, during the wait: its lines don't fall on the
        // waiting picture's beat, so it isn't drawn into it.
        var m = SstvModes.Get(SstvMode.Martin2);
        var first = SstvEncoder.Audio(SstvEncoder.Fit(Pattern(320, 256), m), m);
        var other = SstvEncoder.Audio(SstvEncoder.Fit(Flat(320, 256, 200, 40, 40), m), m);
        var rx = new SstvReceiver();
        var started = new List<bool>();
        var finished = new List<SstvPicture>();
        int resumed = 0;
        rx.Started += _ => started.Add(rx.ReceivingLate);
        rx.Finished += finished.Add;
        rx.Resumed += _ => resumed++;
        Feed(rx, first.AsSpan(0, LineSample(m, 80)).ToArray());
        // Half a line off the waiting picture's beat (plus 30 lines of quiet), then the other picture from its line 150.
        Feed(rx, new float[(int)((30.5 * m.LineMs) * 48)]);
        Feed(rx, other.AsSpan(LineSample(m, 150.3)).ToArray());
        Feed(rx, new float[48000 * 6]);
        rx.End();
        Assert.Equal(0, resumed);
        Assert.Equal(new[] { false, true }, started);   // the first with its VIS code, then a new one joined partway
        Assert.Equal(2, finished.Count);
        Assert.False(finished[0].Complete);
        Assert.True(finished[1].JoinedLate);
    }

    // ---- no new picture while a digital one arrives ----

    [Fact]
    public void While_held_no_picture_starts_but_one_already_arriving_carries_on()
    {
        // (Set by the Receive tab while a digital transmission arrives, and for 10 s after: its sound
        // once looked like a Robot 72 picture, Nov 20, 2026.)
        var m = SstvModes.Get(SstvMode.Robot36);
        var audio = SstvEncoder.Audio(Flat(320, 240, 200, 30, 90), m);
        var quiet = new float[48000];

        var held = new SstvReceiver { HoldNewPictures = true };
        int starts = 0;
        held.Started += _ => starts++;
        Feed(held, quiet.Concat(audio).Concat(quiet).ToArray());
        Assert.Equal(0, starts);   // neither by its VIS code nor by its syncs

        var rx = new SstvReceiver();
        SstvPicture? got = null;
        rx.Finished += p => got = p;
        int half = audio.Length / 2;
        Feed(rx, quiet.Concat(audio[..half]).ToArray());
        Assert.NotNull(rx.Receiving);
        rx.HoldNewPictures = true;   // a digital signal heard part-way: the picture already arriving goes on
        Feed(rx, audio[half..].Concat(quiet).ToArray());
        Assert.NotNull(got);
        Assert.True(got!.Complete);
    }

    // ---- keeping up on a slower computer ----

    [Fact]
    public void A_long_picture_costs_little_to_receive()
    {
        // The slant was worked out again from every sync for each sound sample taken in, so the work grew as the
        // picture went on, and KA9SQQ's laptop fell up to 30 s behind (Jan 1, 2027). The memory it took shows it:
        // 18 GB for a Martin 1 then, a fraction of one now.
        var m = SstvModes.Get(SstvMode.Martin1);
        var audio = SstvEncoder.Audio(SstvEncoder.Fit(Pattern(320, 256), m), m);
        long before = GC.GetAllocatedBytesForCurrentThread();
        var got = Receive(audio, out _);
        long used = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(got!.Complete);
        Assert.True(used < 1_000_000_000, $"{used / 1e9:0.0} GB of memory was taken and given back");
    }
}
