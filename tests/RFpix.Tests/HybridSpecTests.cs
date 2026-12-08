// HybridSpecTests.cs - checks that the published description of RF-Hybrid (docs/RF_HYBRID_SPEC.md and the files
// in docs/rf-hybrid) still matches the code. The FCC asks that a new mode's technical details be documented
// publicly; if the signal changes, these tests fail until the spec is brought up to date. The example
// transmission (docs/rf-hybrid/example-320x240.wav) was made by the spec's Python reference transmitter.

using System.Numerics;
using RFpix.Audio;
using RFpix.Hybrid;
using RFpix.Imaging;
using Xunit;

namespace RFpix.Tests;

public class HybridSpecTests
{
    private static string SpecFolder { get; } = FindSpecFolder();

    private static string FindSpecFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RFpix.sln"))) dir = dir.Parent;
        if (dir is null) throw new DirectoryNotFoundException("Couldn't find the RFpix repository folder (RFpix.sln).");
        return Path.Combine(dir.FullName, "docs", "rf-hybrid");
    }

    private static int Quadrant(Complex value)
    {
        int q = (int)Math.Round((value.Phase - Math.PI / 4) / (Math.PI / 2));
        return ((q % 4) + 4) % 4;
    }

    private static HybridMode Speed(int id) => HybridMode.Speeds.First(m => m.Id == id);

    [Fact]
    public void The_published_sync_and_pilot_table_matches()
    {
        var table = File.ReadLines(Path.Combine(SpecFolder, "sync-and-pilots.txt"))
            .Where(line => line.Trim().Length > 0 && !line.StartsWith('#'))
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray())
            .ToList();
        var mode = Speed(2);
        var sync = HybridPicture.SpecSync(mode);
        var pilots = HybridPicture.SpecPilotBase(mode);
        Assert.Equal(Enumerable.Range(7, 51), table.Select(row => row[0]));
        foreach (var row in table)
        {
            Assert.Equal(row[1], Quadrant(sync[row[0]]));
            Assert.Equal(row[2], Quadrant(pilots[row[0]]));
        }
    }

    [Fact]
    public void The_published_speeds_match()
    {
        // The spec's section 6: id, size, data symbols, samples, copies, chunks, blocks, data cells, digital cells.
        var expected = new[]
        {
            (1, 320, 240, 787, 959424, 6, 105, 1, 28332, 8640),
            (2, 640, 496, 2366, 2879488, 8, 384, 1, 85176, 11520),
            (3, 800, 616, 3550, 4319232, 8, 573, 2, 127800, 23040),
            (4, 320, 240, 1576, 1918848, 12, 105, 1, 56736, 17280),     // version 2 (0.9.0): DD20W
            (5, 640, 496, 4734, 5758976, 16, 384, 1, 170424, 23040),    // and DD60W
        };
        var speeds = HybridMode.Speeds.OrderBy(m => m.Id).ToList();
        Assert.Equal(expected, speeds.Select(m => (m.Id, m.Width, m.Height, HybridPicture.DataSymbols(m), HybridPicture.Length(m),
            m.Repeats, HybridPicture.SpecChunks(m).Count, HybridPicture.SpecDigitalBlocks(m), HybridPicture.SpecDataCells(m),
            HybridPicture.SpecDigitalCells(m))));
        Assert.Equal(new[] { 153, 153, 333, 153, 153 }, speeds.Select(HybridPicture.SpecStrengthBytes));
        // Section 6 and 9.1: the fill, 1 except at the weak-path speeds.
        Assert.Equal(new[] { 1, 1, 1, 0.75, 0.75 }, speeds.Select(m => m.Fill));
        // Section 4: the tones, and section 5: the steady pilots.
        Assert.Equal((1024, 192, 7, 57, 32), (HybridShape.Normal.FftSize, HybridShape.Normal.Guard, HybridShape.Normal.FirstCarrier,
            HybridShape.Normal.LastCarrier, HybridShape.Normal.MidPilot));
        Assert.True(HybridPicture.IsPilot(7, 1) && HybridPicture.IsPilot(32, 2) && HybridPicture.IsPilot(57, 3));
        Assert.True(HybridPicture.IsPilot(8, 1) && HybridPicture.IsPilot(12, 1) && !HybridPicture.IsPilot(9, 1));   // (k - 7 - s) mod 4 = 0
    }

    [Fact]
    public void The_published_check_values_match()
    {
        // The spec's section 12.1.
        var random = new Random(9201);
        Assert.Equal(new[] { 2, 2, 0, 1, 1, 1, 1, 1 }, Enumerable.Range(0, 8).Select(_ => random.Next(4)));
        var pilots = HybridPicture.SpecPilotBase(Speed(1));
        Assert.Equal(new[] { 0, 3, 3, 2, 3, 0, 3, 3 }, Enumerable.Range(7, 8).Select(k => Quadrant(pilots[k])));
        string Signs(int id) => string.Concat(HybridPicture.SpecPilotSigns(Speed(id), 32).Select(v => v > 0 ? '+' : '-'));
        Assert.Equal("-++-++++--++-++++-+-+-++-+--++-+", Signs(1));
        Assert.Equal("-------++-+-+++----++-+-+-+-----", Signs(2));
        Assert.Equal("-+-++----+++++++-+-++--+++-++++-", Signs(3));
        Assert.Equal("-+++++---+--++-+-++--++-++--+---", Signs(4));
        Assert.Equal("+-+---+-++-++---+----++++-+---+-", Signs(5));
        Assert.Equal(new[] { 23817, 4450, 12479, 15886, 14923, 10509, 19512, 21817 },
            HybridPicture.SpecCellOrder(HybridPicture.SpecDataCells(Speed(1)))[..8]);
        Assert.Equal(new[] { 16.935572, 8.534116, 8.534116, 4.300482, 4.183367, 4.183367, 2.079256, 1.996812, 1.996812, 0.967216, 1.011286, 1.011286, 0.520218 },
            Wavelet.BandScales(320, 240).Select(v => Math.Round(v, 6)));
        Assert.Equal(new[] { (0, 0, 20, 0, 15), (0, 20, 40, 0, 15), (0, 0, 20, 15, 30), (0, 20, 40, 15, 30), (0, 40, 80, 0, 30), (0, 0, 40, 30, 60) },
            HybridPicture.SpecChunks(Speed(1)).Take(6));
        Assert.Equal(new[] { 0, 20, 22, 40 }, new[] { 1e-10, 1, 2, 1000 }.Select(HybridPicture.SpecStrength));
        Assert.Equal(new byte[] { 0, 26, 178, 186, 147, 124, 219, 124, 236, 147, 170, 235 },
            HybridPicture.SpecPack(new[] { 10, 12, 0, 0, 11, 40, 9, 0 }, new[] { 0, 0, 0, 0, 1, 1, 1, 1 }));
        Assert.Equal(new[] { 14, 27, 3, 1, 12, 12, 37, 16, 0, 0 }, HybridPicture.SpecCharacters("n0call/p", 10));
    }

    /// <summary>The spec's section 12.3: 320 x 240, pixel (x, y) = (x, y, x + y) mod 256 as red, green, blue.</summary>
    private static DecodedPicture ExamplePicture()
    {
        var bgra = new byte[320 * 240 * 4];
        for (int y = 0; y < 240; y++)
            for (int x = 0; x < 320; x++)
            {
                int o = 4 * (y * 320 + x);
                bgra[o] = (byte)((x + y) % 256); bgra[o + 1] = (byte)(y % 256); bgra[o + 2] = (byte)(x % 256); bgra[o + 3] = 255;
            }
        return new DecodedPicture(320, 240, bgra);
    }

    [Fact]
    public void The_example_transmission_is_RFpixs_own_sound_and_RFpix_receives_it()
    {
        var mode = Speed(1);
        var picture = ExamplePicture();
        Assert.Equal(new[] { -693, 407, -405 }, HybridPicture.SpecAverages(picture, mode));
        var ours = HybridPicture.Transmit(picture, mode, "N0CALL", "example");
        var file = WavFile.Read(Path.Combine(SpecFolder, "example-320x240.wav"));
        Assert.Equal(48000, file.SampleRate);
        Assert.Equal(959424, file.Samples.Length);
        Assert.Equal(959424, ours.Length);
        // The file is the reference transmitter's (Python) at RFpix's level, as 16-bit samples: the same sound to within
        // the 16-bit rounding (half a step, 1/65536 of full scale) and a little float rounding.
        double worst = 0;
        for (int i = 0; i < ours.Length; i++) worst = Math.Max(worst, Math.Abs(ours[i] - file.Samples[i]));
        Assert.True(worst < 2.0 / 32768, $"the example differs from RFpix's sound by up to {worst}");

        var r = HybridPicture.Receive(file.Samples, mode);
        Assert.NotNull(r.Picture);
        Assert.Equal("N0CALL", r.Callsign);
        Assert.Equal("EXAMPLE", r.FileName);
        Assert.True(RFpix.Tests.Bench.PictureQuality.Psnr(picture, r.Picture!) > 30);
    }
}
