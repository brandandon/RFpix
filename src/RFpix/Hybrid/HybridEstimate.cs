// HybridEstimate.cs - an estimate of an RF-Hybrid picture's P report from the Quality the receiver measures, for
// every picture received (plan item 1, Dan, Dec 4-5, 2026). A test transmission's P is measured, against RFpix's own
// copy of the picture; anyone else's picture has nothing to compare with, so its P is estimated from the Quality,
// using a table made on RFpix-Fast's test bench: for each speed, the picture score (PSNR) photos usually get at each
// Quality, over HF paths from noise only to poor (two echoes, fading), turned into a P report as the manual's table
// does (HybridTestResult.PLevel). Shown as "about P3", the "about" marking it as an estimate. It's made for photos:
// pictures of text or line drawings score about 3 to 5 dB lower for the same look, so may look a step worse.

using RFpix.Receive;

namespace RFpix.Hybrid;

public static class HybridEstimate
{
    // For each speed: (Quality in dB, the PSNR photos usually got there): the medians of 24 pictures at each signal level
    // (six photos, at 640 x 496 and the other sizes: astronaut, coffee, cameraman, Hubble deep field, rocket, coins; over
    // noise only and the Good, Moderate and Poor HF paths), RFpix-Fast's bench, Dec 5, 2026. About 7 in 10 (half to nearly all) of the
    // photos at each level got the P the table gives; the rest were a step either side. Checked against the air: test 18
    // (a test card, 320 x 240) came through W9BED's 6 m signal on Dec 4 at Quality 7-8 dB and 20.1 dB PSNR; the bench
    // gives that card 19-20 dB there (photos about 25: the card's sharp bars and text score lower for the same look).
    //
    // Below 0 dB (Dec 13, 2026): the Dec 5 table started at about 0 dB and held that point below it, so pictures from
    // weaker signals were estimated about P3 where they measured P1 on the air (KD9DD and K0DJK, 80 m, Dec 12: Quality -6
    // to +3 dB). The same bench, from -8 dB (RFpix-Fast, bench-results/summary-estimate-below0.md), gave the points below
    // 0 dB: photos there get P2. Its test card scored within about 1 dB of the ten test cards received on the air that night
    // (and 5-6 dB below the photos: test cards and text are still estimated a step too high). DD20W's -5.6 dB point (4 of
    // 24 photos arrived) is left out. Below the first point: held.
    private static readonly Dictionary<int, (double Quality, double Psnr)[]> Table = new()
    {
        [1] = [(-3.7, 19.3), (-1.7, 20.3), (0.2, 21.4), (3.2, 23.4), (6.2, 24.9), (9.2, 26.4), (12.1, 27.5), (16.0, 29.0), (19.7, 29.7), (23.8, 30.4)],
        [2] = [(-5.4, 19.4), (-3.5, 20.6), (-1.6, 21.7), (0.4, 23.4), (3.4, 25.1), (6.4, 26.8), (9.4, 28.5), (12.3, 29.8), (16.1, 30.9), (19.9, 32.1), (24.0, 33.6)],
        [3] = [(-5.7, 16.9), (-3.4, 18.9), (-1.6, 21.1), (0.3, 22.2), (3.4, 24.4), (6.3, 26.7), (9.3, 28.2), (12.3, 29.8), (16.2, 31.9), (19.9, 33.1), (24.0, 34.3)],
        // The weak-path speeds (0.9.0): their normal speed's row, plus what the weak-path bench (Dec 6-8, 2026) measured them
        // gaining over it at the same Quality (photos that arrived, moderate and poor paths, every run with the decided
        // settings): DD20W +0.8 dB near 0 dB rising to +3.1 at 16; DD60W +1.7 near 0 rising to +2.9 at 16; held past 16.
        [4] = [(-3.2, 20.5), (-1.3, 21.5), (0.2, 22.2), (3.2, 25.0), (6.2, 26.8), (9.2, 28.5), (12.1, 30.1), (16.0, 32.1), (19.7, 32.8), (23.8, 33.5)],
        [5] = [(-5.3, 20.3), (-3.1, 21.7), (-1.1, 23.3), (0.4, 25.1), (3.4, 27.3), (6.4, 28.9), (9.4, 30.5), (12.3, 32.2), (16.1, 33.8), (19.9, 35.0), (24.0, 36.5)],
    };

    /// <summary>The PSNR a photo usually gets at <paramref name="qualityDb"/> (in between the table's points: a straight
    /// line; outside them: the end point).</summary>
    public static double Psnr(HybridMode mode, double qualityDb)
    {
        var points = Table.TryGetValue(mode.Id, out var t) ? t : Table[2];
        if (qualityDb <= points[0].Quality) return points[0].Psnr;
        for (int i = 1; i < points.Length; i++)
        {
            if (qualityDb > points[i].Quality) continue;
            var (q0, p0) = points[i - 1];
            var (q1, p1) = points[i];
            return p0 + (p1 - p0) * (qualityDb - q0) / (q1 - q0);
        }
        return points[^1].Psnr;
    }

    /// <summary>The P report a photo usually gets at <paramref name="qualityDb"/>: "P3", to be shown as "about P3".</summary>
    public static string P(HybridMode mode, double qualityDb) => HybridTestResult.PLevel(Psnr(mode, qualityDb));
}
