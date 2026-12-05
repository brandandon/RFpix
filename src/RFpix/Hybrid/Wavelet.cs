// Wavelet.cs - for the hybrid prototype: the CDF 9/7 wavelet transform (the one JPEG 2000 uses), in two
// dimensions, several levels deep. It splits a picture into a small version of itself (top left) and
// bands of detail, coarse to fine: a natural fit for sending the important parts first and best.
//
// Each band is scaled so that an error of a given size in it makes the same size of error in the picture
// (worked out once per picture size, by putting a single value in each band and transforming back), so the
// hybrid's sums about how to share the power stay right.

namespace RFpix.Hybrid;

public static class Wavelet
{
    private const double A = -1.586134342059924, B = -0.052980118572961, G = 0.882911075530934, D = 0.443506852043971, K = 1.230174104914001;

    /// <summary>How many levels this size allows (each halves both sides), up to 5.</summary>
    public static int Levels(int w, int h)
    {
        int l = 0;
        while (l < 5 && (w >> (l + 1)) << (l + 1) == w && (h >> (l + 1)) << (l + 1) == h && (w >> (l + 1)) >= 8 && (h >> (l + 1)) >= 8) l++;
        return l;
    }

    public static double[] Forward(double[] x, int w, int h)
    {
        var c = Raw(x, w, h, forward: true);
        var n = Norms(w, h);
        for (int i = 0; i < c.Length; i++) c[i] *= n[i];
        return c;
    }

    public static double[] Inverse(double[] c, int w, int h)
    {
        var n = Norms(w, h);
        var u = new double[c.Length];
        for (int i = 0; i < c.Length; i++) u[i] = c[i] / n[i];
        return Raw(u, w, h, forward: false);
    }

    private static double[] Raw(double[] input, int w, int h, bool forward)
    {
        var x = (double[])input.Clone();
        int levels = Levels(w, h);
        var line = new double[Math.Max(w, h)];
        if (forward)
            for (int l = 0; l < levels; l++) Level(x, w, w >> l, h >> l, line, true);
        else
            for (int l = levels - 1; l >= 0; l--) Level(x, w, w >> l, h >> l, line, false);
        return x;
    }

    /// <summary>One level on the top-left cw x ch part of a picture w wide: rows then columns (or back).</summary>
    private static void Level(double[] x, int w, int cw, int ch, double[] line, bool forward)
    {
        if (forward)
        {
            for (int y = 0; y < ch; y++) { for (int i = 0; i < cw; i++) line[i] = x[y * w + i]; Lift(line, cw, true); for (int i = 0; i < cw; i++) x[y * w + i] = line[i]; }
            for (int i = 0; i < cw; i++) { for (int y = 0; y < ch; y++) line[y] = x[y * w + i]; Lift(line, ch, true); for (int y = 0; y < ch; y++) x[y * w + i] = line[y]; }
        }
        else
        {
            for (int i = 0; i < cw; i++) { for (int y = 0; y < ch; y++) line[y] = x[y * w + i]; Lift(line, ch, false); for (int y = 0; y < ch; y++) x[y * w + i] = line[y]; }
            for (int y = 0; y < ch; y++) { for (int i = 0; i < cw; i++) line[i] = x[y * w + i]; Lift(line, cw, false); for (int i = 0; i < cw; i++) x[y * w + i] = line[i]; }
        }
    }

    /// <summary>The 9/7 lifting steps on the first n values (n even), mirrored at the ends; out: the
    /// low half then the high half (or back).</summary>
    private static void Lift(double[] v, int n, bool forward)
    {
        var t = new double[n];
        if (forward)
        {
            Step(v, n, 1, A); Step(v, n, 0, B); Step(v, n, 1, G); Step(v, n, 0, D);
            for (int i = 0; i < n / 2; i++) { t[i] = v[2 * i] / K; t[n / 2 + i] = v[2 * i + 1] * K; }
            Array.Copy(t, v, n);
        }
        else
        {
            for (int i = 0; i < n / 2; i++) { t[2 * i] = v[i] * K; t[2 * i + 1] = v[n / 2 + i] / K; }
            Array.Copy(t, v, n);
            Step(v, n, 0, -D); Step(v, n, 1, -G); Step(v, n, 0, -B); Step(v, n, 1, -A);
        }
    }

    private static void Step(double[] v, int n, int parity, double c)
    {
        for (int i = parity; i < n; i += 2)
        {
            double left = i - 1 >= 0 ? v[i - 1] : v[i + 1];
            double right = i + 1 < n ? v[i + 1] : v[i - 1];
            v[i] += c * (left + right);
        }
    }

    /// <summary>For the published specification's checks: each band's scale, in band order.</summary>
    internal static double[] BandScales(int w, int h)
    {
        var n = Norms(w, h);
        int levels = Levels(w, h);
        var corners = new List<(int X, int Y)> { (0, 0) };
        for (int l = levels; l >= 1; l--) { int bw = w >> l, bh = h >> l; corners.Add((bw, 0)); corners.Add((0, bh)); corners.Add((bw, bh)); }
        return corners.Select(c => n[c.Y * w + c.X]).ToArray();
    }

    private static readonly Dictionary<(int, int), double[]> NormCache = new();

    /// <summary>For every place in the transform, the scale that makes a unit there a unit of error in
    /// the picture: the size of the picture made from a single value in the middle of its band.</summary>
    private static double[] Norms(int w, int h)
    {
        lock (NormCache)
        {
            if (NormCache.TryGetValue((w, h), out var cached)) return cached;
            var n = new double[w * h];
            int levels = Levels(w, h);
            var bands = new List<(int X0, int Y0, int W, int H)> { (0, 0, w >> levels, h >> levels) };
            for (int l = levels; l >= 1; l--)
            {
                int bw = w >> l, bh = h >> l;
                bands.Add((bw, 0, bw, bh)); bands.Add((0, bh, bw, bh)); bands.Add((bw, bh, bw, bh));
            }
            foreach (var (x0, y0, bw, bh) in bands)
            {
                var c = new double[w * h];
                c[(y0 + bh / 2) * w + x0 + bw / 2] = 1;
                var pic = Raw(c, w, h, forward: false);
                double norm = Math.Sqrt(pic.Sum(v => v * v));
                for (int y = y0; y < y0 + bh; y++)
                    for (int x = x0; x < x0 + bw; x++) n[y * w + x] = norm;
            }
            NormCache[(w, h)] = n;
            return n;
        }
    }
}
