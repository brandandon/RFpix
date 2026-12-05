// PictureQuality.cs - for the HF picture bench: how close a received picture is to the one sent, and a
// small PNG writer so the bench can save what each station would have seen.
//
// Two scores, the ones used to compare picture and video systems:
//   - PSNR (peak signal-to-noise ratio), in dB: how big the errors are, pixel by pixel. About 20 dB is a
//     rough, noisy picture; 25 dB fair; 30 dB good; 35 dB and up hard to tell from the original.
//   - SSIM (structural similarity), 0 to 1: how well edges, textures and shapes survive, closer to what
//     the eye notices. Above about 0.9 looks good; below about 0.5 is badly damaged.

using System.IO.Compression;
using RFpix.Imaging;

namespace RFpix.Tests.Bench;

public static class PictureQuality
{
    /// <summary>PSNR over the red, green and blue of every pixel, in dB (99 for identical pictures).</summary>
    public static double Psnr(DecodedPicture sent, DecodedPicture received)
    {
        Check(sent, received);
        double sum = 0;
        long count = 0;
        for (int i = 0; i < sent.Bgra.Length; i += 4)
            for (int c = 0; c < 3; c++)
            {
                double d = sent.Bgra[i + c] - received.Bgra[i + c];
                sum += d * d;
                count++;
            }
        double mse = sum / count;
        return mse <= 0 ? 99 : 10 * Math.Log10(255.0 * 255.0 / mse);
    }

    /// <summary>SSIM of the brightness, averaged over 8 x 8 windows (every 4 pixels).</summary>
    public static double Ssim(DecodedPicture sent, DecodedPicture received)
    {
        Check(sent, received);
        var a = Luma(sent);
        var b = Luma(received);
        int w = sent.Width, h = sent.Height;
        const double c1 = 0.01 * 255 * 0.01 * 255, c2 = 0.03 * 255 * 0.03 * 255;
        double total = 0;
        int windows = 0;
        for (int y = 0; y + 8 <= h; y += 4)
            for (int x = 0; x + 8 <= w; x += 4)
            {
                double ma = 0, mb = 0;
                for (int j = 0; j < 8; j++)
                    for (int i = 0; i < 8; i++) { ma += a[(y + j) * w + x + i]; mb += b[(y + j) * w + x + i]; }
                ma /= 64; mb /= 64;
                double va = 0, vb = 0, cov = 0;
                for (int j = 0; j < 8; j++)
                    for (int i = 0; i < 8; i++)
                    {
                        double da = a[(y + j) * w + x + i] - ma, db = b[(y + j) * w + x + i] - mb;
                        va += da * da; vb += db * db; cov += da * db;
                    }
                va /= 63; vb /= 63; cov /= 63;
                total += (2 * ma * mb + c1) * (2 * cov + c2) / ((ma * ma + mb * mb + c1) * (va + vb + c2));
                windows++;
            }
        return total / windows;
    }

    /// <summary>The received picture moved to line up with the one sent: an analog receiver often places
    /// the picture a few pixels to one side (or a line or two down), which the eye ignores but the scores
    /// don't. Tries every shift up to 12 pixels across and 4 down, and keeps the closest.</summary>
    public static DecodedPicture Align(DecodedPicture sent, DecodedPicture received, int maxDown = 4)
    {
        Check(sent, received);
        int w = sent.Width, h = sent.Height;
        var a = Luma(sent);
        var b = Luma(received);
        int bestX = 0, bestY = 0;
        double best = double.MaxValue;
        // dy: received row y shows sent row y + dy. For a late start (maxDown large) only shifts down are
        // tried, and only the rows the receiver drew are compared.
        int fromY = maxDown > 4 ? 0 : -4;
        for (int dy = fromY; dy <= maxDown; dy++)
            for (int dx = -12; dx <= 12; dx++)
            {
                double sum = 0;
                int n = 0;
                for (int y = 16; y < h - 16; y += 2)
                {
                    int sy = y + dy;
                    if (sy < 0 || sy >= h) continue;
                    for (int x = 16; x < w - 16; x += 2)
                    {
                        double d = a[sy * w + x] - b[y * w + x + dx];
                        sum += d * d;
                        n++;
                    }
                }
                if (n < 2000) continue;
                sum /= n;
                if (sum < best) { best = sum; bestX = dx; bestY = dy; }
            }
        if (bestX == 0 && bestY == 0) return received;
        var bgra = new byte[received.Bgra.Length];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int o = 4 * (y * w + x);
                int ry = y - bestY;   // the received row that shows sent row y
                if (maxDown > 4 && (ry < 0 || ry >= h)) { bgra[o] = bgra[o + 1] = bgra[o + 2] = 128; bgra[o + 3] = 255; continue; }
                int sx = Math.Clamp(x + bestX, 0, w - 1), sy = Math.Clamp(ry, 0, h - 1);
                Array.Copy(received.Bgra, 4 * (sy * w + sx), bgra, o, 4);
            }
        return new DecodedPicture(w, h, bgra);
    }

    private static double[] Luma(DecodedPicture p)
    {
        var y = new double[p.Width * p.Height];
        for (int i = 0; i < y.Length; i++)
            y[i] = 0.299 * p.Bgra[4 * i + 2] + 0.587 * p.Bgra[4 * i + 1] + 0.114 * p.Bgra[4 * i];
        return y;
    }

    private static void Check(DecodedPicture a, DecodedPicture b)
    {
        if (a.Width != b.Width || a.Height != b.Height) throw new ArgumentException("The pictures aren't the same size.");
    }

    /// <summary>A grey picture of this size (what a station shows when nothing came through).</summary>
    /// <summary>A generous score for analog SSTV: after <see cref="Align"/>, each line is also slid on its
    /// own (up to <paramref name="maxShift"/> pixels either way) to where it best matches the line sent, so
    /// a slanted or jittery picture (a receiver's timing wandering line by line) loses nothing for being out
    /// of place, only for noise and smearing. An upper bound on what better timing could give.</summary>
    public static DecodedPicture AlignRows(DecodedPicture sent, DecodedPicture received, int maxShift = 8)
    {
        Check(sent, received);
        int w = sent.Width, h = sent.Height;
        var a = Luma(sent);
        var b = Luma(received);
        var bgra = new byte[received.Bgra.Length];
        for (int y = 0; y < h; y++)
        {
            int bestX = 0;
            double best = double.MaxValue;
            for (int dx = -maxShift; dx <= maxShift; dx++)
            {
                double sum = 0;
                for (int x = maxShift; x < w - maxShift; x++)
                {
                    double d = a[y * w + x] - b[y * w + x + dx];
                    sum += d * d;
                }
                if (sum < best) { best = sum; bestX = dx; }
            }
            for (int x = 0; x < w; x++)
                Array.Copy(received.Bgra, 4 * (y * w + Math.Clamp(x + bestX, 0, w - 1)), bgra, 4 * (y * w + x), 4);
        }
        return new DecodedPicture(w, h, bgra);
    }

    public static DecodedPicture Blank(int width, int height)
    {
        var bgra = new byte[4 * width * height];
        for (int i = 0; i < bgra.Length; i += 4) { bgra[i] = bgra[i + 1] = bgra[i + 2] = 128; bgra[i + 3] = 255; }
        return new DecodedPicture(width, height, bgra);
    }

    /// <summary>Several pictures side by side, each the same height, with a gap between.</summary>
    public static DecodedPicture SideBySide(IReadOnlyList<DecodedPicture> pictures, int gap = 8)
    {
        int h = pictures.Max(p => p.Height), w = pictures.Sum(p => p.Width) + gap * (pictures.Count - 1);
        var bgra = new byte[4 * w * h];
        for (int i = 3; i < bgra.Length; i += 4) bgra[i] = 255;
        int x0 = 0;
        foreach (var p in pictures)
        {
            for (int y = 0; y < p.Height; y++)
                Array.Copy(p.Bgra, 4 * y * p.Width, bgra, 4 * (y * w + x0), 4 * p.Width);
            x0 += p.Width + gap;
        }
        return new DecodedPicture(w, h, bgra);
    }

    // ---- PNG ----

    /// <summary>The picture as a PNG file (8-bit RGB).</summary>
    public static byte[] Png(DecodedPicture p)
    {
        var raw = new MemoryStream();
        for (int y = 0; y < p.Height; y++)
        {
            raw.WriteByte(0);   // no filter
            for (int x = 0; x < p.Width; x++)
            {
                int i = 4 * (y * p.Width + x);
                raw.WriteByte(p.Bgra[i + 2]); raw.WriteByte(p.Bgra[i + 1]); raw.WriteByte(p.Bgra[i]);
            }
        }
        var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true)) raw.WriteTo(z);

        var file = new MemoryStream();
        file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var header = new byte[13];
        BigEndian(header, 0, (uint)p.Width); BigEndian(header, 4, (uint)p.Height);
        header[8] = 8; header[9] = 2;   // 8 bits, RGB
        Chunk(file, "IHDR", header);
        Chunk(file, "IDAT", packed.ToArray());
        Chunk(file, "IEND", Array.Empty<byte>());
        return file.ToArray();
    }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        var len = new byte[4];
        BigEndian(len, 0, (uint)data.Length);
        s.Write(len);
        var body = new byte[4 + data.Length];
        for (int i = 0; i < 4; i++) body[i] = (byte)type[i];
        data.CopyTo(body, 4);
        s.Write(body);
        var crc = new byte[4];
        BigEndian(crc, 0, Crc(body));
        s.Write(crc);
    }

    private static void BigEndian(byte[] b, int at, uint v)
    {
        b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v;
    }

    private static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(n =>
    {
        uint c = (uint)n;
        for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
        return c;
    }).ToArray();

    private static uint Crc(byte[] data)
    {
        uint crc = 0xFFFFFFFFu;
        foreach (byte b in data) crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return ~crc;
    }
}
