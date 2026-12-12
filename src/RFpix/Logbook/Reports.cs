// Reports.cs - the suggested report for RST sent (designed with Dan, Dec 12, 2026), from how their last picture came
// through: always only a suggestion, changed as you like.
//
// Two forms, both for every mode, as Settings > Logging chooses (RSV, P or both, "595 P4"):
//   - RSV, SSTV's long-standing report: Readability 1-5, Signal strength 1-9, Video (picture) quality 1-5;
//   - P1-P5, the picture alone (P5 perfect).
// Digital pictures are judged by the picture itself: HamDRM and RF-FM+ arrive whole and perfect (P5), their signal
// strength from the Quality figure; RF-Hybrid from its estimate (HybridEstimate, as the tests' "about P3"). Analog is
// judged from the signal (how far its tones stood above the noise, and how much of the picture came), a rougher guess
// that's to be tuned against reports on the air.

namespace RFpix.Logbook;

public enum ReportStyle { Both, Rsv, P }

/// <summary>How a picture came through. <paramref name="SnrDb"/>: the signal against the noise (for digital, the Quality
/// figure, over 2.5 kHz; for analog, its tones against the noise in the receiver's narrow filter). <paramref name="P"/>: the
/// picture's quality, 1-5. <paramref name="Share"/>: how much of it arrived (0 to 1).</summary>
public sealed record Signal(double SnrDb, int P, double Share = 1);

public static class Reports
{
    /// <summary>A digital picture (HamDRM, RF-FM+) that arrived whole: perfect, its strength from the Quality (HamDRM
    /// needs about 12 dB, which counts as S5; 24 dB or more is S9).</summary>
    public static Signal Digital(double qualityDb) => new(qualityDb - 12, 5);

    /// <summary>An RF-Hybrid picture: P from its estimate ("P3"), its strength from the Quality.</summary>
    public static Signal Hybrid(double qualityDb, string p) =>
        new(qualityDb, int.TryParse(p.TrimStart('P', 'p'), out int n) ? Math.Clamp(n, 1, 5) : 3);

    /// <summary>An analog picture: its tones' median strength against the noise (dB, narrow filter) and how much arrived.
    /// P: 20 dB or more P5, 13 P4, 8 P3, 4 P2, less P1; one less for a picture cut short before its last quarter.</summary>
    public static Signal Analog(double toneToNoiseDb, double share)
    {
        int p = toneToNoiseDb >= 20 ? 5 : toneToNoiseDb >= 13 ? 4 : toneToNoiseDb >= 8 ? 3 : toneToNoiseDb >= 4 ? 2 : 1;
        if (share < 0.75) p = Math.Max(1, p - 1);
        return new(toneToNoiseDb - 6, p, share);   // its strength on about the digital pictures' scale
    }

    /// <summary>The report, as <paramref name="style"/> asks: "595", "P4" or "595 P4".</summary>
    public static string Suggest(Signal signal, ReportStyle style)
    {
        int v = Math.Clamp(signal.P, 1, 5);
        int r = v >= 4 ? 5 : v + 1;
        int s = (int)Math.Clamp(Math.Round(5 + signal.SnrDb / 3), 1, 9);
        string rsv = $"{r}{s}{v}";
        return style switch { ReportStyle.Rsv => rsv, ReportStyle.P => $"P{v}", _ => $"{rsv} P{v}" };
    }
}
