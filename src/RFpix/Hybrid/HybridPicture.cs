// HybridPicture.cs - RF-Hybrid, RFpix's HF picture mode: half analog and half digital (built on RFpix-Fast's
// bench from Nov 20, 2026; on the air since Nov 29; public from RFpix 0.8.0), first drawn up as a
// prototype (RFpix Hybrid Mode Ideas, decided Nov 20, 2026).
//
// The idea (from MIT's "SoftCast"): a picture squeezed like a JPEG, but with the detail sent as analog
// levels, so a weaker signal gives a grainier picture instead of no picture.
//   - The picture is turned into brightness and colour (the colour at half size, as JPEG does), and each
//     of the three is turned into its frequencies with a DCT over the whole picture: a few big numbers for
//     the broad shapes, many small ones for the fine detail.
//   - The frequencies are grouped in small rectangles ("chunks"). How strong each chunk is goes out as
//     DIGITAL data (error-corrected, very tough); so does the picture's average brightness and colour.
//   - The chunks themselves go out as ANALOG levels on the tones of an OFDM signal: each number scaled
//     (weak chunks boosted, strong ones held back, the best split of power for this), two numbers to a
//     tone (its real and imaginary parts). The weakest chunks don't fit and aren't sent.
//   - The receiver measures the path on known pilot tones, reads the digital part, then makes its best
//     guess of each number from what arrived, given how noisy that tone was (a faded tone's numbers are
//     trusted less), and turns the frequencies back into a picture.
// Noise makes every number a little wrong, so the picture gets grainier as the signal weakens, the
// way analog SSTV does, but without sending every pixel line by line.
//
// The signal: 48 kHz; tones 46.875 Hz apart from 328 to 2672 Hz (51 tones, 2.4 kHz, an SSB filter's
// width); symbols 25.3 ms (21.3 ms plus a 4 ms guard for HF's echoes, up to about 4 ms apart). Pilots
// on every 4th tone, moving one tone along each symbol, and on the two edge tones; so each symbol has a
// pilot every 4 tones, for fast fading, and each tone one every 4 symbols, for slow. Two known symbols
// start it, to find it by.

using System.Numerics;
using RFpix.FmSignal;
using RFpix.Imaging;

namespace RFpix.Hybrid;

/// <summary>One speed of the hybrid: the picture's size and the time on the air.</summary>
/// <param name="Wavelets">Squeeze the picture with a wavelet transform (as JPEG 2000) instead of a DCT over the whole picture.</param>
/// <param name="BaseShare">The share of the data tones given to a digital "detail" layer (BaseLayer.cs; wavelets only), sent
/// at 16-QAM rate 1/2: the fine detail the analog part has no room for (text edges, thin lines), packed tightly. When it
/// arrives the picture sharpens; when it doesn't, the picture is the analog part's alone. 0 for none.</param>
/// <param name="Repeats">How many times the digital part is sent (on different tones). More: a picture on weaker
/// signals, at the cost of tones taken from the analog part (never time: each speed's time is fixed). Decided by Dan,
/// Nov 22 ("always a picture"): 8 at 640 x 496 and 800 x 616; 6 at 320 x 240, where the digital part takes a much bigger
/// share of the tones (30% at 6, 41% at 8) and 6 gave most of 8's gain for about half its cost.</param>
/// <param name="Id">Which speed it is, as the signal itself says (each speed's pilots change sign in their own pattern,
/// so a receiver can tell the speeds apart). 0: the bench's own variants.</param>
/// <param name="Fill">The share of the analog numbers' room given to the picture's chunks (strongest first). Below 1, fewer
/// chunks share the same power, so each comes through stronger: the "weak path" speeds' extra time spent on a cleaner
/// picture rather than more detail (bench, Dec 6, 2026). 1: as many chunks as fit.</param>
/// <param name="PeakCut">Lower the peaks before the final clip, this many dB above the average (clip and filter, see
/// <see cref="HybridPicture.PeakCutDb"/>), so the average power can rise at the same peak: for the weak-path speeds,
/// 6 dB (bench through an SSB rig model, Dec 7, 2026). 0: off.</param>
public sealed record HybridMode(string Name, int Width, int Height, double Seconds, bool Wavelets = false, double BaseShare = 0, int Repeats = 8,
                                HybridShape? Shape = null, int Id = 0, double Fill = 1, double PeakCut = 0)
{
    /// <summary>The speeds a station can send (RF-Hybrid on the Send tab), and that a receiver listens for. Each weak-path
    /// speed sits under the speed whose picture it sends (decided by Dan, Dec 8, 2026).</summary>
    public static IReadOnlyList<HybridMode> Speeds => [Quick, QuickWeak, Everyday, EverydayWeak, Sharp];

    /// <summary>A weak-path speed (DD20W, DD60W): the same picture as its normal speed, sent in twice the time.</summary>
    public bool WeakPath => Fill < 1;

    /// <summary>The signal's shape: the usual one unless the speed says otherwise.</summary>
    public HybridShape Signal => Shape ?? HybridShape.Normal;

    public override string ToString() => Name;

    /// <summary>The time on the air, as m:ss (from the signal's real length).</summary>
    public string Clock
    {
        get
        {
            int seconds = (int)Math.Ceiling(HybridPicture.Length(this) / (double)HybridPicture.Rate);
            return $"{seconds / 60}:{seconds % 60:00}";
        }
    }

    /// <summary>The speed's name with its size and time, for the Send tab's list: "DD60  ·  640 × 496  ·  1:00".</summary>
    public string Details => $"{Name}  ·  {Width} × {Height}  ·  {Clock}";

    // Each the size of an analog mode, to compare picture for picture: Robot 36 (0:37), PD 120 (2:08), PD 290 (4:50).
    // Wavelets since Nov 21: as good or better than the first prototype's DCT everywhere on the bench.
    // Named by Dan, Dec 6, 2026: DD (from his callsign) and the seconds on the air. The names are RFpix's own: the
    // signal says only the speed's number (Id), so older RFpix still receives them, showing its old names.
    // (A flutter shape, 11 ms symbols, was tried on the bench, Nov 23, and dropped Dec 6: too small a gain.)
    public static HybridMode Quick { get; } = new("DD20", 320, 240, 20, Wavelets: true, Repeats: 6, Id: 1);
    public static HybridMode Everyday { get; } = new("DD60", 640, 496, 60, Wavelets: true, Id: 2);
    public static HybridMode Sharp { get; } = new("DD90", 800, 616, 90, Wavelets: true, Id: 3);
    // The weak-path speeds (0.9.0; decided by Dan, Dec 7, 2026, from RFpix-Fast's bench): the same picture as DD20 and
    // DD60 in twice the time, with three-quarters of the analog room used (each chunk stronger), the digital part sent
    // twice as often as the normal speed sends it, and the peaks cut to 6 dB. On the bench through an SSB rig model they
    // bring a picture through about 4 dB weaker signals than DD20 and DD60, and 1.5-3 dB cleaner wherever both arrive.
    public static HybridMode QuickWeak { get; } = new("DD20W", 320, 240, 40, Wavelets: true, Repeats: 12, Id: 4, Fill: 0.75, PeakCut: 6);
    public static HybridMode EverydayWeak { get; } = new("DD60W", 640, 496, 120, Wavelets: true, Repeats: 16, Id: 5, Fill: 0.75, PeakCut: 6);
    public static HybridMode EverydayDct { get; } = new("Hybrid 640 x 496, 60 s, DCT (first prototype)", 640, 496, 60);
    public static HybridMode EverydayDetail { get; } = new("Hybrid 640 x 496, 60 s, + digital detail 20%", 640, 496, 60, Wavelets: true, BaseShare: 0.2);
}

/// <summary>The shape of the hybrid's signal: its symbols (the FFT's length and the guard after it, in samples at
/// 48 kHz), where the receiver's window starts (Early samples into the guard, so echoes either side fit), and its
/// tones (FFT bins: the first and last, and the steady pilot in the middle, about 1500 Hz).</summary>
public sealed record HybridShape(string Name, int FftSize, int Guard, int Early, int FirstCarrier, int LastCarrier, int MidPilot)
{
    /// <summary>The usual shape: 21.3 ms symbols with a 4 ms guard (echoes up to about 4 ms apart), 51 tones
    /// 46.875 Hz apart from 328 to 2672 Hz.</summary>
    public static HybridShape Normal { get; } = new("21 ms symbols", 1024, 192, 96, 7, 57, 32);
}

/// <summary>What a station would see from the hybrid signal.</summary>
/// <param name="Picture">The picture (null if the digital part didn't come through).</param>
/// <param name="MetaBlocksGood">Error-corrected blocks of the digital part that came through, of <paramref name="MetaBlocks"/>.</param>
/// <param name="DopplerHz">The fading speed the receiver judged (its "frequency spread").</param>
/// <param name="SnrDb">The signal-to-noise ratio the receiver measured on the tones.</param>
/// <param name="Callsign">The sender's callsign, from the digital part ("" if it didn't come through or none was sent).</param>
/// <param name="FileName">The picture's name, as sent.</param>
/// <param name="LateBy">How many samples later it ends than it would have without jumps in the sound's timing (0: none followed).</param>
public sealed record HybridReception(DecodedPicture? Picture, int MetaBlocksGood, int MetaBlocks, double DopplerHz, double SnrDb,
                                     double OffsetHz = 0, double ClockPpm = 0, double HeardShare = 1, string Callsign = "", string FileName = "", double LateBy = 0);

public static partial class HybridPicture
{
    public const int Rate = 48000, SyncSymbols = 2;

    // The signal's shape (HybridShape) for the speed being sent or received: set by each entry point
    // (Use), and carried into the parallel work it starts.
    private static readonly AsyncLocal<HybridMode?> CurrentMode = new();
    private static HybridShape Shape => CurrentMode.Value?.Signal ?? HybridShape.Normal;

    private sealed class ShapeScope(HybridMode? before) : IDisposable
    {
        public void Dispose() => CurrentMode.Value = before;
    }

    /// <summary>Uses this speed's signal shape and pilot pattern until the result is disposed.</summary>
    private static IDisposable Use(HybridMode mode)
    {
        var scope = new ShapeScope(CurrentMode.Value);
        CurrentMode.Value = mode;
        return scope;
    }

    public static int FftSize => Shape.FftSize;
    public static int Guard => Shape.Guard;
    public static int SymbolLength => Shape.FftSize + Shape.Guard;
    public static int FirstCarrier => Shape.FirstCarrier;
    public static int LastCarrier => Shape.LastCarrier;
    private static int Early => Shape.Early;
    public const double Level = 0.175;          // RMS, as RFpix's HamDRM and FM signals
    public static double ClipDb { get; set; } = 8;   // peaks clipped this far above the average

    /// <summary>Bench (Dec 6, 2026): lower peaks before the final clip, symbol by symbol: clipped this far above the
    /// average, then the clipped symbol's tones measured again and everything off the band dropped (so no splatter),
    /// the pilots put back exactly, <see cref="PeakCutRounds"/> times. 0: each speed's own (<see cref="HybridMode.PeakCut"/>:
/// 6 dB for DD20W and DD60W, off for the others).</summary>
    public static double PeakCutDb { get; set; }
    public static int PeakCutRounds { get; set; } = 3;
    private static double ToneHz => (double)Rate / FftSize;
    private static double SymbolSeconds => (double)SymbolLength / Rate;

    public static IEnumerable<int> Carriers => Enumerable.Range(FirstCarrier, LastCarrier - FirstCarrier + 1);

    /// <summary>Whether tone k carries a pilot in data symbol s.</summary>
    public static bool IsPilot(int k, int s) => IsSteadyPilot(k) || ((k - FirstCarrier - s) % 4 + 4) % 4 == 0;

    /// <summary>The tones with a pilot on every symbol: the two edges and one in the middle (1500 Hz).</summary>
    public static bool IsSteadyPilot(int k) => k == FirstCarrier || k == LastCarrier || k == MidPilot;
    public static int MidPilot => Shape.MidPilot;

    public static int DataSymbols(HybridMode mode) => (int)(mode.Seconds * Rate / (mode.Signal.FftSize + mode.Signal.Guard)) - SyncSymbols;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(HybridShape, int), Complex[]> KnownValues = new();
    private static Complex[] SyncValues => KnownValues.GetOrAdd((Shape, 9201), key => Known(key.Item2));
    private static Complex[] PilotValues => KnownValues.GetOrAdd((Shape, 9202), key => Known(key.Item2));

    private static Complex[] Known(int seed)
    {
        var random = new Random(seed);
        var v = new Complex[FftSize];
        foreach (int k in Carriers) v[k] = Complex.FromPolarCoordinates(1, Math.PI / 4 + Math.PI / 2 * random.Next(4));
        return v;
    }

    // Each speed's own sign pattern (the bench's variants share the first one).
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, int[]> SignPatterns = new();
    private static int[] PilotSigns => SignPatterns.GetOrAdd(CurrentMode.Value?.Id ?? 0, id => MakeSigns(20000, id));

    private static int[] MakeSigns(int n, int id)
    {
        var random = new Random(9205 + 7919 * id);
        return Enumerable.Range(0, n).Select(_ => random.Next(2) == 0 ? 1 : -1).ToArray();
    }

    /// <summary>A pilot's value: fixed per tone, with a sign that changes from symbol to symbol in a
    /// pattern that never repeats, so it also tells the receiver which symbol is which.</summary>
    private static Complex Pilot(int k, int s) => PilotSigns[s % PilotSigns.Length] * PilotValues[k];

    /// <summary>The data cells (symbol, tone), in order.</summary>
    private static List<(int S, int K)> DataCells(HybridMode mode)
    {
        using var shapeScope = Use(mode);
        var cells = new List<(int, int)>();
        for (int s = 0; s < DataSymbols(mode); s++)
            foreach (int k in Carriers)
                if (!IsPilot(k, s)) cells.Add((s, k));
        return cells;
    }

    // ---- the picture as frequencies ----

    /// <summary>A rectangle of one plane's frequencies.</summary>
    private sealed record ChunkInfo(int Plane, int X0, int X1, int Y0, int Y1)
    {
        public int Count => (X1 - X0) * (Y1 - Y0);
    }

    private static (int W, int H)[] PlaneSizes(HybridMode m) => new[] { (m.Width, m.Height), (m.Width / 2, m.Height / 2), (m.Width / 2, m.Height / 2) };

    /// <summary>A chunk's size, in frequencies (smaller: finer choices, but more digital data).</summary>
    public static double ChunkWidth { get; set; } = 40;
    public static double ChunkHeight { get; set; } = 31;

    /// <summary>The bench's override of each speed's Repeats (HybridMode), to compare; null: the speed's own.
    /// The first prototype sent its digital part twice (with CompactStrengths off).</summary>
    public static int? MetaRepeat { get; set; }

    private static int Repeats(HybridMode mode) => MetaRepeat ?? mode.Repeats;

    /// <summary>Following the fading from the digital part: rounds in which the digital part's tones that the
    /// receiver is sure of (TrackSure) join the pilots, the path is measured again and the digital part read
    /// again. 0: none (as before Nov 22).</summary>
    public static int TrackRounds { get; set; }
    /// <summary>How sure (the decoder's belief, as a log-likelihood ratio) a tone's both bits must be to join the pilots.</summary>
    public static double TrackSure { get; set; } = 4;
    /// <summary>Once the digital part has come through, measure the path again with all its tones as pilots,
    /// for the analog part.</summary>
    public static bool TrackAnalog { get; set; }

    /// <summary>How many nearby pilots each tone's path is worked out from.</summary>
    public static int PilotsPerEstimate { get => ChannelEstimator.Nearest; set => ChannelEstimator.Nearest = value; }

    /// <summary>Send the chunks' strengths packed tightly (the "packed tightly" section below): in half the
    /// blocks or fewer, so the digital part can be sent more times in about the same tones. Off: 7 bits
    /// for each chunk, as the first prototype (sent twice: MetaRepeat 2).</summary>
    public static bool CompactStrengths { get; set; } = true;

    private static List<ChunkInfo> Chunks(HybridMode mode)
    {
        if (mode.Wavelets) return WaveletChunks(mode);
        var list = new List<ChunkInfo>();
        var sizes = PlaneSizes(mode);
        for (int p = 0; p < 3; p++)
        {
            var (w, h) = sizes[p];
            int cx = Math.Max(1, (int)Math.Round(w / ChunkWidth)), cy = Math.Max(1, (int)Math.Round(h / ChunkHeight));
            for (int j = 0; j < cy; j++)
                for (int i = 0; i < cx; i++)
                    list.Add(new ChunkInfo(p, i * w / cx, (i + 1) * w / cx, j * h / cy, (j + 1) * h / cy));
        }
        return list;
    }

    private static double[][] ToPlanes(DecodedPicture pic)
    {
        int w = pic.Width, h = pic.Height;
        var y = new double[w * h];
        var cb = new double[w / 2 * (h / 2)];
        var cr = new double[w / 2 * (h / 2)];
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                int o = 4 * (j * w + i);
                double b = pic.Bgra[o], g = pic.Bgra[o + 1], r = pic.Bgra[o + 2];
                y[j * w + i] = 0.299 * r + 0.587 * g + 0.114 * b - 128;
                if (i / 2 < w / 2 && j / 2 < h / 2)
                {
                    int c = j / 2 * (w / 2) + i / 2;
                    cb[c] += 0.25 * (-0.168736 * r - 0.331264 * g + 0.5 * b);
                    cr[c] += 0.25 * (0.5 * r - 0.418688 * g - 0.081312 * b);
                }
            }
        return new[] { y, cb, cr };
    }

    private static DecodedPicture FromPlanes(double[][] planes, int w, int h)
    {
        var bgra = new byte[4 * w * h];
        int cw = w / 2, ch = h / 2;
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                // Colour: from the half-size planes, drawn smoothly between their pixels.
                double fx = Math.Clamp((i - 0.5) / 2, 0, cw - 1), fy = Math.Clamp((j - 0.5) / 2, 0, ch - 1);
                int x0 = (int)fx, y0 = (int)fy, x1 = Math.Min(x0 + 1, cw - 1), y1 = Math.Min(y0 + 1, ch - 1);
                double ax = fx - x0, ay = fy - y0;
                double Bil(double[] p) => (1 - ay) * ((1 - ax) * p[y0 * cw + x0] + ax * p[y0 * cw + x1]) + ay * ((1 - ax) * p[y1 * cw + x0] + ax * p[y1 * cw + x1]);
                double yy = planes[0][j * w + i] + 128, cb = Bil(planes[1]), cr = Bil(planes[2]);
                int o = 4 * (j * w + i);
                bgra[o + 2] = Byte(yy + 1.402 * cr);
                bgra[o + 1] = Byte(yy - 0.344136 * cb - 0.714136 * cr);
                bgra[o] = Byte(yy + 1.772 * cb);
                bgra[o + 3] = 255;
            }
        return new DecodedPicture(w, h, bgra);
    }

    private static byte Byte(double v) => (byte)Math.Clamp(Math.Round(v), 0, 255);

    /// <summary>The DCT (orthonormal, type II) of a w x h plane, or its inverse.</summary>
    private static double[] Dct2(double[] x, int w, int h, bool inverse)
    {
        var cw = Basis(w);
        var ch = Basis(h);
        var tmp = new double[w * h];
        var o = new double[w * h];
        // Rows.
        Parallel.For(0, h, j =>
        {
            for (int u = 0; u < w; u++)
            {
                double s = 0;
                if (!inverse) for (int i = 0; i < w; i++) s += cw[u * w + i] * x[j * w + i];
                else for (int i = 0; i < w; i++) s += cw[i * w + u] * x[j * w + i];
                tmp[j * w + u] = s;
            }
        });
        // Columns.
        Parallel.For(0, w, u =>
        {
            for (int v = 0; v < h; v++)
            {
                double s = 0;
                if (!inverse) for (int j = 0; j < h; j++) s += ch[v * h + j] * tmp[j * w + u];
                else for (int j = 0; j < h; j++) s += ch[j * h + v] * tmp[j * w + u];
                o[v * w + u] = s;
            }
        });
        return o;
    }

    private static readonly Dictionary<int, double[]> BasisCache = new();

    private static double[] Basis(int n)
    {
        lock (BasisCache)
        {
            if (BasisCache.TryGetValue(n, out var b)) return b;
            b = new double[n * n];
            for (int u = 0; u < n; u++)
                for (int i = 0; i < n; i++)
                    b[u * n + i] = (u == 0 ? Math.Sqrt(1.0 / n) : Math.Sqrt(2.0 / n)) * Math.Cos(Math.PI * (2 * i + 1) * u / (2.0 * n));
            BasisCache[n] = b;
            return b;
        }
    }

    /// <summary>A plane's frequencies (DCT or wavelet) and its average, as sent digitally.</summary>
    private static (double[] Freq, int Dc) Forward(double[] plane, int w, int h, HybridMode mode)
    {
        if (!mode.Wavelets)
        {
            var f = Dct2(plane, w, h, inverse: false);
            int dc = Math.Clamp((int)Math.Round(f[0] / DcStep), short.MinValue, short.MaxValue);
            f[0] = 0;
            return (f, dc);
        }
        double mean = plane.Average();
        int q = Math.Clamp((int)Math.Round(mean * 64), short.MinValue, short.MaxValue);
        var x = plane.Select(v => v - q / 64.0).ToArray();
        return (Wavelet.Forward(x, w, h), q);
    }

    private static double[] Inverse(double[] freq, int dc, int w, int h, HybridMode mode)
    {
        if (!mode.Wavelets)
        {
            freq[0] = dc * DcStep;
            return Dct2(freq, w, h, inverse: true);
        }
        var x = Wavelet.Inverse(freq, w, h);
        for (int i = 0; i < x.Length; i++) x[i] += dc / 64.0;
        return x;
    }

    /// <summary>The wavelet's chunks: each frequency band (the small picture at the top left, then the
    /// detail bands, coarse to fine) cut into rectangles of about the usual chunk size.</summary>
    private static List<ChunkInfo> WaveletChunks(HybridMode mode)
    {
        var list = new List<ChunkInfo>();
        var sizes = PlaneSizes(mode);
        for (int p = 0; p < 3; p++)
        {
            var (w, h) = sizes[p];
            int levels = Wavelet.Levels(w, h);
            int lw = w >> levels, lh = h >> levels;
            void Tile(int x0, int y0, int bw, int bh)
            {
                int cx = Math.Max(1, (int)Math.Round(bw / ChunkWidth)), cy = Math.Max(1, (int)Math.Round(bh / ChunkHeight));
                for (int j = 0; j < cy; j++)
                    for (int i = 0; i < cx; i++)
                        list.Add(new ChunkInfo(p, x0 + i * bw / cx, x0 + (i + 1) * bw / cx, y0 + j * bh / cy, y0 + (j + 1) * bh / cy));
            }
            Tile(0, 0, lw, lh);
            for (int l = levels; l >= 1; l--)
            {
                int bw = w >> l, bh = h >> l;
                Tile(bw, 0, bw, bh);       // horizontal detail
                Tile(0, bh, bw, bh);       // vertical detail
                Tile(bw, bh, bw, bh);      // diagonal detail
            }
        }
        return list;
    }

    // ---- the digital part: chunk strengths and the averages ----

    private const int StrengthBits = 7, DcBits = 16, DcStep = 4;

    private static int QuantizeStrength(double lambda) =>
        lambda <= 1e-9 ? 0 : Math.Clamp((int)Math.Round(2 * Math.Log2(lambda)) + 20, 0, (1 << StrengthBits) - 1);

    private static double Strength(int q) => q == 0 ? 0 : Math.Pow(2, (q - 20) / 2.0);

    private static int MetaBits(HybridMode mode) => CompactStrengths ? CompactBlocks(mode) * MetaCode.DataBits : Chunks(mode).Count * StrengthBits + 3 * DcBits;

    // ---- the strengths packed tightly ----
    // The strengths packed with an adaptive range coder (BaseLayer's), each as the change from the last
    // chunk's (neighbouring chunks are much alike), in a fixed number of blocks for each speed: room for
    // about 3.5 bits a chunk. The step is the finest that fits: the usual 1.5 dB if there's room (the
    // 320 x 240 speed), otherwise 3 dB (most pictures at 640 x 496), coarser for a busy picture. Rounding
    // the strengths to 3 dB costs the picture 0.1-0.2 dB. A chunk with nothing in it (strength 0) stays 0,
    // so it still isn't sent.
    private static readonly int[] CompactSteps = { 1, 2, 3, 4, 6, 8, 12, 16 };   // in the strengths' 1.5 dB units
    private const int CompactStepBits = 3;
    private static int CompactBlocks(HybridMode mode) =>
        Math.Max(1, (int)Math.Ceiling((Chunks(mode).Count * 3.5 + 3 * DcBits + CompactStepBits) / MetaCode.DataBits));
    private static int CompactBytes(HybridMode mode) => (CompactBlocks(mode) * MetaCode.DataBits - 3 * DcBits - CompactStepBits - HeaderBits) / 8;

    // ---- the header: who sent it and the picture's name, in the digital part ----
    // 4 bits of version (0), then the callsign (up to 10 characters) and the picture's name (up to 16), 6 bits a
    // character from the set below (lower case is sent as upper case; anything else as '?'), padded with spaces.
    private const int HeaderVersionBits = 4, CallsignChars = 10, NameChars = 16;
    private const int HeaderBits = HeaderVersionBits + 6 * (CallsignChars + NameChars);
    private const string HeaderCharacters = " ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789/-_.,+()&!?#@'=:;%$*<>[]^~\"";

    private static void AddText(List<byte> bits, string text, int chars)
    {
        text = (text ?? "").Trim().ToUpperInvariant();
        for (int i = 0; i < chars; i++)
        {
            int c = i < text.Length ? HeaderCharacters.IndexOf(text[i]) : 0;
            if (c < 0) c = HeaderCharacters.IndexOf('?');
            for (int b = 5; b >= 0; b--) bits.Add((byte)((c >> b) & 1));
        }
    }

    private static string ReadText(List<byte> bits, ref int pos, int chars)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < chars; i++)
        {
            int c = 0;
            for (int b = 0; b < 6; b++) c = c << 1 | bits[pos++];
            sb.Append(HeaderCharacters[c]);
        }
        return sb.ToString().TrimEnd();
    }

    /// <summary>Packs (or, with <paramref name="data"/>, unpacks into <paramref name="qc"/>) the rounded strengths.</summary>
    private static void CodeStrengths(int[] qc, int[] planes, List<byte>? output, byte[]? data)
    {
        var enc = output is null ? null : new BaseLayer.RangeEncoder(output);
        var dec = data is null ? null : new BaseLayer.RangeDecoder(data);
        int Bit(ref ushort p, int bit) => enc is not null ? enc.Bit(ref p, bit) : dec!.Bit(ref p);
        int Direct(int bit) => enc is not null ? enc.Direct(bit) : dec!.Direct();
        var zero = new ushort[2, 2];
        var more = new ushort[2, 16];
        var sign = new ushort[2];
        for (int a = 0; a < 2; a++) { sign[a] = 1024; zero[a, 0] = zero[a, 1] = 1024; for (int b = 0; b < 16; b++) more[a, b] = 1024; }
        int last = 10, lastZero = 0;
        for (int i = 0; i < qc.Length; i++)
        {
            int cls = planes[i] == 0 ? 0 : 1;
            int z = Bit(ref zero[cls, lastZero], enc is not null && qc[i] == 0 ? 1 : 0);
            lastZero = z;
            if (z == 1) { qc[i] = 0; continue; }
            int r = enc is not null ? qc[i] - last : 0;
            int m = Math.Abs(r), k = 0;
            while (k < 15) { if (Bit(ref more[cls, k], m > k ? 1 : 0) == 0) break; k++; }
            if (k == 15)
            {
                // The rest as plain bits: how many (unary), then the bits.
                int rest = m - 15, nb = 0, bits = 0;
                if (enc is not null) while ((rest + 1) >> (bits + 1) != 0) bits++;
                while (Direct(nb < bits ? 1 : 0) == 1) nb++;
                int val = 1;
                for (int b = nb - 1; b >= 0; b--) val = val << 1 | Direct(((rest + 1) >> b) & 1);
                m = 15 + val - 1;
            }
            else m = k;
            int sg = m == 0 ? 0 : Bit(ref sign[cls], r < 0 ? 1 : 0);
            if (dec is not null) qc[i] = last + (sg == 1 ? -m : m);
            last = qc[i];
        }
        enc?.Flush();
    }

    /// <summary>The strengths rounded to the finest step that fits: the step's number, the
    /// packed bytes, and the strengths as the receiver will have them.</summary>
    private static (int Step, byte[] Data, int[] Q) Compact(int[] q, HybridMode mode, bool exactOnly = false)
    {
        var planes = Chunks(mode).Select(c => c.Plane).ToArray();
        for (int si = 0; si < CompactSteps.Length; si++)
        {
            int f = CompactSteps[si];
            if (exactOnly && q.Any(v => v % f != 0)) continue;
            var qc = q.Select(v => v == 0 ? 0 : Math.Max(1, (int)Math.Round(v / (double)f, MidpointRounding.AwayFromZero))).ToArray();
            var output = new List<byte>();
            CodeStrengths(qc, planes, output, null);
            if (output.Count <= CompactBytes(mode)) return (si, output.ToArray(), qc.Select(v => v * f).ToArray());
        }
        throw new InvalidOperationException("The strengths don't fit even at the coarsest step.");
    }

    // The base picture: 16-QAM (4 bits a tone), LDPC rate 1/2: 720 tones a block, 2 bits of picture a tone.
    private const int BaseQamBits = 4;
    private static readonly Ldpc BaseCode = Ldpc.ForRate(0);
    private static int BaseBlocks(HybridMode mode) => (int)(mode.BaseShare * DataCellCount(mode) * BaseQamBits / Ldpc.BlockBits);
    private static int BaseCells(HybridMode mode) => BaseBlocks(mode) * Ldpc.BlockBits / BaseQamBits;

    /// <summary>The bytes the base picture has (after its 16-bit step).</summary>
    public static int BaseBytes(HybridMode mode) => Math.Max(0, BaseBlocks(mode) * BaseCode.DataBits / 8 - 2);

    private static int DataCellCount(HybridMode mode)
    {
        using var shapeScope = Use(mode);
        int n = 0;
        for (int s = 0; s < DataSymbols(mode); s++) foreach (int k in Carriers) if (!IsPilot(k, s)) n++;
        return n;
    }
    private static readonly Ldpc MetaCode = Ldpc.ForRate(0);   // rate 1/2: 1440 bits a block
    private static int MetaBlocks(HybridMode mode) => (MetaBits(mode) + MetaCode.DataBits - 1) / MetaCode.DataBits;
    private static int MetaCells(HybridMode mode) => Repeats(mode) * MetaBlocks(mode) * Ldpc.BlockBits / 2;

    /// <summary>Which chunks are sent, strongest first, with each one's scale: the same sums on both sides,
    /// from the strengths as sent.</summary>
    private static (int[] Order, double[] Scale, int Dims) Plan(HybridMode mode, int[] q)
    {
        var chunks = Chunks(mode);
        int dims = 2 * (DataCells(mode).Count - MetaCells(mode) - BaseCells(mode));
        var order = Enumerable.Range(0, chunks.Count).Where(i => q[i] > 0).OrderByDescending(i => q[i]).ThenBy(i => i).ToList();
        var kept = new List<int>();
        int used = 0;
        int room = (int)(dims * Math.Clamp(mode.Fill, 0.05, 1));
        foreach (int i in order)
        {
            if (used + chunks[i].Count > room) break;
            kept.Add(i);
            used += chunks[i].Count;
        }
        // Power: scale_i = c * lambda_i^(-1/4); the average power of each analog number is 1/2.
        double sum = kept.Sum(i => chunks[i].Count * Math.Sqrt(Strength(q[i])));
        double c = Math.Sqrt(0.5 * dims / Math.Max(sum, 1e-12));
        var scale = new double[chunks.Count];
        foreach (int i in kept) scale[i] = c * Math.Pow(Strength(q[i]), -0.25);
        return (kept.ToArray(), scale, dims);
    }

    private static int[] CellOrder(int count)
    {
        var p = Enumerable.Range(0, count).ToArray();
        var random = new Random(9203);
        for (int i = count - 1; i > 0; i--) { int j = random.Next(i + 1); (p[i], p[j]) = (p[j], p[i]); }
        return p;
    }

    // ---- sending ----

    /// <summary>The sound for a picture (already the mode's size).</summary>
    public static float[] Transmit(DecodedPicture picture, HybridMode mode, string callsign = "", string fileName = "") =>
        Send(picture, mode, callsign: callsign, fileName: fileName).Sound;

    /// <summary>What was sent: the sound, every data symbol's tone values, and the gain that set the level
    /// (for the bench's "perfect knowledge" checks).</summary>
    internal sealed record Sent(float[] Sound, Complex[,] Values, double Gain);

    /// <summary>A picture's frequencies (each plane), its averages, and its chunks' strengths as sent.</summary>
    private static (double[][] Freq, int[] Dc, int[] Q) Describe(DecodedPicture picture, HybridMode mode)
    {
        if (picture.Width != mode.Width || picture.Height != mode.Height) throw new ArgumentException("Fit the picture to the mode first.");
        var sizes = PlaneSizes(mode);
        var planes = ToPlanes(picture);
        var freq = new double[3][];
        // The averages go digitally (with the chunks' strengths), the rest as frequencies.
        var dc = new int[3];
        for (int p = 0; p < 3; p++) (freq[p], dc[p]) = Forward(planes[p], sizes[p].W, sizes[p].H, mode);
        var chunks = Chunks(mode);
        var q = new int[chunks.Count];
        for (int i = 0; i < chunks.Count; i++)
        {
            var c = chunks[i];
            var (w, _) = sizes[c.Plane];
            double s = 0;
            for (int y = c.Y0; y < c.Y1; y++)
                for (int x = c.X0; x < c.X1; x++) s += freq[c.Plane][y * w + x] * freq[c.Plane][y * w + x];
            q[i] = QuantizeStrength(s / c.Count);
        }
        if (CompactStrengths) q = Compact(q, mode).Q;
        return (freq, dc, q);
    }

    /// <summary>The digital part's bits (strengths, then averages), padded to whole blocks.</summary>
    private static List<byte> MetaBitList(int[] q, int[] dc, HybridMode mode, string callsign = "", string fileName = "")
    {
        var bits = new List<byte>();
        if (CompactStrengths)
        {
            // The averages, the step, the header, then the packed strengths. q is already rounded (Describe),
            // so only a step that gives back exactly the same strengths is used.
            var (step, data, _) = Compact(q, mode, exactOnly: true);
            foreach (int v in dc) for (int b = DcBits - 1; b >= 0; b--) bits.Add((byte)((v >> b) & 1));
            for (int b = CompactStepBits - 1; b >= 0; b--) bits.Add((byte)((step >> b) & 1));
            for (int b = 0; b < HeaderVersionBits; b++) bits.Add(0);
            AddText(bits, callsign, CallsignChars);
            AddText(bits, fileName, NameChars);
            foreach (byte v in data) for (int b = 7; b >= 0; b--) bits.Add((byte)((v >> b) & 1));
        }
        else
        {
            foreach (int v in q) for (int b = StrengthBits - 1; b >= 0; b--) bits.Add((byte)((v >> b) & 1));
            foreach (int v in dc) for (int b = DcBits - 1; b >= 0; b--) bits.Add((byte)((v >> b) & 1));
        }
        while (bits.Count < MetaBlocks(mode) * MetaCode.DataBits) bits.Add(0);
        return bits;
    }

    /// <summary>The sound for a picture, and what went into it. <paramref name="clip"/> false: the peaks
    /// left as they are (the bench's check of what clipping costs).</summary>
    internal static Sent Send(DecodedPicture picture, HybridMode mode, bool clip = true, string callsign = "", string fileName = "")
    {
        using var shapeScope = Use(mode);
        var sizes = PlaneSizes(mode);
        var (freq, dc, q) = Describe(picture, mode);
        int stepCode = 0;
        byte[] baseData = Array.Empty<byte>();
        var chunks = Chunks(mode);

        // The digital bits, error-corrected.
        var bits = MetaBitList(q, dc, mode, callsign, fileName);
        int blocks = MetaBlocks(mode);
        var once = new List<byte>();
        for (int b = 0; b < blocks; b++) once.AddRange(MetaCode.Encode(bits.GetRange(b * MetaCode.DataBits, MetaCode.DataBits).ToArray()));
        var coded = new List<byte>();
        for (int r = 0; r < Repeats(mode); r++) coded.AddRange(once);

        // The analog numbers: the chunks sent, strongest first, scaled.
        var (kept, scale, dims) = Plan(mode, q);

        // The digital detail layer: everything the analog part leaves out (the chunks it has no room for).
        if (mode.BaseShare > 0)
        {
            if (!mode.Wavelets) throw new ArgumentException("The detail layer needs the wavelets.");
            var left = freq.Select(f => (double[])f.Clone()).ToArray();
            foreach (int i in kept)
            {
                var c = chunks[i];
                var (w, _) = sizes[c.Plane];
                for (int yy = c.Y0; yy < c.Y1; yy++) for (int x = c.X0; x < c.X1; x++) left[c.Plane][yy * w + x] = 0;
            }
            var list = Enumerable.Range(0, 3).Select(p => (left[p], sizes[p].W, sizes[p].H)).ToList();
            (stepCode, baseData) = BaseLayer.Encode(list, BaseBytes(mode));
        }
        var baseCoded = new List<byte>();
        if (mode.BaseShare > 0)
        {
            var bb = new List<byte>();
            for (int b = 15; b >= 0; b--) bb.Add((byte)((stepCode >> b) & 1));
            foreach (byte v in baseData) for (int b = 7; b >= 0; b--) bb.Add((byte)((v >> b) & 1));
            while (bb.Count < BaseBlocks(mode) * BaseCode.DataBits) bb.Add(0);
            for (int b = 0; b < BaseBlocks(mode); b++) baseCoded.AddRange(BaseCode.Encode(bb.GetRange(b * BaseCode.DataBits, BaseCode.DataBits).ToArray()));
        }
        var analog = new double[dims];
        int d = 0;
        foreach (int i in kept)
        {
            var c = chunks[i];
            var (w, _) = sizes[c.Plane];
            for (int y = c.Y0; y < c.Y1; y++)
                for (int x = c.X0; x < c.X1; x++) analog[d++] = scale[i] * freq[c.Plane][y * w + x];
        }

        // Mixed in groups, strong with weak, so every tone carries an even share and no fade or clipped
        // peak can take one number out.
        analog = Mix(analog);

        // Onto the tones.
        var cells = DataCells(mode);
        var order = CellOrder(cells.Count);
        int metaCells = MetaCells(mode), digital = metaCells + BaseCells(mode);
        var values = new Complex[DataSymbols(mode), FftSize];
        double h = Math.Sqrt(0.5);
        var qamBits = new byte[BaseQamBits];
        for (int n = 0; n < cells.Count; n++)
        {
            var (s, k) = cells[order[n]];
            if (n < metaCells) values[s, k] = new Complex(coded[2 * n] == 0 ? h : -h, coded[2 * n + 1] == 0 ? h : -h);
            else if (n < digital)
            {
                for (int b = 0; b < BaseQamBits; b++) qamBits[b] = baseCoded[(n - metaCells) * BaseQamBits + b];
                values[s, k] = Qam.Map(qamBits);
            }
            else values[s, k] = new Complex(analog[2 * (n - digital)], analog[2 * (n - digital) + 1]);
        }
        for (int s = 0; s < DataSymbols(mode); s++)
            foreach (int k in Carriers)
                if (IsPilot(k, s)) values[s, k] = Pilot(k, s);
        LastSent = values;

        int total = SyncSymbols + DataSymbols(mode);
        var sound = new float[total * SymbolLength];
        var cellsOf = new Complex[FftSize];
        double cut = 0, cutDb = PeakCutDb > 0 ? PeakCutDb : mode.PeakCut;   // the bench's setting, if set, over the speed's own
        if (clip && cutDb > 0)
        {
            // The data symbols' average sound level, from their tones: a real symbol's mean square is 2 x sum|c|^2 / N^2.
            double power = 0;
            for (int s = 0; s < DataSymbols(mode); s++) foreach (int k in Carriers) power += values[s, k].Real * values[s, k].Real + values[s, k].Imaginary * values[s, k].Imaginary;
            power /= Math.Max(1, DataSymbols(mode));
            cut = Math.Sqrt(2 * power) / FftSize * Math.Pow(10, cutDb / 20);
        }
        for (int s = 0; s < total; s++)
        {
            foreach (int k in Carriers) cellsOf[k] = s < SyncSymbols ? SyncValues[k] : values[s - SyncSymbols, k];
            if (cut > 0 && s >= SyncSymbols) CutPeaks(cellsOf, s - SyncSymbols, cut);
            WriteSymbol(sound, s * SymbolLength, cellsOf);
        }
        double rms = Math.Sqrt(sound.Average(v => (double)v * v));
        double gain = Level / rms, limit = clip ? Level * Math.Pow(10, ClipDb / 20) : double.MaxValue;
        for (int i = 0; i < sound.Length; i++) sound[i] = (float)Math.Clamp(sound[i] * gain, -limit, limit);
        return new Sent(sound, values, gain);
    }

    /// <summary>For the bench's "perfect knowledge" checks: a known value on every tone of every symbol,
    /// at the gain a picture was sent with. Sent over the same fading (the bench's paths fade the same way
    /// whatever is sent), it shows exactly what the path did to every tone the picture used.</summary>
    internal static float[] Probe(HybridMode mode, double gain)
    {
        using var shapeScope = Use(mode);
        int total = SyncSymbols + DataSymbols(mode);
        var sound = new float[total * SymbolLength];
        var cells = new Complex[FftSize];
        for (int a = 0; a < total; a++)
        {
            foreach (int k in Carriers) cells[k] = ProbeValue(a, k);
            WriteSymbol(sound, a * SymbolLength, cells);
        }
        for (int i = 0; i < sound.Length; i++) sound[i] = (float)(sound[i] * gain);
        return sound;
    }

    private static Complex ProbeValue(int a, int k)
    {
        uint h = (uint)(a * 7919 + k * 104729 + 12345) * 2654435761u;
        return Complex.FromPolarCoordinates(1, Math.PI / 4 + Math.PI / 2 * (h >> 30));
    }

    /// <summary>The best the hybrid could ever give this picture: the chunks it sends exactly, the rest
    /// (the ones with no room) left out. What's lost here is lost to the squeezing, not to the radio.</summary>
    internal static DecodedPicture Ceiling(DecodedPicture picture, HybridMode mode)
    {
        using var shapeScope = Use(mode);
        var sizes = PlaneSizes(mode);
        var (freq, dc, q) = Describe(picture, mode);
        var (kept, _, _) = Plan(mode, q);
        var chunks = Chunks(mode);
        var keep = new double[3][];
        for (int p = 0; p < 3; p++) keep[p] = new double[freq[p].Length];
        foreach (int i in kept)
        {
            var c = chunks[i];
            var (w, _) = sizes[c.Plane];
            for (int y = c.Y0; y < c.Y1; y++) for (int x = c.X0; x < c.X1; x++) keep[c.Plane][y * w + x] = freq[c.Plane][y * w + x];
        }
        var planes = new double[3][];
        for (int p = 0; p < 3; p++) planes[p] = Inverse(keep[p], dc[p], sizes[p].W, sizes[p].H, mode);
        return FromPlanes(planes, mode.Width, mode.Height);
    }

    /// <summary>Clip and filter (PeakCutDb): the symbol's sound clipped at +-limit, its tones measured again (the FFT of
    /// the sound gives each tone back at its own bin), off-band ones dropped, pilots put back; a few rounds.</summary>
    private static void CutPeaks(Complex[] cells, int s, double limit)
    {
        var re = new double[FftSize];
        var im = new double[FftSize];
        for (int round = 0; round < PeakCutRounds; round++)
        {
            Array.Clear(re); Array.Clear(im);
            foreach (int k in Carriers)
            {
                re[k] = cells[k].Real; im[k] = -cells[k].Imaginary;
                re[FftSize - k] = cells[k].Real; im[FftSize - k] = cells[k].Imaginary;
            }
            RFpix.Dsp.Fft.Transform(re, im);
            bool any = false;
            for (int n = 0; n < FftSize; n++)
            {
                double v = re[n] / FftSize;
                if (Math.Abs(v) > limit) { v = Math.Sign(v) * limit; any = true; }
                re[n] = v; im[n] = 0;
            }
            if (!any) return;
            RFpix.Dsp.Fft.Transform(re, im);
            foreach (int k in Carriers)
                cells[k] = IsPilot(k, s) ? Pilot(k, s) : new Complex(re[k], im[k]);
        }
    }

    private static void WriteSymbol(float[] sound, int at, Complex[] cells, bool quarterTurn = false)
    {
        var re = new double[FftSize];
        var im = new double[FftSize];
        foreach (int k in Carriers)
        {
            var c = quarterTurn ? cells[k] * -Complex.ImaginaryOne : cells[k];
            re[k] = c.Real; im[k] = -c.Imaginary;
            re[FftSize - k] = c.Real; im[FftSize - k] = c.Imaginary;
        }
        RFpix.Dsp.Fft.Transform(re, im);
        for (int i = 0; i < SymbolLength; i++) sound[at + i] = (float)(re[(i - Guard + FftSize) % FftSize] / FftSize);
    }

    /// <summary>For checking on the bench: the tone values last sent (data symbols).</summary>
    internal static Complex[,]? LastSent;

    /// <summary>For checking on the bench: how well the receiver measured the path, against the tone
    /// values last sent (the real error on every data tone, and what the receiver thought it was).</summary>
    internal static string Check(float[] audio, HybridMode mode)
    {
        using var shapeScope = Use(mode);
        var heard = Listen(new Stretch(audio), mode);
        var y = heard.Y;
        int total = SyncSymbols + DataSymbols(mode);
        var est = new ChannelEstimator(y, total, heard.Present);
        est.Fit();
        double err = 0, model = 0, sig = 0; int n2 = 0;
        for (int s = 0; s < DataSymbols(mode); s += 3)
            foreach (int k in Carriers)
            {
                if (IsPilot(k, s) || !heard.Present[s + SyncSymbols]) continue;
                var (h, mse) = est.At(s + SyncSymbols, k);
                var x = LastSent![s, k];
                err += (y[s + SyncSymbols, k] - h * x).Magnitude * (y[s + SyncSymbols, k] - h * x).Magnitude;
                model += (est.Noise + mse) * x.Magnitude * x.Magnitude;
                sig += (h * x).Magnitude * (h * x).Magnitude;
                n2++;
            }
        return $"off {heard.OffsetHz:0.0} Hz, clock {heard.ClockPpm:0} ppm, heard {heard.Share * 100:0}%, fading {est.DopplerHz:0.0} Hz, real error {10 * Math.Log10(sig / err):0.0} dB below the signal, receiver thought {10 * Math.Log10(sig / model):0.0} dB; noise alone {10 * Math.Log10(est.ChannelPower / est.Noise):0.0} dB";
    }

    /// <summary>How far the peaks rise above the average, in dB.</summary>
    public static double PeakToAverageDb(float[] sound)
    {
        double rms = Math.Sqrt(sound.Average(v => (double)v * v));
        return 20 * Math.Log10(sound.Max(v => Math.Abs(v)) / rms);
    }

    // ---- receiving ----

    /// <summary>What the bench can tell a receiver that a real one can't know, to see what not knowing
    /// each thing costs (one at a time, on the same received sound):
    ///   - <paramref name="ProbeHeard"/> and <paramref name="PathGain"/>: the path exactly, at every tone:
    ///     the probe (Probe) heard with no fading and no noise (so the receiver's own timing and tuning, read
    ///     the same way), times what the fading did to each tone over each FFT window (sample, length, Hz);
    ///     with <paramref name="CleanHeard"/> for the noise level too;
    ///   - <paramref name="CleanHeard"/>: the same sound over the same path with no noise: the noise level exactly;
    ///   - <paramref name="Sent"/>: the picture sent: the digital part's strengths and averages, whether
    ///     they arrived or not.</summary>
    internal sealed record Knowledge(float[]? ProbeHeard = null, Func<int, int, double, Complex>? PathGain = null,
                                     float[]? CleanHeard = null, DecodedPicture? Sent = null);

    /// <summary>Decodes the hybrid signal somewhere in <paramref name="audio"/> (48 kHz).</summary>
    public static HybridReception Receive(float[] audio, HybridMode mode) => Receive(audio, mode, null);

    /// <summary>Which RF-Hybrid speed is in <paramref name="audio"/>, if any: each speed's pilots change sign in
    /// their own pattern, and the one whose pattern the steady pilots follow is the one sent. Null when none
    /// stands out clearly (no RF-Hybrid signal, or too little of it).</summary>
    public static HybridMode? Identify(float[] audio, IEnumerable<HybridMode>? speeds = null) => Find(audio, speeds)?.Mode;

    /// <summary>As Identify, also giving where the transmission starts in <paramref name="audio"/> (the first
    /// sample of its first symbol; negative if it started before the audio did).</summary>
    public static (HybridMode Mode, double Start)? Find(float[] audio, IEnumerable<HybridMode>? speeds = null) =>
        Find(audio, speeds, CancellationToken.None);

    /// <summary>As Find, stopping (OperationCanceledException) when <paramref name="cancel"/> says so: a search given
    /// up on must stop using the processor.</summary>
    internal static (HybridMode Mode, double Start)? Find(float[] audio, IEnumerable<HybridMode>? speeds, CancellationToken cancel)
    {
        var list = (speeds ?? HybridMode.Speeds).ToList();
        var sound = new Stretch(audio, cancel);
        // In one straight line first; only when that finds nothing, by any jumps in the sound's timing (HybridTiming.cs).
        return Pick(sound, list, null)
               ?? (FollowJumps && TraceTiming(sound) is { } trace ? Pick(sound, list, trace) : null);
    }

    // The speed that fits clearly best, if one does. What doesn't depend on the speed (the timing, the tuning and every
    // symbol's tones) is worked out once for all the speeds of one signal shape (Dec 27, 2026: it was done for each, and
    // on a slower PC the receiver fell behind).
    private static (HybridMode Mode, double Start)? Pick(Stretch sound, List<HybridMode> speeds, Trace? trace)
    {
        var found = new (HybridMode Mode, double Score, double Start)[speeds.Count];
        foreach (var shape in speeds.Select((mode, i) => (mode, i)).GroupBy(x => x.mode.Signal).Select(g => g.ToList()))
        {
            using var shapeScope = Use(shape[0].mode);
            if (trace is null)
            {
                var tuned = Tune(sound, shape.Select(x => x.mode).ToList(), GuardTiming(sound));
                for (int j = 0; j < shape.Count; j++)
                    found[shape[j].i] = (shape[j].mode, tuned[j].Score, tuned[j].First - tuned[j].A * tuned[j].Step);
                continue;
            }
            var reads = new PieceReads();
            foreach (var (mode, i) in shape)
            {
                using var speedScope = Use(mode);
                var heard = ListenPieces(sound, mode, trace, null, reads).Heard;
                found[i] = (mode, heard.Score, heard.Timing.First - heard.Timing.A * heard.Timing.Step);
            }
        }
        var sorted = found.OrderByDescending(x => x.Score).ToList();
        if (sorted.Count == 0 || sorted[0].Score <= 0) return null;
        double second = sorted.Count > 1 ? Math.Max(sorted[1].Score, 1e-30) : 1e-30;
        return sorted[0].Score >= IdentifyMargin * second ? (sorted[0].Mode, sorted[0].Start) : null;
    }

    /// <summary>How long a speed's transmission is, in samples.</summary>
    public static int Length(HybridMode mode) => (SyncSymbols + DataSymbols(mode)) * (mode.Signal.FftSize + mode.Signal.Guard);

    /// <summary>How many times better the best speed's pattern must fit than the next one's.</summary>
    public static double IdentifyMargin { get; set; } = 2;

    /// <summary>How much better a coarse tuning step's pilots must fit than the tuning as found, to be taken.</summary>
    internal static double CoarseMargin { get; set; } = 1.5;

    /// <summary>After the first timing and tuning (from the guards), refine both from the pilots (RefineTimed).</summary>
    public static bool RefineTiming { get; set; } = true;

    /// <summary>Measure the noise tone by tone (from the pilots, and the digital part's tones once they're known), so
    /// a tone under a birdie, interference or a sloping noise floor counts for less, when the noise is clearly uneven
    /// (UnevenThreshold). On since Dan's bench runs of Dec 11, 2026 (768 tries a band): 16 to 54 more pictures and
    /// 0.4-1.4 dB cleaner under a receiver tilt, a birdie or interference; with the safeguard, every try the same as
    /// one noise figure on even noise and on a sender's rolled-off edges. Off: one noise figure for every tone.</summary>
    public static bool ToneNoise { get; set; } = true;

    /// <summary>The safeguard: how much more uneven than chance the tones' noise must be before each tone gets its own
    /// figure (ChannelEstimator.Unevenness). Measured Dec 11, 2026 (DD20, noise only, moderate fading and flutter, -2 to
    /// 8 dB, 18 tries each): even noise 0.5-1.3, the sender's edges rolled off (noise even) 0.6-2.3; KD9DD's receiver
    /// tilt 18-37, a birdie 58-223, interference 52-132. So 4: well clear of both.</summary>
    public static double UnevenThreshold { get; set; } = 4;

    /// <summary>The last reception's unevenness (for the bench and the log; one receiver at a time).</summary>
    public static double LastUnevenness { get; internal set; }

    internal static HybridReception Receive(float[] audio, HybridMode mode, Knowledge? know) => Receive(audio, mode, know, null);

    /// <summary>As Receive, stopping (OperationCanceledException) when <paramref name="cancel"/> says so.</summary>
    internal static HybridReception Receive(float[] audio, HybridMode mode, CancellationToken cancel) =>
        Receive(audio, mode, null, null, cancel);

    /// <param name="toneNoise">Measure the noise tone by tone (null: as <see cref="ToneNoise"/> says).</param>
    internal static HybridReception Receive(float[] audio, HybridMode mode, Knowledge? know, bool? toneNoise,
                                            CancellationToken cancel = default)
    {
        using var shapeScope = Use(mode);
        var sound = new Stretch(audio, cancel);
        var heard = Listen(sound, mode);
        if (RefineTiming) for (int pass = 0; pass < 2; pass++) heard = RefineTimed(sound, mode, heard);
        var y = heard.Y;
        int total = SyncSymbols + DataSymbols(mode);
        var est = new ChannelEstimator(y, total, heard.Present) { ByTone = toneNoise ?? ToneNoise };
        est.Fit();
        LastPieces = "";
        double lateBy = 0;
        if (FollowJumps && know is null && ReadPieces(sound, mode, heard) is { } pieced)
        {
            // The sound's timing jumped (HybridTiming.cs): read piece by piece too, and use it if the pilots fit clearly better.
            var other = new ChannelEstimator(pieced.Heard.Y, total, pieced.Heard.Present) { ByTone = toneNoise ?? ToneNoise };
            other.Fit();
            // What each way leaves wrong, as a share of the whole: the pilots' miss where it was heard, everything where not.
            double before = est.Miss * heard.Share + 1 - heard.Share, after = other.Miss * pieced.Heard.Share + 1 - pieced.Heard.Share;
            bool better = after * JumpGain < before;
            LastPieces = $"{pieced.Trace.Pieces.Length} pieces, {(better ? "used" : "not used")} ({before:0.0000} -> {after:0.0000})";
            if (better) { heard = pieced.Heard; y = heard.Y; est = other; lateBy = pieced.LateBy; }
        }

        // What the bench lets it know (read with exactly the same timing and tuning as the sound itself).
        Complex[,]? trueH = null;
        double trueNoise = -1;
        if (know is { ProbeHeard: { } probe, PathGain: { } gainOf })
        {
            var still = Listen(new Stretch(probe, cancel), mode, heard.Timing);
            trueH = new Complex[total, FftSize];
            for (int a = 0; a < total; a++)
            {
                if (!heard.Present[a]) continue;
                foreach (int k in Carriers) trueH[a, k] = still.Y[a, k] / ProbeValue(a, k) * gainOf(heard.Starts[a], FftSize, k * ToneHz);
            }
        }
        if (know?.CleanHeard is { } clean)
        {
            var cy = Listen(new Stretch(clean, cancel), mode, heard.Timing).Y;
            double sum = 0;
            int n = 0;
            for (int a = SyncSymbols; a < total; a++)
            {
                if (!heard.Present[a]) continue;
                foreach (int k in Carriers) { var e = y[a, k] - cy[a, k]; sum += e.Real * e.Real + e.Imaginary * e.Imaginary; n++; }
            }
            trueNoise = sum / Math.Max(n, 1);
        }
        (Complex H, double Mse) At(int a, int k) => trueH is null ? est.At(a, k) : (trueH[a, k], 0);
        // The noise a tone's value carries (plus how far off the path's measurement may be).
        double NoiseOf(int k, double mse) => trueNoise >= 0 ? trueNoise + mse : est.NoiseScale * (est.NoiseAt(k) + mse);

        // The digital part.
        var cells = DataCells(mode);
        var order = CellOrder(cells.Count);
        int metaCells = MetaCells(mode), blocks = MetaBlocks(mode);
        var soft = new double[blocks * Ldpc.BlockBits];
        var beliefs = new double[soft.Length];
        var bits = new List<byte>();
        var known = new byte[]?[blocks];
        int good = 0;
        double hv0 = Math.Sqrt(0.5);
        for (int round = 0; ; round++)
        {
            cancel.ThrowIfCancellationRequested();
            Array.Clear(soft);
            for (int n = 0; n < metaCells; n++)
            {
                var (s, k) = cells[order[n]];
                if (!heard.Present[s + SyncSymbols]) continue;   // not heard: no say either way
                var (hh, mse) = At(s + SyncSymbols, k);
                var z = y[s + SyncSymbols, k] * Complex.Conjugate(hh);
                double f = 2 * Math.Sqrt(2) / (NoiseOf(k, mse) + 1e-12);
                soft[(2 * n) % soft.Length] += f * z.Real;
                soft[(2 * n + 1) % soft.Length] += f * z.Imaginary;
            }
            bits.Clear();
            good = 0;
            for (int b = 0; b < blocks; b++)
            {
                cancel.ThrowIfCancellationRequested();
                var data = MetaCode.Decode(soft.AsSpan(b * Ldpc.BlockBits, Ldpc.BlockBits), beliefs.AsSpan(b * Ldpc.BlockBits, Ldpc.BlockBits));
                known[b] = data is null ? null : MetaCode.Encode(data);
                if (data is not null) { good++; bits.AddRange(data); }
            }
            bool all = good == blocks;
            if (trueH is not null || (all ? !TrackAnalog || round > TrackRounds : round >= TrackRounds)) break;
            // Following the fading: the digital part's tones it's sure of (all of them once it has come
            // through) join the pilots, and the path is measured again.
            var again = new ChannelEstimator(y, total, heard.Present) { ByTone = est.ByTone };
            for (int n = 0; n < metaCells; n++)
            {
                var (s, k) = cells[order[n]];
                int i0 = (2 * n) % soft.Length, b = i0 / Ldpc.BlockBits, j = i0 - b * Ldpc.BlockBits;
                int b0, b1;
                if (known[b] is { } cw) { b0 = cw[j]; b1 = cw[j + 1]; }
                else if (Math.Abs(beliefs[i0]) >= TrackSure && Math.Abs(beliefs[i0 + 1]) >= TrackSure)
                { b0 = beliefs[i0] < 0 ? 1 : 0; b1 = beliefs[i0 + 1] < 0 ? 1 : 0; }
                else continue;
                again.AddKnown(s + SyncSymbols, k, new Complex(b0 == 0 ? hv0 : -hv0, b1 == 0 ? hv0 : -hv0));
            }
            again.Fit();
            est = again;
            if (all) break;   // measured again for the analog part
        }
        double snr = 10 * Math.Log10(est.ChannelPower / est.Noise);
        if (know?.Sent is { } told)
        {
            var (_, tdc, tq) = Describe(told, mode);
            bits = MetaBitList(tq, tdc, mode);
            good = blocks;
        }
        if (good < blocks) return new HybridReception(null, good, blocks, est.DopplerHz, snr, heard.OffsetHz, heard.ClockPpm, heard.Share, LateBy: lateBy);

        // The real noise, measured on the digital part's tones now their values are known: what the
        // analog guesses need (the noise plus how far off the path's measurement is), whatever the fading.
        {
            var again = new List<byte>();
            for (int bl = 0; bl < blocks; bl++) again.AddRange(MetaCode.Encode(bits.GetRange(bl * MetaCode.DataBits, MetaCode.DataBits).ToArray()));
            double measured = 0, modelled = 0;
            double hv = Math.Sqrt(0.5);
            for (int n = 0; n < metaCells; n++)
            {
                var (s, k) = cells[order[n]];
                if (!heard.Present[s + SyncSymbols]) continue;
                var (hh, mse) = At(s + SyncSymbols, k);
                int bi = (2 * n) % again.Count;
                var x = new Complex(again[bi] == 0 ? hv : -hv, again[bi + 1] == 0 ? hv : -hv);
                measured += (y[s + SyncSymbols, k] - hh * x).Magnitude * (y[s + SyncSymbols, k] - hh * x).Magnitude;
                modelled += est.NoiseAt(k) + mse;
            }
            est.NoiseScale = measured / Math.Max(modelled, 1e-18);
        }

        var chunks = Chunks(mode);
        var q = new int[chunks.Count];
        var dc = new int[3];
        int pos = 0;
        string callsign = "", fileName = "";
        if (CompactStrengths)
        {
            for (int p = 0; p < 3; p++) { int v = 0; for (int b = 0; b < DcBits; b++) v = v << 1 | bits[pos++]; dc[p] = (short)v; }
            int step = 0;
            for (int b = 0; b < CompactStepBits; b++) step = step << 1 | bits[pos++];
            pos += HeaderVersionBits;
            callsign = ReadText(bits, ref pos, CallsignChars);
            fileName = ReadText(bits, ref pos, NameChars);
            var data = new byte[CompactBytes(mode)];
            for (int j = 0; j < data.Length; j++) { int v = 0; for (int b = 0; b < 8; b++) v = v << 1 | bits[pos++]; data[j] = (byte)v; }
            CodeStrengths(q, chunks.Select(c => c.Plane).ToArray(), null, data);
            for (int i = 0; i < q.Length; i++) q[i] *= CompactSteps[step];
        }
        else
        {
            for (int i = 0; i < chunks.Count; i++) { int v = 0; for (int b = 0; b < StrengthBits; b++) v = v << 1 | bits[pos++]; q[i] = v; }
            for (int p = 0; p < 3; p++) { int v = 0; for (int b = 0; b < DcBits; b++) v = v << 1 | bits[pos++]; dc[p] = (short)v; }
        }
        // The base picture, if it came through (all its blocks): its rounded values, and their step.
        int[][]? baseValues = null;
        double baseStep = 0;
        int baseCells = BaseCells(mode), digital = metaCells + baseCells;
        int baseGood = 0;
        if (baseCells > 0)
        {
            var baseSoft = new double[BaseBlocks(mode) * Ldpc.BlockBits];
            var llr = new double[BaseQamBits];
            for (int n = metaCells; n < digital; n++)
            {
                var (s, k) = cells[order[n]];
                if (!heard.Present[s + SyncSymbols]) continue;
                var (hh, mse) = At(s + SyncSymbols, k);
                double p2 = hh.Real * hh.Real + hh.Imaginary * hh.Imaginary;
                if (p2 < 1e-18) continue;
                var z = y[s + SyncSymbols, k] / hh;   // the point as sent, plus noise
                Qam.Soft(z, BaseQamBits, NoiseOf(k, mse) / p2, llr);
                for (int b = 0; b < BaseQamBits; b++) baseSoft[(n - metaCells) * BaseQamBits + b] = llr[b];
            }
            var baseBits = new List<byte>();
            for (int b = 0; b < BaseBlocks(mode); b++)
            {
                cancel.ThrowIfCancellationRequested();
                var data = BaseCode.Decode(baseSoft.AsSpan(b * Ldpc.BlockBits, Ldpc.BlockBits));
                if (data is null) break;
                baseGood++;
                baseBits.AddRange(data);
            }
            if (baseGood == BaseBlocks(mode))
            {
                int code = 0;
                for (int b = 0; b < 16; b++) code = code << 1 | baseBits[b];
                var data = new byte[BaseBytes(mode)];
                for (int i = 0; i < data.Length; i++) { int v = 0; for (int b = 0; b < 8; b++) v = v << 1 | baseBits[16 + 8 * i + b]; data[i] = (byte)v; }
                baseValues = BaseLayer.Values(data, PlaneSizes(mode).ToList());
                baseStep = BaseLayer.Step(code);
            }
        }
        LastBaseArrived = baseValues is not null;

        // The analog numbers: the best guess of each, from what arrived and how noisy its tone was.
        var (kept, scale, dims) = Plan(mode, q);
        var gain = new double[dims];   // each number's scale and strength, to weigh it
        var lam = new double[dims];
        var mean = new double[dims];   // what the base picture says about it (0 without one)
        var sizes = PlaneSizes(mode);
        int d = 0;
        foreach (int i in kept)
        {
            var c = chunks[i];
            var (w, _) = sizes[c.Plane];
            for (int yy = c.Y0; yy < c.Y1; yy++)
                for (int x = c.X0; x < c.X1; x++)
                {
                    gain[d] = scale[i];
                    lam[d] = Strength(q[i]);
                    d++;
                }
        }
        // What arrived on each analog number's tone: turned back by the path's phase, with the tone's
        // strength and noise, then the best guess of each group's numbers from all its tones together.
        var heardDim = new double[dims];
        var amp = new double[dims];
        var noiseDim = new double[dims];
        for (int n = digital; n < cells.Count; n++)
        {
            int a = 2 * (n - digital);
            var (s, k) = cells[order[n]];
            if (!heard.Present[s + SyncSymbols]) { noiseDim[a] = noiseDim[a + 1] = 1; continue; }   // not heard: strength 0
            var (hh, mse) = At(s + SyncSymbols, k);
            double mag = hh.Magnitude;
            var z = mag < 1e-12 ? Complex.Zero : y[s + SyncSymbols, k] * Complex.Conjugate(hh) / mag;
            heardDim[a] = z.Real; heardDim[a + 1] = z.Imaginary;
            amp[a] = amp[a + 1] = mag;
            noiseDim[a] = noiseDim[a + 1] = NoiseOf(k, mse) / 2;
        }
        cancel.ThrowIfCancellationRequested();
        var guess = Unmix(heardDim, amp, noiseDim, gain, lam, mean);

        var freq = new double[3][];
        for (int p = 0; p < 3; p++) freq[p] = new double[sizes[p].W * sizes[p].H];
        d = 0;
        foreach (int i in kept)
        {
            var c = chunks[i];
            var (w, _) = sizes[c.Plane];
            for (int yy = c.Y0; yy < c.Y1; yy++)
                for (int x = c.X0; x < c.X1; x++) freq[c.Plane][yy * w + x] = guess[d++];
        }
        // Frequencies the analog part didn't carry: the base picture's word for them, if it came.
        if (baseValues is not null)
        {
            var sent = new bool[3][];
            for (int p = 0; p < 3; p++) sent[p] = new bool[freq[p].Length];
            foreach (int i in kept)
            {
                var c = chunks[i];
                var (w, _) = sizes[c.Plane];
                for (int yy = c.Y0; yy < c.Y1; yy++) for (int x = c.X0; x < c.X1; x++) sent[c.Plane][yy * w + x] = true;
            }
            for (int p = 0; p < 3; p++)
                for (int i = 0; i < freq[p].Length; i++)
                    if (!sent[p][i]) freq[p][i] = BaseLayer.Prior(baseValues[p][i], baseStep, double.MaxValue).Mean;
        }
        var planes = new double[3][];
        for (int p = 0; p < 3; p++) planes[p] = Inverse(freq[p], dc[p], sizes[p].W, sizes[p].H, mode);
        return new HybridReception(FromPlanes(planes, mode.Width, mode.Height), good, blocks, est.DopplerHz,
            10 * Math.Log10(est.ChannelPower / (est.Noise * est.NoiseScale)), heard.OffsetHz, heard.ClockPpm, heard.Share, Callsign: callsign, FileName: fileName, LateBy: lateBy);
    }

    // ---- for the published specification's checks (docs/RF_HYBRID_SPEC.md, tests/RFpix.Tests/HybridSpecTests.cs) ----

    internal static Complex[] SpecSync(HybridMode mode) { using var scope = Use(mode); return SyncValues; }
    internal static Complex[] SpecPilotBase(HybridMode mode) { using var scope = Use(mode); return PilotValues; }
    internal static int[] SpecPilotSigns(HybridMode mode, int count) => MakeSigns(count, mode.Id);
    internal static IReadOnlyList<(int Plane, int X0, int X1, int Y0, int Y1)> SpecChunks(HybridMode mode) =>
        Chunks(mode).Select(c => (c.Plane, c.X0, c.X1, c.Y0, c.Y1)).ToList();
    internal static int SpecDataCells(HybridMode mode) => DataCellCount(mode);
    internal static int SpecDigitalBlocks(HybridMode mode) => MetaBlocks(mode);
    internal static int SpecDigitalCells(HybridMode mode) => MetaCells(mode);
    internal static int SpecStrengthBytes(HybridMode mode) => CompactBytes(mode);
    internal static int[] SpecCellOrder(int count) => CellOrder(count);
    internal static int SpecStrength(double meanSquare) => QuantizeStrength(meanSquare);
    internal static int[] SpecAverages(DecodedPicture picture, HybridMode mode) { using var scope = Use(mode); return Describe(picture, mode).Dc; }

    internal static byte[] SpecPack(int[] strengths, int[] planes)
    {
        var output = new List<byte>();
        CodeStrengths((int[])strengths.Clone(), planes, output, null);
        return output.ToArray();
    }

    internal static int[] SpecCharacters(string text, int chars)
    {
        var bits = new List<byte>();
        AddText(bits, text, chars);
        return Enumerable.Range(0, chars).Select(i => Enumerable.Range(0, 6).Aggregate(0, (v, b) => v << 1 | bits[6 * i + b])).ToArray();
    }

    // ---- mixing the analog numbers ----

    private const int GroupSize = 32;
    private static readonly double[,] Hadamard = MakeHadamard(GroupSize);

    private static double[,] MakeHadamard(int n)
    {
        var h = new double[n, n];
        h[0, 0] = 1;
        for (int size = 1; size < n; size *= 2)
            for (int i = 0; i < size; i++)
                for (int j = 0; j < size; j++)
                {
                    h[i + size, j] = h[i, j];
                    h[i, j + size] = h[i, j];
                    h[i + size, j + size] = -h[i, j];
                }
        double scale = 1 / Math.Sqrt(n);
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) h[i, j] *= scale;
        return h;
    }

    /// <summary>Group g holds the numbers g, g + G, g + 2G ... (G groups): the numbers go strongest
    /// first, so each group has strong and weak ones alike. Its sent values are the group's numbers
    /// mixed by a Hadamard matrix, in places g * 32 to g * 32 + 31.</summary>
    private static int Groups(int dims) => dims / GroupSize;

    private static double[] Mix(double[] x)
    {
        int groups = Groups(x.Length);
        var t = new double[x.Length];
        for (int g = 0; g < groups; g++)
            for (int r = 0; r < GroupSize; r++)
            {
                double v = 0;
                for (int m = 0; m < GroupSize; m++) v += Hadamard[r, m] * x[g + groups * m];
                t[g * GroupSize + r] = v;
            }
        return t;
    }

    /// <summary>The best guess (least mean squared error) of every number, each group from all its
    /// tones together: heard = strength x mixed(scale x number) + noise.</summary>
    private static double[] Unmix(double[] heard, double[] amp, double[] noise, double[] scale, double[] lambda, double[]? mean = null)
    {
        // With prior middles (from the base picture): guess = middle + the usual guess of what's left.
        if (mean is not null)
        {
            var mixed = Mix(mean.Select((m, i) => m * scale[i]).ToArray());
            heard = heard.Select((v, i) => v - amp[i] * mixed[i]).ToArray();
        }
        int dims = heard.Length, groups = Groups(dims);
        var guess = new double[dims];
        Parallel.For(0, groups, () => (new double[GroupSize, GroupSize], new double[GroupSize, GroupSize], new double[GroupSize]), (g, _, work) =>
        {
            var (b, m, u) = work;
            const int L = GroupSize;
            // B = A W S: row r is tone r's strength times the mixing row, column m scaled by number m's scale.
            for (int r = 0; r < L; r++)
                for (int c = 0; c < L; c++) b[r, c] = amp[g * L + r] * Hadamard[r, c] * scale[g + groups * c];
            // M = B Lambda B^T + noise.
            for (int r = 0; r < L; r++)
                for (int c = 0; c <= r; c++)
                {
                    double v = 0;
                    for (int q = 0; q < L; q++) v += b[r, q] * lambda[g + groups * q] * b[c, q];
                    if (r == c) v += noise[g * L + r] + 1e-12;
                    m[r, c] = m[c, r] = v;
                }
            // Solve M u = heard (Cholesky).
            for (int j = 0; j < L; j++)
            {
                double d = m[j, j];
                for (int q = 0; q < j; q++) d -= m[j, q] * m[j, q];
                d = Math.Sqrt(Math.Max(d, 1e-18));
                m[j, j] = d;
                for (int i = j + 1; i < L; i++)
                {
                    double v = m[i, j];
                    for (int q = 0; q < j; q++) v -= m[i, q] * m[j, q];
                    m[i, j] = v / d;
                }
            }
            for (int i = 0; i < L; i++)
            {
                double v = heard[g * L + i];
                for (int q = 0; q < i; q++) v -= m[i, q] * u[q];
                u[i] = v / m[i, i];
            }
            for (int i = L - 1; i >= 0; i--)
            {
                double v = u[i];
                for (int q = i + 1; q < L; q++) v -= m[q, i] * u[q];
                u[i] = v / m[i, i];
            }
            // x = Lambda B^T u.
            for (int c = 0; c < L; c++)
            {
                double v = 0;
                for (int r = 0; r < L; r++) v += b[r, c] * u[r];
                guess[g + groups * c] = lambda[g + groups * c] * v + (mean is null ? 0 : mean[g + groups * c]);
            }
            return work;
        }, _ => { });
        return guess;
    }

    /// <summary>What the receiver's front end heard: every symbol's tone values (zero for a symbol not
    /// heard), which symbols were heard, and how far off the tuning and the sound cards' clocks were.</summary>
    private sealed record Heard(Complex[,] Y, bool[] Present, double OffsetHz, double ClockPpm, Timing Timing, int[] Starts, double Score = -1)
    {
        public double Share => Present.Count(p => p) / (double)Present.Length;
    }

    /// <summary>Where the receiver found the symbols: the first symbol start in the audio and the step
    /// between them, the part-tone tuning, the whole tones off, and which window is the first symbol.</summary>
    private sealed record Timing(double First, double Step, double Offset, int Shift, int A, double Drift);

    internal static string LastListen = "";
    internal static bool LastBaseArrived;

    /// <summary>One stretch of sound being searched or decoded: what's worked out from it once, for everything that
    /// reads it, and the way to stop the work (a search or decode given up on).</summary>
    private sealed class Stretch(float[] audio, CancellationToken cancel = default)
    {
        public float[] Audio { get; } = audio;
        public CancellationToken Cancel { get; } = cancel;
        private (double[] Re, double[] Im)? _analytic;

        public (double[] Re, double[] Im) Analytic
        {
            get
            {
                Cancel.ThrowIfCancellationRequested();
                return _analytic ??= HybridPicture.Analytic(Audio);
            }
        }
    }

    /// <summary>What the guards say of the timing: the first symbol start in the audio and the step between them, the
    /// part-tone tuning, the sound cards' clock difference, and how many blocks could be timed.</summary>
    private sealed record Guards(double First, double Step, double Offset, double Drift, int Blocks);

    /// <summary>The timing and the part-tone tuning, from each symbol's guard (a copy of its own end): matched block by
    /// block through the sound, a straight line through the blocks giving the clock difference.</summary>
    private static Guards GuardTiming(Stretch sound)
    {
        int FftSize = HybridPicture.FftSize, Guard = HybridPicture.Guard, SymbolLength = HybridPicture.SymbolLength;
        int len = sound.Audio.Length;
        var (xr, xi) = sound.Analytic;
        double drift, offset = 0;
        int blocksTimed = 0;
        // 1. The guard's match, block by block.
        const int blockSymbols = 48;
        int blockLength = blockSymbols * SymbolLength;
        var found = new List<(double At, double Tau, double Weight, Complex P)>();
        for (int b0 = 0; b0 + blockLength + SymbolLength + FftSize < len; b0 += blockLength)
        {
            sound.Cancel.ThrowIfCancellationRequested();
            int span = blockLength + SymbolLength;
            // Running sums of x[i] conj(x[i + N]) over a guard's length.
            var wr = new double[span];
            var wi = new double[span];
            double sr = 0, si = 0;
            for (int i = 0; i < span + Guard - 1 && b0 + i + FftSize < len; i++)
            {
                int n = b0 + i;
                double ar = xr[n], ai = xi[n], cr = xr[n + FftSize], ci = xi[n + FftSize];
                sr += ar * cr + ai * ci; si += ai * cr - ar * ci;
                if (i >= Guard)
                {
                    int o = n - Guard;
                    double pr = xr[o], pi = xi[o], qr = xr[o + FftSize], qi = xi[o + FftSize];
                    sr -= pr * qr + pi * qi; si -= pi * qr - pr * qi;
                }
                if (i >= Guard - 1 && i - Guard + 1 < span) { wr[i - Guard + 1] = sr; wi[i - Guard + 1] = si; }
            }
            var fr = new double[SymbolLength];
            var fi = new double[SymbolLength];
            for (int t = 0; t < SymbolLength; t++)
                for (int m = 0; m < blockSymbols; m++) { fr[t] += wr[t + m * SymbolLength]; fi[t] += wi[t + m * SymbolLength]; }
            // A steady tone (a birdie, a carrier) matches itself one symbol on wherever the window is: the same
            // value at every timing. Taken off, so it can't hide the guard's peak.
            double mr = fr.Average(), mi = fi.Average();
            for (int t = 0; t < SymbolLength; t++) { fr[t] -= mr; fi[t] -= mi; }
            var mag = new double[SymbolLength];
            for (int t = 0; t < SymbolLength; t++) mag[t] = Math.Sqrt(fr[t] * fr[t] + fi[t] * fi[t]);
            int best = 0;
            for (int t = 1; t < SymbolLength; t++) if (mag[t] > mag[best]) best = t;
            double mean = mag.Average();
            if (mag[best] < 3 * mean) continue;   // no signal in this block (or too weak to tell)
            double l = mag[(best - 1 + SymbolLength) % SymbolLength], r = mag[(best + 1) % SymbolLength], c = mag[best];
            double frac = (l - r) / (2 * (l - 2 * c + r) - 1e-12);
            found.Add((b0, best + Math.Clamp(frac, -0.5, 0.5), (c - mean) / mean, new Complex(fr[best], fi[best])));
        }

        double tau0, step, first;
        if (found.Count == 0) { tau0 = 0; drift = 0; }
        else
        {
            // Unwrap (a clock difference walks the timing along), then a weighted straight line.
            var taus = new double[found.Count];
            taus[0] = found[0].Tau;
            for (int i = 1; i < found.Count; i++)
            {
                double t = found[i].Tau;
                while (t - taus[i - 1] > SymbolLength / 2.0) t -= SymbolLength;
                while (t - taus[i - 1] < -SymbolLength / 2.0) t += SymbolLength;
                taus[i] = t;
            }
            double sw = 0, sx = 0, sy = 0, sxx = 0, sxy = 0;
            for (int i = 0; i < found.Count; i++)
            {
                double w = found[i].Weight, x = found[i].At;
                sw += w; sx += w * x; sy += w * taus[i]; sxx += w * x * x; sxy += w * x * taus[i];
            }
            double den = sw * sxx - sx * sx;
            drift = found.Count >= 3 && Math.Abs(den) > 1e-9 ? (sw * sxy - sx * sy) / den : 0;
            tau0 = (sy - drift * sx) / sw;
            // The tuning, from how the guard's match turned (to within half a tone).
            Complex p = 0;
            foreach (var f in found) p += f.P / Math.Max(f.P.Magnitude, 1e-30) * f.Weight;
            offset = -p.Phase * Rate / (2 * Math.PI * FftSize);
        }

        // 2. Take that much tuning off, and read every symbol that's all in the audio.
        // The line gives each symbol's start modulo the symbol length, as it walks along: the symbol starts
        // are where position - line(position) is a whole number of symbols: (tau0 + n L) / (1 - drift).
        step = SymbolLength / (1 - drift);
        first = tau0 / (1 - drift);
        first -= Math.Floor(first / step) * step;                 // the first symbol start in the audio
        blocksTimed = found.Count;
        return new Guards(first, step, offset, drift, blocksTimed);
    }

    /// <summary>Every symbol that's all in the audio, read with this much tuning taken off.</summary>
    private static (List<Complex[]> Windows, List<int> Starts) ReadSymbols(Stretch sound, double first, double step, double offset)
    {
        int FftSize = HybridPicture.FftSize, Guard = HybridPicture.Guard, Early = HybridPicture.Early;
        int len = sound.Audio.Length;
        var (xr, xi) = sound.Analytic;
        var windows = new List<Complex[]>();
        var starts = new List<int>();
        int maxShift = MaxShift;
        int lo = FirstCarrier - maxShift, hi = LastCarrier + maxShift;
        var re = new double[FftSize];
        var im = new double[FftSize];
        for (int j = 0; ; j++)
        {
            sound.Cancel.ThrowIfCancellationRequested();
            double pos = first + j * step + Guard - Early;
            int at = (int)Math.Floor(pos);
            if (at + FftSize >= len) break;
            starts.Add(at);
            if (at < 0) { windows.Add(new Complex[hi + 1]); continue; }
            double frac = pos - at;
            for (int i = 0; i < FftSize; i++)
            {
                int n = at + i;
                var (sn, cs) = Math.SinCos(-2 * Math.PI * offset * n / Rate);
                re[i] = xr[n] * cs - xi[n] * sn;
                im[i] = xr[n] * sn + xi[n] * cs;
            }
            RFpix.Dsp.Fft.Transform(re, im);
            var v = new Complex[hi + 1];
            for (int k = lo; k <= hi; k++)
                v[k] = new Complex(re[k], im[k]) * Complex.FromPolarCoordinates(1, 2 * Math.PI * k * frac / FftSize);
            windows.Add(v);
        }
        return (windows, starts);
    }

    /// <summary>Whole tones the tuning may be off, either way, that the steady pilots are looked for.</summary>
    private static int MaxShift => Math.Min(4, FirstCarrier - 1);

    // ---- the pilots' signs, matched at every place at once ----

    /// <summary>One speed's steady-pilot signs from each symbol to the next, ready to be matched (transformed), in an
    /// array <paramref name="n"/> long.</summary>
    private static (double[] Re, double[] Im) SignSpectrum(HybridMode mode, int n)
    {
        int total = SyncSymbols + DataSymbols(mode);
        var signs = SignPatterns.GetOrAdd(mode.Id, id => MakeSigns(20000, id));
        var re = new double[n];
        var im = new double[n];
        for (int a = SyncSymbols; a + 1 < total; a++) re[a] = signs[a - SyncSymbols] * signs[a + 1 - SyncSymbols];
        RFpix.Dsp.Fft.Transform(re, im);
        return (re, im);
    }

    /// <summary>One pilot's turns from symbol to symbol, transformed (the array <paramref name="n"/> long).</summary>
    private static (double[] Re, double[] Im) TurnSpectrum(IReadOnlyList<Complex> turns, int n)
    {
        var re = new double[n];
        var im = new double[n];
        for (int j = 0; j < turns.Count; j++) { re[j] = turns[j].Real; im[j] = turns[j].Imaginary; }
        RFpix.Dsp.Fft.Transform(re, im);
        return (re, im);
    }

    /// <summary>How well the turns fit a speed's signs with turn j taken as symbol j + A, for every A from
    /// -<paramref name="before"/>: added to <paramref name="scores"/>[A + before]. A correlation, worked by FFT (working
    /// it place by place took most of a search's time: Dec 27, 2026).</summary>
    private static void AddMatch((double[] Re, double[] Im) turns, (double[] Re, double[] Im) signs, double[] scores, int before,
                                 double[] re, double[] im)
    {
        int n = signs.Re.Length;
        for (int f = 0; f < n; f++)
        {
            int g = (n - f) & (n - 1);
            double tr = turns.Re[g], ti = turns.Im[g], sr = signs.Re[f], si = signs.Im[f];
            re[f] = tr * sr - ti * si;
            im[f] = -(tr * si + ti * sr);   // turned over, so the forward transform works backwards
        }
        RFpix.Dsp.Fft.Transform(re, im);
        for (int i = 0; i < scores.Length; i++)
        {
            int a = (i - before) & (n - 1);
            scores[i] += Math.Sqrt(re[a] * re[a] + im[a] * im[a]) / n;
        }
    }

    /// <summary>For the tests: one pilot's turns matched against a speed's signs at every place from -turns.Count to the
    /// transmission's end.</summary>
    internal static double[] MatchSigns(Complex[] turns, HybridMode mode)
    {
        int total = SyncSymbols + DataSymbols(mode), n = 1;
        while (n < total + turns.Length + 1) n <<= 1;
        var scores = new double[turns.Length + 1 + total];
        AddMatch(TurnSpectrum(turns, n), SignSpectrum(mode, n), scores, turns.Length + 1, new double[n], new double[n]);
        return scores;
    }

    /// <summary>For each speed: the whole tones off tune, and which symbol each window is, from the steady pilots'
    /// signs, symbol to symbol.</summary>
    private static (double Score, int Shift, int A)[] MatchPilots(List<Complex[]> windows, IReadOnlyList<HybridMode> speeds,
                                                                  CancellationToken cancel)
    {
        int count = windows.Count;
        var totals = speeds.Select(m => SyncSymbols + DataSymbols(m)).ToArray();
        int n = 1;
        while (n < totals.Max() + count) n <<= 1;
        var signs = speeds.Select(m => SignSpectrum(m, n)).ToArray();
        var best = speeds.Select(_ => (Score: -1.0, Shift: 0, A: 0)).ToArray();
        var steady = new[] { FirstCarrier, MidPilot, LastCarrier };
        var d = new Complex[Math.Max(count - 1, 0)];
        var re = new double[n];
        var im = new double[n];
        for (int shift = -MaxShift; shift <= MaxShift; shift++)
        {
            cancel.ThrowIfCancellationRequested();
            var turns = new (double[] Re, double[] Im)[steady.Length];
            for (int q = 0; q < steady.Length; q++)
            {
                for (int j = 0; j + 1 < count; j++) d[j] = windows[j][steady[q] + shift] * Complex.Conjugate(windows[j + 1][steady[q] + shift]);
                turns[q] = TurnSpectrum(d, n);
            }
            for (int m = 0; m < speeds.Count; m++)
            {
                var scores = new double[count + totals[m]];
                foreach (var turn in turns) AddMatch(turn, signs[m], scores, count, re, im);
                for (int i = 0; i < scores.Length; i++)
                    if (scores[i] > best[m].Score) best[m] = (scores[i], shift, i - count);
            }
        }
        return best;
    }

    /// <summary>A speed's best fit: how good, the whole tones off, which window is the first symbol, the part-tone
    /// tuning it was read with, the symbols so read, and the timing.</summary>
    private sealed record Tuned(double Score, int Shift, int A, double Offset, List<Complex[]> Windows, List<int> Starts, Guards Timing)
    {
        public double First => Timing.First;
        public double Step => Timing.Step;
    }

    /// <summary>The steady pilots are looked for up to 4 whole tones either side (about 190 Hz). Two SSB radios can be
    /// further apart than that (seen Nov 29, 2026: an IC-9700 heard on an FT-991A about 225 Hz low, never found): so
    /// also 9 tones (about 420 Hz) either way, and the best kept. For each of the speeds (of one signal shape).</summary>
    private static Tuned[] Tune(Stretch sound, IReadOnlyList<HybridMode> speeds, Guards timing)
    {
        Tuned[] Search(double offset)
        {
            var (windows, starts) = ReadSymbols(sound, timing.First, timing.Step, offset);
            return MatchPilots(windows, speeds, sound.Cancel)
                .Select(m => new Tuned(m.Score, m.Shift, m.A, offset, windows, starts, timing)).ToArray();
        }
        var best = Search(timing.Offset);
        var moved = new bool[best.Length];
        foreach (double coarse in new[] { -9 * ToneHz, 9 * ToneHz })
        {
            var other = Search(timing.Offset + coarse);
            for (int m = 0; m < best.Length; m++)
                if (!moved[m] && other[m].Score > best[m].Score * CoarseMargin) { best[m] = other[m]; moved[m] = true; }
        }
        return best;
    }

    /// <summary>Finds the signal in the audio and reads every symbol, working out for itself:
    ///   - the timing and any difference between the sound cards' clocks (GuardTiming);
    ///   - the tuning: the guard's match also turns by how far off tune the signal is (up to half a tone),
    ///     and the steady pilots then show any whole tones more;
    ///   - which symbol is which, from the pilots' signs, which never repeat their pattern: so a station that
    ///     starts listening partway through still knows where it is, and treats what it missed as unknown.</summary>
    private static Heard Listen(Stretch sound, HybridMode mode, Timing? known = null)
    {
        // The shape, read once (these are used for every sample).
        int FftSize = HybridPicture.FftSize, SymbolLength = HybridPicture.SymbolLength;
        int total = SyncSymbols + DataSymbols(mode);
        List<Complex[]> windows;
        List<int> starts;
        double first, step, offset, drift, bestScore = -1;
        int bestShift, bestA, blocksTimed = 0;
        if (known is not null)
        {
            (step, first, offset, drift, bestShift, bestA) = (known.Step, known.First, known.Offset, known.Drift, known.Shift, known.A);
            (windows, starts) = ReadSymbols(sound, first, step, offset);
        }
        else
        {
            var tuned = Tune(sound, [mode], GuardTiming(sound))[0];
            (step, first, offset, drift, blocksTimed) = (tuned.Step, tuned.First, tuned.Offset, tuned.Timing.Drift, tuned.Timing.Blocks);
            (windows, starts, bestScore, bestShift, bestA) = (tuned.Windows, tuned.Starts, tuned.Score, tuned.Shift, tuned.A);
        }
        int count = windows.Count;
        if (known is null) LastListen = $"shift {bestShift}, first symbol at window {-bestA}, part-tone offset {offset:0.00} Hz, {blocksTimed} blocks timed, first start {first:0.0}, drift {drift * 1e6:0.0} ppm";
        var y = new Complex[total, FftSize];
        var present = new bool[total];
        var symbolStarts = new int[total];
        for (int a = 0; a < total; a++)
        {
            int j = a - bestA;
            if (j < 0 || j >= count) continue;
            var w = windows[j];
            if (w[FirstCarrier] == Complex.Zero && w[LastCarrier] == Complex.Zero) continue;   // before the audio began
            present[a] = true;
            symbolStarts[a] = starts[j];
            // A whole number of tones off also turns each symbol's phase by a fixed step (its window starts
            // aren't whole cycles of that offset apart): taken off here, so the path looks as steady as it is.
            var turn = Complex.FromPolarCoordinates(1, -2 * Math.PI * bestShift * (double)starts[j] / FftSize);
            foreach (int k in Carriers) y[a, k] = w[k + bestShift] * turn;
        }
        return new Heard(y, present, offset + bestShift * ToneHz, drift * 1e6, new Timing(first, step, offset, bestShift, bestA, drift), symbolStarts, bestScore);
    }

    /// <summary>Refines the tuning and the sound cards' clock difference from the pilots, over the whole
    /// transmission: the guards alone get them only roughly on a weak signal (at -6 dB, 1-3 Hz and tens of ppm
    /// out, which smears the path the receiver measures). The tuning: how the steady pilots turn from symbol
    /// to symbol. The clock: how the pilots' phase slope across the tones (where in the window the symbol
    /// sits) walks along, block by block. Then the sound is read again with both corrected.</summary>
    private static Heard RefineTimed(Stretch sound, HybridMode mode, Heard heard)
    {
        int total = SyncSymbols + DataSymbols(mode);
        var y = heard.Y;
        var t = heard.Timing;
        Complex LsAt(int a, int k) => a < SyncSymbols ? y[a, k] / SyncValues[k] : y[a, k] / Pilot(k, a - SyncSymbols);
        bool PilotAt(int a, int k) => a < SyncSymbols || IsPilot(k, a - SyncSymbols);

        // The tuning: the steady pilots from one symbol to the next.
        Complex turn = 0;
        var steady = new[] { FirstCarrier, MidPilot, LastCarrier };
        for (int a = 0; a + 1 < total; a++)
        {
            if (!heard.Present[a] || !heard.Present[a + 1]) continue;
            foreach (int k in steady) turn += LsAt(a + 1, k) * Complex.Conjugate(LsAt(a, k));
        }
        double symbolSeconds = t.Step / Rate;
        double dHz = turn.Magnitude > 0 ? turn.Phase / (2 * Math.PI * symbolSeconds) : 0;

        // The clock: the phase slope across the tones (pilots 4 tones apart), block by block.
        const int block = 48;
        var points = new List<(double Window, double Phase, double Weight)>();
        for (int a0 = 0; a0 < total; a0 += block)
        {
            Complex sum = 0;
            double n = 0;
            for (int a = a0; a < Math.Min(total, a0 + block); a++)
            {
                if (!heard.Present[a]) continue;
                for (int k = FirstCarrier; k + 4 <= LastCarrier; k++)
                    if (PilotAt(a, k) && PilotAt(a, k + 4)) { sum += LsAt(a, k + 4) * Complex.Conjugate(LsAt(a, k)); n++; }
            }
            if (n == 0 || sum.Magnitude == 0) continue;
            int mid = Math.Min(total, a0 + block / 2);
            points.Add((mid - t.A, sum.Phase, sum.Magnitude));
        }
        double dStep = 0, mean = 0;
        if (points.Count >= 3)
        {
            // Unwrap, then a weighted straight line: the slope is how fast the symbol walks across the window.
            var ph = new double[points.Count];
            ph[0] = points[0].Phase;
            for (int i = 1; i < points.Count; i++)
            {
                double v = points[i].Phase;
                while (v - ph[i - 1] > Math.PI) v -= 2 * Math.PI;
                while (v - ph[i - 1] < -Math.PI) v += 2 * Math.PI;
                ph[i] = v;
            }
            double sw = 0, sx = 0, sy = 0, sxx = 0, sxy = 0;
            for (int i = 0; i < points.Count; i++)
            {
                double w = points[i].Weight, x = points[i].Window;
                sw += w; sx += w * x; sy += w * ph[i]; sxx += w * x * x; sxy += w * x * ph[i];
            }
            double den = sw * sxx - sx * sx;
            double slope = Math.Abs(den) > 1e-12 ? (sw * sxy - sx * sy) / den : 0;   // radians per window
            mean = sx / sw;
            // A window starting tau samples late turns tone k by 2 pi k tau / N: over 4 tones, 8 pi tau / N.
            dStep = slope * FftSize / (8 * Math.PI);   // samples per window that the windows walk late
        }
        double step = t.Step - dStep;
        double first = t.First + dStep * mean;         // the middle of the transmission stays where it was
        double drift = 1 - SymbolLength / step;
        return Listen(sound, mode, new Timing(first, step, t.Offset + dHz, t.Shift, t.A, drift));
    }

    /// <summary>The audio in its "analytic" form: the sound and the same a quarter turn on.</summary>
    internal static (double[] Re, double[] Im) Analytic(float[] audio)
    {
        int n = 1;
        while (n < audio.Length) n *= 2;
        var re = new double[n];
        var im = new double[n];
        for (int i = 0; i < audio.Length; i++) re[i] = audio[i];
        RFpix.Dsp.Fft.Transform(re, im);
        for (int k = 1; k < n / 2; k++) { re[k] *= 2; im[k] *= 2; }
        for (int k = n / 2 + 1; k < n; k++) { re[k] = 0; im[k] = 0; }
        for (int k = 0; k < n; k++) im[k] = -im[k];
        RFpix.Dsp.Fft.Transform(re, im);
        for (int k = 0; k < n; k++) { re[k] /= n; im[k] = -im[k] / n; }
        return (re, im);
    }

    /// <summary>Measures the path on every tone of every symbol from the pilots: a Wiener filter over
    /// the nearest 16 pilots, for a path whose echoes are up to 4 ms apart and whose fading speed is
    /// judged from the pilots themselves (by which speed predicts left-out pilots best).</summary>
    private sealed class ChannelEstimator
    {
        // The shape, read once (used for every tone of every symbol).
        private readonly int FirstCarrier = HybridPicture.FirstCarrier, LastCarrier = HybridPicture.LastCarrier;
        private readonly double SymbolSeconds = HybridPicture.SymbolSeconds, ToneHz = HybridPicture.ToneHz, Centre = (double)HybridPicture.Early / Rate;
        private readonly Complex[,] _y;
        private readonly int _symbols;
        private readonly bool[,] _pilot;
        private readonly Complex[,] _ls;     // the path at each pilot, as received
        private double _sigma;               // fading speed (standard deviation of the Doppler, Hz)
        public double Noise { get; private set; }
        public double ChannelPower { get; private set; }
        /// <summary>How far off each pilot is from what its neighbours say it should be, on average, as a share of its
        /// strength: the noise and the path's own changes together (0: exactly as they say; 1 or more: no telling).</summary>
        public double Miss { get; private set; } = 1;
        public double NoiseScale { get; set; } = 1;   // set from the digital part once it's read
        public double DopplerHz => 2 * _sigma;

        /// <summary>Measure the noise tone by tone (HybridPicture.ToneNoise).</summary>
        public bool ByTone { get; init; }
        private double[]? _toneFactor;       // each tone's noise against the average (1: average); null: all alike

        /// <summary>The noise on a tone: the average, or (measured tone by tone) that tone's own.</summary>
        public double NoiseAt(int k) => _toneFactor is { } f ? Noise * f[k] : Noise;
        private double _spread = 0.004;      // how far apart the echoes are, in seconds (judged from the pilots)
        public static int Nearest { get; set; } = 16;   // pilots used for each tone's path
        private const int WinS = 8, WinK = 12;
        private Complex[,] _corr = new Complex[2 * WinS + 1, 2 * WinK + 1];
        private (int Ds, int Dk)[] _byCorr = Array.Empty<(int, int)>();

        /// <summary>Works out how alike the path is at every offset in the window, for the current
        /// fading speed and echo spread, and the offsets in order of how alike (most first).</summary>
        private void Tabulate()
        {
            _byCorr = Array.Empty<(int, int)>();
            var list = new List<(int, int, double)>();
            for (int ds = -WinS; ds <= WinS; ds++)
                for (int dk = -WinK; dk <= WinK; dk++)
                {
                    var c = Corr(ds, dk);
                    _corr[ds + WinS, dk + WinK] = c;
                    list.Add((ds, dk, c.Magnitude));
                }
            _byCorr = list.OrderByDescending(x => x.Item3).Select(x => (x.Item1, x.Item2)).ToArray();
        }

        public ChannelEstimator(Complex[,] y, int symbols, bool[] present)
        {
            _y = y;
            _symbols = symbols;
            _pilot = new bool[symbols, FftSize];
            _ls = new Complex[symbols, FftSize];
            for (int s = 0; s < symbols; s++)
                foreach (int k in Carriers)
                {
                    bool p = present[s] && (s < SyncSymbols || IsPilot(k, s - SyncSymbols));
                    _pilot[s, k] = p;
                    if (p) _ls[s, k] = y[s, k] / (s < SyncSymbols ? SyncValues[k] : Pilot(k, s - SyncSymbols));
                }
        }

        /// <summary>A data tone whose value is known (or decided): it counts as a pilot from now on.</summary>
        public void AddKnown(int s, int k, Complex x)
        {
            if (_pilot[s, k] || x == Complex.Zero) return;
            _pilot[s, k] = true;
            _ls[s, k] = _y[s, k] / x;
        }

        public void Fit()
        {
            var pilots = new List<(int S, int K)>();
            for (int s = 0; s < _symbols; s++) foreach (int k in Carriers) if (_pilot[s, k]) pilots.Add((s, k));
            _toneFactor = null;   // measured again below, after the path (with every tone alike meanwhile)
            double raw = pilots.Average(p => _ls[p.S, p.K].Magnitude * _ls[p.S, p.K].Magnitude);
            var random = new Random(5);
            var sample = Enumerable.Range(0, 1500).Select(_ => pilots[random.Next(pilots.Count)]).ToList();
            Noise = raw * 0.05;
            ChannelPower = raw;
            _sigma = 0.5;
            Tabulate();
            for (int round = 0; round < 3; round++)
            {
                double best = double.MaxValue, bestSigma = _sigma, bestSpread = _spread, bestMse = 0;
                foreach (double sigma in new[] { 0.05, 0.25, 0.5, 1.0, 2.0, 5.0 })
                foreach (double spread in new[] { 0.0005, 0.001, 0.002, 0.004 })
                {
                    _sigma = sigma;
                    _spread = spread;
                    Tabulate();
                    double err = 0, mse = 0;
                    foreach (var (s, k) in sample)
                    {
                        var (h, m) = Estimate(s, k, leaveOut: true);
                        err += (h - _ls[s, k]).Magnitude * (h - _ls[s, k]).Magnitude;
                        mse += m;
                    }
                    err /= sample.Count; mse /= sample.Count;
                    if (err < best) { best = err; bestSigma = sigma; bestSpread = spread; bestMse = mse; }
                }
                _sigma = bestSigma;
                _spread = bestSpread;
                Tabulate();
                // What's left over is the noise (on a pilot: its own noise) plus the prediction's own error.
                Noise = Math.Max(raw * 1e-5, (best - bestMse) / 1.0);
                ChannelPower = Math.Max(raw - Noise, raw * 1e-3);
                Miss = best / raw;
            }
            if (ByTone) MeasureToneNoise(pilots);
        }

        /// <summary>Each tone's noise against the average: what's left over at each pilot (and known tone) once the
        /// path is predicted from the others, less the prediction's own error, by tone, smoothed over the tones
        /// either side, and pulled toward the average where a tone has few pilots.</summary>
        private void MeasureToneNoise(List<(int S, int K)> pilots)
        {
            const int MostPerTone = 96, Side = 2, Few = 24;
            var sum = new double[FftSize];
            var sumSq = new double[FftSize];
            var count = new int[FftSize];
            foreach (var group in pilots.Where(p => p.S >= SyncSymbols).GroupBy(p => p.K))
            {
                var list = group.ToList();
                int step = Math.Max(1, list.Count / MostPerTone);
                for (int i = 0; i < list.Count; i += step)
                {
                    var (s, k) = list[i];
                    var (h, m) = Estimate(s, k, leaveOut: true);
                    double e = (h - _ls[s, k]).Magnitude * (h - _ls[s, k]).Magnitude - m;
                    sum[k] += e;
                    sumSq[k] += e * e;
                    count[k]++;
                }
            }
            int total = Carriers.Sum(k => count[k]);
            if (total == 0) return;
            double average = Math.Max(Carriers.Sum(k => sum[k]) / total, 1e-30);

            // The safeguard (Dan, Dec 11, 2026): is the noise really uneven, or do the tones differ only as much as
            // chance gives with this many pilots? Each tone's average against the whole band's, in units of how far
            // chance alone would put it (from how much the pilots spread around their own tone's average): about 1
            // when the noise is even. Below the threshold every tone keeps the one noise figure, as before.
            double within = 0;
            int withinN = 0, tones = 0;
            foreach (int k in Carriers)
            {
                if (count[k] < 2) continue;
                double mean = sum[k] / count[k];
                within += sumSq[k] - count[k] * mean * mean;
                withinN += count[k] - 1;
            }
            double spread = withinN > 0 ? Math.Max(within / withinN, 1e-30) : 0;
            double between = 0;
            foreach (int k in Carriers)
            {
                if (count[k] < 2) continue;
                double d = sum[k] / count[k] - average;
                between += count[k] * d * d;
                tones++;
            }
            Unevenness = spread > 0 && tones > 1 ? between / (tones - 1) / spread : 0;
            LastUnevenness = Unevenness;
            if (Unevenness < UnevenThreshold) return;

            var factor = new double[FftSize];
            foreach (int k in Carriers)
            {
                double s = 0;
                int n = 0;
                for (int j = Math.Max(FirstCarrier, k - Side); j <= Math.Min(LastCarrier, k + Side); j++) { s += sum[j]; n += count[j]; }
                // Pulled toward the average by a few pilots' worth (so a tone with little to go on stays near it).
                double own = (s + Few * average) / (n + Few);
                factor[k] = Math.Clamp(own / average, 0.1, 30);
            }
            double mean2 = Carriers.Average(k => factor[k]);
            foreach (int k in Carriers) factor[k] /= mean2;
            _toneFactor = factor;
        }

        /// <summary>How uneven the noise measured across the tones was, against what chance alone gives (about 1 when
        /// it's even; 0 until measured).</summary>
        public double Unevenness { get; private set; }

        /// <summary>The path at (symbol, tone), and how far off that guess may be (its mean squared error).</summary>
        public (Complex H, double Mse) At(int s, int k) => Estimate(s, k, leaveOut: false);

        private (Complex H, double Mse) Estimate(int s, int k, bool leaveOut)
        {
            var near = new List<(int S, int K, double D)>();
            foreach (var (ds, dk) in _byCorr)
            {
                int ss = s + ds, kk = k + dk;
                if (ss < 0 || ss >= _symbols || kk < FirstCarrier || kk > LastCarrier || !_pilot[ss, kk]) continue;
                if (leaveOut && ds == 0 && dk == 0) continue;
                near.Add((ss, kk, 0));
                if (near.Count == Nearest) break;
            }
            int n = Math.Min(Nearest, near.Count);
            var r = new Complex[n, n + 1];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                    r[i, j] = ChannelPower * Corr(near[i].S - near[j].S, near[i].K - near[j].K) + (i == j ? NoiseAt(near[i].K) : 0);
                r[i, n] = ChannelPower * Corr(near[i].S - s, near[i].K - k);   // pilot i with the wanted cell
            }
            var rhs = new Complex[n];
            for (int i = 0; i < n; i++) rhs[i] = r[i, n];
            var w = Solve(r, n);
            Complex h = 0, dot = 0;
            for (int i = 0; i < n; i++)
            {
                h += Complex.Conjugate(w[i]) * _ls[near[i].S, near[i].K];
                dot += Complex.Conjugate(w[i]) * rhs[i];
            }
            double mse = Math.Max(0, ChannelPower - dot.Real);
            return (h, mse);
        }

        /// <summary>How alike the path is at two places this far apart (symbols, tones): fading with a
        /// bell-curve spread of speeds, and echoes spread evenly either side of 2 ms.</summary>
        private Complex Corr(int ds, int dk)
        {
            if (Math.Abs(ds) <= WinS && Math.Abs(dk) <= WinK && _byCorr.Length > 0) return _corr[ds + WinS, dk + WinK];
            double dt = ds * SymbolSeconds;
            double time = Math.Exp(-2 * Math.PI * Math.PI * _sigma * _sigma * dt * dt);
            double df = dk * ToneHz;
            double x = Math.PI * df * _spread;
            double spread = Math.Abs(x) < 1e-9 ? 1 : Math.Sin(x) / x;
            return time * spread * Complex.Exp(-Complex.ImaginaryOne * 2 * Math.PI * df * Centre);
        }

        /// <summary>Solves R w = r (r in column n of the matrix), by Gaussian elimination.</summary>
        private static Complex[] Solve(Complex[,] a, int n)
        {
            for (int c = 0; c < n; c++)
            {
                int p = c;
                for (int i = c + 1; i < n; i++) if (a[i, c].Magnitude > a[p, c].Magnitude) p = i;
                if (p != c) for (int j = 0; j <= n; j++) (a[c, j], a[p, j]) = (a[p, j], a[c, j]);
                var d = a[c, c];
                for (int i = c + 1; i < n; i++)
                {
                    var f = a[i, c] / d;
                    if (f == Complex.Zero) continue;
                    for (int j = c; j <= n; j++) a[i, j] -= f * a[c, j];
                }
            }
            var w = new Complex[n];
            for (int i = n - 1; i >= 0; i--)
            {
                var s = a[i, n];
                for (int j = i + 1; j < n; j++) s -= a[i, j] * w[j];
                w[i] = s / a[i, i];
            }
            return w;
        }
    }
}
