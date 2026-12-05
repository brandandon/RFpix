// BaseLayer.cs - for the hybrid prototype: the small digital "base" picture under the analog detail.
//
// The picture's wavelet frequencies (Wavelet.cs) are rounded to steps of one size (the "step"; bigger
// steps, fewer bytes), and the whole numbers that result are packed tightly with an adaptive range
// coder (the kind of packing LZMA and modern video codecs use): most are 0, especially in the fine
// detail, and the coder learns how likely 0 is in each band, next to which neighbours, so those cost a
// fraction of a bit each. The step is chosen so the result fills the bytes the mode has for it.
//
// Sender and receiver both know the rounded values exactly (the digital part either arrives or the
// picture isn't shown), so the analog part sends just what the rounding left out.

namespace RFpix.Hybrid;

public static class BaseLayer
{
    /// <summary>The step that fits <paramref name="planes"/> (each plane's wavelet frequencies, with its
    /// size) into <paramref name="bytes"/>, as the 16-bit code sent, and the packed bytes.</summary>
    public static (int StepCode, byte[] Data) Encode(IReadOnlyList<(double[] Freq, int W, int H)> planes, int bytes)
    {
        // A bigger step always means fewer bytes, so search for the smallest step that fits.
        int lo = 0, hi = 65535;
        byte[]? best = null;
        int bestCode = hi;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            var data = Pack(planes, Step(mid));
            if (data.Length <= bytes) { best = data; bestCode = mid; hi = mid - 1; }
            else lo = mid + 1;
        }
        best ??= Pack(planes, Step(65535));
        var padded = new byte[bytes];
        Array.Copy(best, padded, Math.Min(best.Length, bytes));
        return (bestCode, padded);
    }

    /// <summary>The step a 16-bit code stands for: 2^((code - 32768) / 1024), from tiny to huge.</summary>
    public static double Step(int code) => Math.Pow(2, (code - 32768) / 1024.0);

    /// <summary>Each plane's frequencies as the base picture has them (the rounded values, back to size).</summary>
    public static double[][] Decode(byte[] data, int stepCode, IReadOnlyList<(int W, int H)> sizes)
    {
        double step = Step(stepCode);
        var q = Code(data, sizes, null);
        return q.Select(p => p.Select(v => v * step).ToArray()).ToArray();
    }

    /// <summary>The rounded whole numbers themselves, plane by plane (times the step: the frequencies).</summary>
    public static int[][] Values(byte[] data, IReadOnlyList<(int W, int H)> sizes) => Code(data, sizes, null);

    /// <summary>What a rounded value tells about the frequency it came from: its middle, and how far off
    /// that may be (as a variance). A 0 says only "small": no more than the frequency's own spread.</summary>
    public static (double Mean, double Variance) Prior(int q, double step, double spread)
    {
        if (q == 0) return (0, Math.Min(spread, 1.3 * step * 1.3 * step / 12));
        double middle = (Math.Abs(q) + 0.15) * step;
        return (q < 0 ? -middle : middle, step * step / 12);
    }

    /// <summary>The frequencies the base picture has, from the original ones (for the sender, to work out
    /// what's left for the analog part).</summary>
    public static double[][] Rounded(IReadOnlyList<(double[] Freq, int W, int H)> planes, int stepCode)
    {
        double step = Step(stepCode);
        return planes.Select(p => p.Freq.Select(v => Quantize(v, step) * step).ToArray()).ToArray();
    }

    private static int Quantize(double v, double step)
    {
        // Rounded down a little (a "dead zone"): small values become 0, which costs least.
        int q = (int)Math.Floor(Math.Abs(v) / step + 0.35);
        return v < 0 ? -q : q;
    }

    private static byte[] Pack(IReadOnlyList<(double[] Freq, int W, int H)> planes, double step)
    {
        var q = planes.Select(p => p.Freq.Select(v => Quantize(v, step)).ToArray()).ToArray();
        var output = new List<byte>();
        Code(null, planes.Select(p => (p.W, p.H)).ToList(), q, output);
        return output.ToArray();
    }

    /// <summary>Packs (with <paramref name="values"/>) or unpacks (from <paramref name="data"/>) every
    /// plane's whole numbers, band by band, coarse to fine, each band row by row.</summary>
    private static int[][] Code(byte[]? data, IReadOnlyList<(int W, int H)> sizes, int[][]? values, List<byte>? output = null)
    {
        bool packing = values is not null;
        var enc = packing ? new RangeEncoder(output!) : null;
        var dec = packing ? null : new RangeDecoder(data!);
        var result = new int[sizes.Count][];
        var probs = new Dictionary<int, ushort[]>();
        ushort[] P(int context, int size)
        {
            if (!probs.TryGetValue(context, out var p)) { p = Enumerable.Repeat((ushort)1024, size).ToArray(); probs[context] = p; }
            return p;
        }
        int Bit(ushort[] p, int i, int bit) => packing ? enc!.Bit(ref p[i], bit) : dec!.Bit(ref p[i]);
        int Direct(int bit) => packing ? enc!.Direct(bit) : dec!.Direct();

        for (int plane = 0; plane < sizes.Count; plane++)
        {
            var (w, h) = sizes[plane];
            var q = packing ? values![plane] : new int[w * h];
            int levels = Wavelet.Levels(w, h);
            var bands = new List<(int X0, int Y0, int W, int H, int Level)> { (0, 0, w >> levels, h >> levels, 0) };
            for (int l = levels; l >= 1; l--)
            {
                int bw = w >> l, bh = h >> l, lv = levels - l + 1;
                bands.Add((bw, 0, bw, bh, lv)); bands.Add((0, bh, bw, bh, lv)); bands.Add((bw, bh, bw, bh, lv));
            }
            foreach (var (x0, y0, bw, bh, lv) in bands)
            {
                int cls = (plane == 0 ? 0 : 1) * 16 + lv;
                var zero = P(cls * 8 + 0, 3);                  // "is it 0?", by how many neighbours aren't
                var size = P(cls * 8 + 1, 16);                 // how big, step by step
                for (int y = y0; y < y0 + bh; y++)
                    for (int x = x0; x < x0 + bw; x++)
                    {
                        int n = (x > x0 && q[y * w + x - 1] != 0 ? 1 : 0) + (y > y0 && q[(y - 1) * w + x] != 0 ? 1 : 0);
                        int v = q[y * w + x];
                        int nz = Bit(zero, n, v != 0 ? 1 : 0);
                        if (nz == 0) { q[y * w + x] = 0; continue; }
                        int sign = Direct(v < 0 ? 1 : 0);
                        // Size - 1: one "more?" bit per step up to 15, then the rest as plain bits (Exp-Golomb).
                        int m = Math.Abs(v) - 1, k = 0;
                        while (k < 15)
                        {
                            int more = Bit(size, k, m > k ? 1 : 0);
                            if (more == 0) break;
                            k++;
                        }
                        if (k == 15)
                        {
                            int rest = packing ? m - 15 : 0, bits = 0;
                            if (packing) while ((rest + 1) >> (bits + 1) != 0) bits++;
                            // How many bits (unary), then the bits.
                            int nb = 0;
                            while (true) { int b = Direct(nb < bits ? 1 : 0); if (b == 0) break; nb++; }
                            int val = 1;
                            for (int i = nb - 1; i >= 0; i--) val = val << 1 | Direct(((rest + 1) >> i) & 1);
                            m = 15 + val - 1;
                        }
                        else m = k;
                        q[y * w + x] = sign == 1 ? -(m + 1) : m + 1;
                    }
            }
            result[plane] = q;
        }
        enc?.Flush();
        return result;
    }

    /// <summary>LZMA's binary range coder: 11-bit probabilities, adapting by 1/32 a time.</summary>
    internal sealed class RangeEncoder
    {
        private readonly List<byte> _out;
        private ulong _low;
        private uint _range = 0xFFFFFFFF;
        private byte _cache;
        private long _cacheSize = 1;

        public RangeEncoder(List<byte> output) => _out = output;

        public int Bit(ref ushort p, int bit)
        {
            uint bound = (_range >> 11) * p;
            if (bit == 0) { _range = bound; p += (ushort)((2048 - p) >> 5); }
            else { _low += bound; _range -= bound; p -= (ushort)(p >> 5); }
            while (_range < (1u << 24)) { _range <<= 8; ShiftLow(); }
            return bit;
        }

        public int Direct(int bit)
        {
            _range >>= 1;
            if (bit != 0) _low += _range;
            while (_range < (1u << 24)) { _range <<= 8; ShiftLow(); }
            return bit;
        }

        public void Flush() { for (int i = 0; i < 5; i++) ShiftLow(); }

        private void ShiftLow()
        {
            if ((uint)_low < 0xFF000000u || (_low >> 32) != 0)
            {
                byte temp = _cache;
                do { _out.Add((byte)(temp + (byte)(_low >> 32))); temp = 0xFF; } while (--_cacheSize != 0);
                _cache = (byte)((uint)_low >> 24);
            }
            _cacheSize++;
            _low = (uint)_low << 8;
        }
    }

    internal sealed class RangeDecoder
    {
        private readonly byte[] _in;
        private int _pos;
        private uint _range = 0xFFFFFFFF, _code;

        public RangeDecoder(byte[] input)
        {
            _in = input;
            for (int i = 0; i < 5; i++) _code = _code << 8 | Next();
        }

        private byte Next() => _pos < _in.Length ? _in[_pos++] : (byte)0;

        public int Bit(ref ushort p)
        {
            uint bound = (_range >> 11) * p;
            int bit;
            if (_code < bound) { _range = bound; p += (ushort)((2048 - p) >> 5); bit = 0; }
            else { _code -= bound; _range -= bound; p -= (ushort)(p >> 5); bit = 1; }
            while (_range < (1u << 24)) { _range <<= 8; _code = _code << 8 | Next(); }
            return bit;
        }

        public int Direct()
        {
            _range >>= 1;
            int bit = 0;
            if (_code >= _range) { _code -= _range; bit = 1; }
            while (_range < (1u << 24)) { _range <<= 8; _code = _code << 8 | Next(); }
            return bit;
        }
    }
}
