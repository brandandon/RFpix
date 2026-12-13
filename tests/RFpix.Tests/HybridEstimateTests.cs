// HybridEstimateTests.cs - the estimate of an RF-Hybrid picture's P report from its Quality (Hybrid/HybridEstimate.cs).

using RFpix.Hybrid;
using Xunit;

namespace RFpix.Tests;

public class HybridEstimateTests
{
    [Theory]
    // At the bench's points (photos).
    [InlineData(1, 0.0, "P2")]
    [InlineData(1, 8.0, "P3")]
    [InlineData(1, 16.0, "P4")]
    [InlineData(2, 0.0, "P3")]
    [InlineData(2, 8.0, "P4")]
    [InlineData(2, 22.0, "P5")]
    [InlineData(3, 4.0, "P3")]
    [InlineData(3, 12.0, "P4")]
    [InlineData(3, 24.0, "P5")]
    // Below 0 dB (Dec 13, 2026): P2, not the P3 the first table held down there.
    [InlineData(2, -5.0, "P2")]
    [InlineData(1, -2.0, "P2")]
    [InlineData(3, -5.7, "P1")]
    // Past the ends: the end points.
    [InlineData(2, -12.0, "P2")]
    [InlineData(1, 40.0, "P4")]
    public void The_P_estimate_follows_the_bench_table(int speed, double qualityDb, string p) =>
        Assert.Equal(p, HybridEstimate.P(HybridMode.Speeds.First(m => m.Id == speed), qualityDb));

    [Theory]
    // What K0DJK's and KD9DD's RFpix said on 80 m, Dec 12, 2026 ("about P3"), against what photos get there now. The test
    // cards themselves measured P1 (14-17 dB): text scores 5-6 dB below photos.
    [InlineData(4, -6.2, "P2")]   // DD20W, test 22 at KD9DD
    [InlineData(4, -5.4, "P2")]
    [InlineData(5, -3.7, "P2")]   // DD60W, test 23
    [InlineData(3, -1.7, "P2")]   // DD90, test 20 (both ends)
    [InlineData(2, 0.1, "P3")]    // DD60, test 19 at K0DJK
    public void The_weak_pictures_of_the_Dec_12_test_are_estimated_P2_not_P3(int speed, double qualityDb, string p) =>
        Assert.Equal(p, HybridEstimate.P(HybridMode.Speeds.First(m => m.Id == speed), qualityDb));

    [Fact]
    public void A_better_Quality_never_gives_a_worse_estimate()
    {
        foreach (var mode in HybridMode.Speeds)
        {
            double last = 0;
            for (double q = -10; q <= 30; q += 0.5)
            {
                double psnr = HybridEstimate.Psnr(mode, q);
                Assert.True(psnr >= last, $"{mode.Name}: {psnr:0.0} dB at Quality {q} after {last:0.0}");
                last = psnr;
            }
        }
    }

    [Fact]
    public void In_between_the_points_it_takes_a_straight_line()
    {
        var mode = HybridMode.Speeds.First(m => m.Id == 2);
        Assert.Equal((25.1 + 26.8) / 2, HybridEstimate.Psnr(mode, (3.4 + 6.4) / 2), 6);
    }
}
