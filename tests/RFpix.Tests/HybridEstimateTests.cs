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
    // Past the ends: the end points.
    [InlineData(2, -5.0, "P3")]
    [InlineData(1, 40.0, "P4")]
    public void The_P_estimate_follows_the_bench_table(int speed, double qualityDb, string p) =>
        Assert.Equal(p, HybridEstimate.P(HybridMode.Speeds.First(m => m.Id == speed), qualityDb));

    [Fact]
    public void A_better_Quality_never_gives_a_worse_estimate()
    {
        foreach (var mode in HybridMode.Speeds)
        {
            double last = 0;
            for (double q = -5; q <= 30; q += 0.5)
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
