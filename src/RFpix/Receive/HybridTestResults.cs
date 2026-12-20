// HybridTestResults.cs - RF-Hybrid's test transmissions (tests 18 to 20, 22 and 23; TestTransmissions.Hybrid), as received:
// how close the picture came to the original, and a line in the test log (Test results.csv, the same file and
// columns as the HamDRM and FM tests).
//
// A test is known by the name in its header ("RFPIX-TEST-19"). RFpix carries every test's picture, drawn at
// the speed's own size, so it scores what arrived against it: PSNR (how big the errors are: about 20 dB is rough,
// 30 good, 35 hard to tell apart) and, from that, an estimate of the P report (the P scale's wording, matched by
// eye against the test bench's photos; test pictures with sharp edges score a little lower for the same look).
// The scale was made 4 dB stricter from P2 up on Dec 20, 2026 (Dan, from pictures received on the air on Dec 19: what it
// called P2 he'd call P1, and P3 P2): P5 36 dB and up, P4 30, P3 26, P2 22, P1 13 (before: 32, 26, 22, 18, 13). P1 keeps
// its floor, so a picture that came through whole isn't called P0, nothing usable.
// If the digital part didn't come through there's no header, so which test it was can't be told: that's logged
// too, as an RF-Hybrid transmission of that speed with no picture.

using System.Globalization;
using System.Text.RegularExpressions;
using RFpix.Hybrid;
using RFpix.Imaging;
using RFpix.Send;

namespace RFpix.Receive;

/// <summary>How an RF-Hybrid transmission came through.</summary>
/// <param name="Test">The test it was, if its header came through with a test's name.</param>
/// <param name="FirstShare">How much of it had arrived when the picture first showed (0 to 1), if it did.</param>
public sealed record HybridTestResult(TestTransmission? Test, HybridMode Mode, HybridReception? Reception, double? FirstShare, DateTime Ended)
{
    /// <summary>PSNR of the picture against the test's original, in dB (null if there's no picture or no test).</summary>
    public double? Psnr { get; init; }

    public bool Arrived => Reception?.Picture is not null;

    /// <summary>"P4", from the PSNR (see the top of the file).</summary>
    public static string PLevel(double psnr) => psnr >= 36 ? "P5" : psnr >= 30 ? "P4" : psnr >= 26 ? "P3" : psnr >= 22 ? "P2" : psnr >= 13 ? "P1" : "P0";

    public string Outcome =>
        !Arrived ? "no picture (the digital part didn't come through)"
        : Psnr is double p ? $"picture, {p:0.0} dB PSNR (about {PLevel(p)})" + (FirstShare is double f ? $", first shown at {f * 100:0}%" : "")
        : "picture" + (FirstShare is double f2 ? $", first shown at {f2 * 100:0}%" : "");

    /// <summary>One line for the screen.</summary>
    public string Text
    {
        get
        {
            string which = Test is { } t ? $"Test {t.Number}" : $"RF-Hybrid {Mode.Name}";
            string from = Reception?.Callsign is { Length: > 0 } c ? $" from {c}" : "";
            string quality = Reception is { } r && Arrived ? $"  ·  quality {r.SnrDb:0} dB" : "";
            return $"{which}{from}: {Outcome}{quality}";
        }
    }
}

public static class HybridTestResults
{
    private static readonly Regex TestName = new(@"^RFPIX-TEST-(\d+)$", RegexOptions.IgnoreCase);

    /// <summary>The result of an RF-Hybrid transmission that was one of the tests, or (no picture: the test
    /// can't be told) of any RF-Hybrid transmission that didn't come through. Null for a picture that isn't a test.</summary>
    public static HybridTestResult? Recognise(HybridMode mode, HybridReception? reception, double? firstShare, DateTime ended)
    {
        if (reception?.Picture is not { } picture) return new HybridTestResult(null, mode, reception, null, ended);
        if (TestName.Match(reception.FileName) is not { Success: true } m) return null;
        int number = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        if (TestTransmissions.Hybrid.FirstOrDefault(t => t.Number == number) is not { } test) return null;
        double? psnr = null;
        try
        {
            var original = Pictures.Decode(test.Picture());
            if (original.Width == picture.Width && original.Height == picture.Height) psnr = Psnr(original, picture);
        }
        catch (PictureException) { }
        return new HybridTestResult(test, mode, reception, firstShare, ended) { Psnr = psnr };
    }

    /// <summary>PSNR over red, green and blue, in dB (99 for identical pictures), as the test bench scores.</summary>
    public static double Psnr(DecodedPicture a, DecodedPicture b)
    {
        if (a.Width != b.Width || a.Height != b.Height) throw new ArgumentException("The pictures aren't the same size.");
        double sum = 0;
        long count = 0;
        for (int i = 0; i < a.Bgra.Length; i += 4)
            for (int c = 0; c < 3; c++)
            {
                double d = a.Bgra[i + c] - b.Bgra[i + c];
                sum += d * d;
                count++;
            }
        double mse = sum / Math.Max(count, 1);
        return mse <= 0 ? 99 : 10 * Math.Log10(255.0 * 255.0 / mse);
    }

    /// <summary>Adds a line to the test log (Test results.csv), in the same columns as the other tests.</summary>
    public static void Append(HybridTestResult result, string? path = null)
    {
        var inv = CultureInfo.InvariantCulture;
        var r = result.Reception;
        TestResults.AppendLine(new[]
        {
            result.Ended.ToString("yyyy-MM-dd", inv), result.Ended.ToString("HH:mm:ss", inv),
            result.Test?.Number.ToString(inv) ?? "?", result.Test?.SettingsText ?? "",
            $"RF-Hybrid {result.Mode.Name} ({result.Mode.Width} × {result.Mode.Height})", r?.Callsign ?? "", result.Outcome,
            "", "", r is not null && result.Arrived ? r.SnrDb.ToString("0.0", inv) : "", "", "", "", "",
        }, path);
    }
}
