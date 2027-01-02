// HybridTiming.cs - RF-Hybrid when the sound's timing jumps (code review number 5; Dan, Dec 24, 2026).
//
// Sound that comes through a computer can lose a few milliseconds, or gain them: a web receiver's stream that
// stutters, a busy PC. The receiver (HybridPicture.Listen) puts one straight line through the whole transmission's
// timing, so everything after a jump was read in the wrong place. Here:
//   - TraceTiming follows the timing symbol by symbol, from each symbol's guard (a copy of its own end): the most
//     likely path through every possible timing, where a jump must be worth more than JumpCost to be believed;
//   - with no jump, nothing here is used, and the receiver works exactly as it did (so weak signals lose nothing);
//   - with one or more, ListenPieces reads each piece between jumps in its own place, works out from the pilots' signs
//     which symbols each piece holds, and treats the ones lost at the jump as not heard.
// Receive reads both ways, and uses the pieces only if the pilots fit clearly better; Find tries the pieces only
// when one straight line finds nothing.

using System.Numerics;

namespace RFpix.Hybrid;

public static partial class HybridPicture
{
    /// <summary>Follow jumps in the sound's timing. Off: one straight line, as before 0.9.5.</summary>
    public static bool FollowJumps { get; set; } = true;

    /// <summary>What a jump must be worth to be believed (as a log-likelihood; about ln of how many places and times
    /// a jump could be, and some).</summary>
    public static double JumpCost { get; set; } = 22;

    /// <summary>How many times less must be wrong when the sound is read piece by piece before that's used: an echo coming
    /// and going can look like a small jump, and then nothing is gained by following it.</summary>
    internal static double JumpGain { get; set; } = 1.1;

    /// <summary>A jump no longer than this (in samples: 2 ms) leaves the symbol it falls in worth reading.</summary>
    internal static int SmallJump { get; set; } = 96;

    /// <summary>The longest stretch lost or gained in one jump, in symbols (40: about a second).</summary>
    private const int MostSymbolsLost = 40;

    /// <summary>For the bench: how the last reception was read.</summary>
    [ThreadStatic] internal static string? LastPieces;

    /// <summary>Sound between two jumps: from sample Begin to End, its symbols starting at First + j Step; symbol j
    /// is the transmission's symbol j + A.</summary>
    private sealed record Piece(double Begin, double End, double First, int A = 0);

    /// <summary>The sound's timing, traced: the pieces between jumps, the step between symbols and the tuning (to within
    /// half a tone).</summary>
    private sealed record Trace(Piece[] Pieces, double Step, double Offset);

    /// <summary>For the bench: how many pieces the trace sees (1: no jump).</summary>
    internal static int CountPieces(float[] audio) => TraceTiming(new Stretch(audio))?.Pieces.Length ?? 1;

    /// <summary>Traces the timing through the sound. Null when there's no jump to be sure of (or nothing to follow).</summary>
    private static Trace? TraceTiming(Stretch sound)
    {
        const int Grid = 8;                       // samples between the timings tried (the guard's match is 192 wide each way)
        var audio = sound.Audio;
        int n = FftSize, g = Guard, period = SymbolLength, states = period / Grid;
        int slots = (audio.Length - n - g) / period - 1;
        if (slots < 24) return null;
        var (xr, xi) = sound.Analytic;

        // The guard's match at every timing of every symbol, against the sound's own strength there.
        var cr = new float[slots, states];
        var ci = new float[slots, states];
        double sr = 0, si = 0, e0 = 0, e1 = 0;
        for (int i = 0; i < slots * period + g; i++)
        {
            double ar = xr[i], ai = xi[i], br = xr[i + n], bi = xi[i + n];
            sr += ar * br + ai * bi; si += ai * br - ar * bi;
            e0 += ar * ar + ai * ai; e1 += br * br + bi * bi;
            if (i >= g)
            {
                int o = i - g;
                double pr = xr[o], pi = xi[o], qr = xr[o + n], qi = xi[o + n];
                sr -= pr * qr + pi * qi; si -= pi * qr - pr * qi;
                e0 -= pr * pr + pi * pi; e1 -= qr * qr + qi * qi;
            }
            int t = i - g + 1;
            if (t < 0 || t % Grid != 0) continue;
            int m = t / period, s = t % period / Grid;
            if (m >= slots) break;
            double norm = Math.Sqrt(Math.Max(e0, 0) * Math.Max(e1, 0)) + 1e-12;
            cr[m, s] = (float)(sr / norm); ci[m, s] = (float)(si / norm);
        }
        // A steady tone matches itself at every timing: each symbol's average taken off.
        double spread = 0;
        for (int m = 0; m < slots; m++)
        {
            double mr = 0, mi = 0;
            for (int s = 0; s < states; s++) { mr += cr[m, s]; mi += ci[m, s]; }
            mr /= states; mi /= states;
            for (int s = 0; s < states; s++) { cr[m, s] -= (float)mr; ci[m, s] -= (float)mi; }
        }

        // The tuning turns the match by the same angle everywhere: found from short blocks' peaks.
        const int block = 12;
        Complex turn = 0;
        for (int b = 0; b + block <= slots; b += block)
        {
            Complex best = 0;
            for (int s = 0; s < states; s++)
            {
                double r = 0, q = 0;
                for (int m = b; m < b + block; m++) { r += cr[m, s]; q += ci[m, s]; }
                if (r * r + q * q > best.Real * best.Real + best.Imaginary * best.Imaginary) best = new Complex(r, q);
            }
            turn += best * best.Magnitude;
        }
        if (turn == Complex.Zero) return null;
        var z = new float[slots, states];
        for (int round = 0; round < 2; round++)
        {
            double c = turn.Real / turn.Magnitude, d = turn.Imaginary / turn.Magnitude;
            spread = 0;
            for (int m = 0; m < slots; m++)
                for (int s = 0; s < states; s++)
                {
                    z[m, s] = (float)(cr[m, s] * c + ci[m, s] * d);
                    double across = ci[m, s] * c - cr[m, s] * d;   // a quarter turn from the match: noise alone
                    spread += across * across;
                }
            spread = Math.Sqrt(spread / ((double)slots * states));
            if (round == 1) break;
            // Again, from the best path (below) with the first angle.
            var (path, _, _) = BestPath(z, slots, states, period, Grid, spread, straight: false, sound.Cancel);
            Complex again = 0;
            for (int m = 0; m < slots; m++) again += new Complex(cr[m, path[m]], ci[m, path[m]]);
            if (again != Complex.Zero) turn = again;
        }

        var (line, _, lineScore) = BestPath(z, slots, states, period, Grid, spread, straight: true, sound.Cancel);
        var (bent, ppm, bentScore) = BestPath(z, slots, states, period, Grid, spread, straight: false, sound.Cancel);
        _ = line;
        if (bentScore <= lineScore) return null;

        double step = period / (1 - ppm * 1e-6);
        // Each stretch at one timing (the clocks' drift taken off) is a piece.
        int At(int m) => (int)(((bent[m] - Drifted(m, ppm, period, Grid)) % states + states) % states);
        // Is symbol m, beside a jump just before symbol j, spoiled? After a long jump, both are taken as lost (which one it
        // fell in is seldom sure); after a short one a symbol is mostly whole, and worth more than nothing, unless its guard
        // matches much worse than its neighbours' (silence put in, say).
        bool Spoiled(int m, int j)
        {
            int moved = Math.Abs(At(j) - At(j - 1));
            if (Math.Min(moved, states - moved) * Grid > SmallJump) return true;
            int side = m < j ? -1 : 1, count = 0;
            double near = 0;
            for (int i = 1; i <= 4; i++)
                if (m + side * i >= 0 && m + side * i < slots) { near += z[m + side * i, bent[m + side * i]]; count++; }
            return count > 0 && z[m, bent[m]] < 0.6 * near / count;
        }
        var pieces = new List<Piece>();
        int from = 0;
        for (int m = 1; m <= slots; m++)
        {
            if (m < slots && At(m) == At(from)) continue;
            int a0 = from + (from > 0 && Spoiled(from, from) ? 1 : 0), a1 = m - (m < slots && Spoiled(m - 1, m) ? 1 : 0);
            if (a1 > a0)
                pieces.Add(new Piece(a0 == 0 ? 0 : a0 * (double)period + bent[a0] * Grid - 1, m == slots ? audio.Length : (a1 - 1.0) * period + bent[a1 - 1] * Grid + period + 1,
                                     a0 * (double)period + bent[a0] * Grid));
            from = m;
        }
        if (pieces.Count < 2) return null;
        double offset = -turn.Phase * Rate / (2 * Math.PI * n);
        return new Trace(pieces.ToArray(), step, offset);
    }

    /// <summary>The transmission read piece by piece, if its timing jumped or whole symbols were skipped; null if neither.</summary>
    private static (Heard Heard, Trace Trace, double LateBy)? ReadPieces(Stretch sound, HybridMode mode, Heard straight)
    {
        (Heard Heard, Trace Trace, int Shift)? read = null;
        if (TraceTiming(sound) is { } trace) read = RefinePieces(sound, mode, ListenPieces(sound, mode, trace));
        var t = straight.Timing;
        var now = read ?? (straight, new Trace(new[] { new Piece(0, sound.Audio.Length, t.First, t.A) }, t.Step, t.Offset), t.Shift);
        if (FollowSkips(sound, mode, now.Item1, now.Item2, now.Item3) is { } skipped) read = skipped;
        if (read is not { } pieces) return null;
        for (int pass = 0; pass < 2; pass++) pieces = RefinePieces(sound, mode, pieces);
        // Sound gained at the jumps moves the transmission's end later; sound lost, earlier.
        var p = pieces.Trace.Pieces;
        double Origin(Piece piece) => piece.First - piece.A * pieces.Trace.Step;
        return (pieces.Heard, pieces.Trace, Origin(p[^1]) - Origin(p[0]));
    }

    /// <summary>The pieces read at each tuning tried (ListenPieces).</summary>
    private sealed class PieceReads : Dictionary<double, (List<Complex[]> Windows, List<int> Starts)[]>;

    private const double NotThere = 0.2;   // how likely a symbol isn't there to be matched

    /// <summary>How far the clocks' difference has walked the timing by symbol m, in grid steps.</summary>
    private static int Drifted(int m, double ppm, int period, int grid) => (int)Math.Round(m * (double)period * ppm * 1e-6 / grid);

    /// <summary>The most likely timing of every symbol, over a range of clock differences: one timing throughout, or
    /// (not <paramref name="straight"/>) jumping wherever that's worth more than JumpCost.</summary>
    private static (int[] Path, double Ppm, double Score) BestPath(float[,] z, int slots, int states, int period, int grid, double spread, bool straight,
                                                                       CancellationToken cancel)
    {
        // How strongly the guard matches along a straight or bent path, first roughly: the average of short blocks' peaks.
        double strength = 0;
        const int block = 12;
        int blocks = 0;
        for (int b = 0; b + block <= slots; b += block)
        {
            double best = 0;
            for (int s = 0; s < states; s++)
            {
                double v = 0;
                for (int m = b; m < b + block; m++) v += z[m, s];
                best = Math.Max(best, v / block);
            }
            strength += best; blocks++;
        }
        strength = Math.Max(strength / Math.Max(blocks, 1) / spread, 0.3);
        // What each match says for its timing against any other, as a log-likelihood. A symbol may not be there at all
        // (noise before the transmission, a fade), so a poor match says little either way, and noise can't earn a jump.
        strength = Math.Min(strength, 3);
        var says = new float[slots, states];
        for (int m = 0; m < slots; m++)
            for (int s = 0; s < states; s++)
                says[m, s] = (float)Math.Log(NotThere + (1 - NotThere) * Math.Exp(strength * z[m, s] / spread - strength * strength / 2));

        var ppms = Enumerable.Range(-12, 25).Select(i => i * 25.0).ToArray();
        var results = new (int[] Path, double Ppm, double Score)[ppms.Length];
        Parallel.For(0, ppms.Length, new ParallelOptions { CancellationToken = cancel }, i =>
        {
            double ppm = ppms[i];
            var score = new double[states];
            var from = straight ? null : new short[slots, states];
            for (int m = 0; m < slots; m++)
            {
                int walk = ((Drifted(m, ppm, period, grid) % states) + states) % states;
                int top = 0;
                if (from is not null && m > 0) for (int s = 1; s < states; s++) if (score[s] > score[top]) top = s;
                double jump = score[top] - JumpCost;
                for (int s = 0; s < states; s++)
                {
                    int at = s + walk; if (at >= states) at -= states;
                    if (from is not null)
                    {
                        if (m > 0 && jump > score[s]) { score[s] = jump; from[m, s] = (short)top; }
                        else from[m, s] = (short)s;
                    }
                    score[s] += says[m, at];
                }
            }
            int end = 0;
            for (int s = 1; s < states; s++) if (score[s] > score[end]) end = s;
            var path = new int[slots];
            int now = end;
            for (int m = slots - 1; m >= 0; m--)
            {
                path[m] = (((now + Drifted(m, ppm, period, grid)) % states) + states) % states;
                if (from is not null) now = from[m, now];
            }
            results[i] = (path, ppm, score[end]);
        });
        // The smallest clock difference among equals.
        return results.OrderByDescending(r => r.Score).ThenBy(r => Math.Abs(r.Ppm)).First();
    }

    /// <summary>Reads the symbols piece by piece. With <paramref name="known"/>, the pieces' symbols, tuning and whole tones
    /// are as given (RefinePieces); otherwise they're looked for, as Listen does.</summary>
    /// <param name="reads">The first reading of the pieces, at each tuning tried, kept for the next speed searched
    /// (it's the same for every speed of one signal shape).</param>
    private static (Heard Heard, Trace Trace, int Shift) ListenPieces(Stretch sound, HybridMode mode, Trace trace, int? known = null,
                                                                     PieceReads? reads = null)
    {
        int total = SyncSymbols + DataSymbols(mode), n = FftSize;
        var audio = sound.Audio;
        var (xr, xi) = sound.Analytic;
        int maxShift = Math.Min(4, FirstCarrier - 1);
        int lo = FirstCarrier - maxShift, hi = LastCarrier + maxShift;
        // A piece may have been moved to just before the sound begins: its first whole symbol is then the next one.
        var pieces = trace.Pieces.Select(p =>
        {
            int before = (int)Math.Ceiling(Math.Max(0, Early - Guard - p.First) / trace.Step);
            return before == 0 ? p : p with { First = p.First + before * trace.Step, A = p.A + before };
        }).ToArray();
        trace = trace with { Pieces = pieces };

        // Every whole symbol of each piece, its tuning taken off by the transmission's own time (so lost or gained sound
        // doesn't turn the phase): from the piece's symbol A, or (not known yet) from its first symbol.
        (List<Complex[]> Windows, List<int> Starts)[] Read(double offset)
        {
            var all = new (List<Complex[]>, List<int>)[pieces.Length];
            Parallel.For(0, pieces.Length, new ParallelOptions { CancellationToken = sound.Cancel }, p =>
            {
                var piece = pieces[p];
                var windows = new List<Complex[]>();
                var starts = new List<int>();
                var re = new double[n];
                var im = new double[n];
                double origin = piece.First - piece.A * trace.Step;
                for (int j = 0; ; j++)
                {
                    sound.Cancel.ThrowIfCancellationRequested();
                    double pos = piece.First + j * trace.Step + Guard - Early;
                    int at = (int)Math.Floor(pos);
                    if (at + n >= Math.Min(audio.Length, piece.End)) break;
                    double frac = pos - at;
                    double ang = -2 * Math.PI * offset * (at - origin) / Rate;
                    var spin = Complex.FromPolarCoordinates(1, ang);
                    var each = Complex.FromPolarCoordinates(1, -2 * Math.PI * offset / Rate);
                    for (int i = 0; i < n; i++)
                    {
                        re[i] = xr[at + i] * spin.Real - xi[at + i] * spin.Imaginary;
                        im[i] = xr[at + i] * spin.Imaginary + xi[at + i] * spin.Real;
                        spin *= each;
                    }
                    RFpix.Dsp.Fft.Transform(re, im);
                    var v = new Complex[hi + 1];
                    for (int k = lo; k <= hi; k++) v[k] = new Complex(re[k], im[k]) * Complex.FromPolarCoordinates(1, 2 * Math.PI * k * frac / n);
                    windows.Add(v);
                    starts.Add(at);
                }
                all[p] = (windows, starts);
            });
            return all;
        }

        double offsetUsed = trace.Offset;
        // Before the pieces' symbols are known, the reading is the same whatever the speed: kept for the next.
        (List<Complex[]> Windows, List<int> Starts)[] FirstRead(double offset)
        {
            if (reads is null) return Read(offset);
            if (!reads.TryGetValue(offset, out var kept)) reads[offset] = kept = Read(offset);
            return kept;
        }
        var read = known is null ? FirstRead(offsetUsed) : Read(offsetUsed);
        int shift = known ?? 0;
        double score = -1;
        if (known is null)
        {
            var first = Place(read, mode, pieces, trace.Step, maxShift, sound.Cancel);
            foreach (double coarse in new[] { -9 * ToneHz, 9 * ToneHz })
            {
                var otherRead = FirstRead(trace.Offset + coarse);
                var other = Place(otherRead, mode, pieces, trace.Step, maxShift, sound.Cancel);
                if (other.Score > first.Score * CoarseMargin) { first = other; read = otherRead; offsetUsed = trace.Offset + coarse; }
            }
            shift = first.Shift;
            score = first.Score;
            pieces = pieces.Select((p, i) => p with { A = first.A[i] }).ToArray();
            trace = new Trace(pieces, trace.Step, offsetUsed);
            read = Read(offsetUsed);   // again, by the transmission's own time now it's known
        }

        var y = new Complex[total, n];
        var present = new bool[total];
        var symbolStarts = new int[total];
        for (int p = 0; p < pieces.Length; p++)
        {
            double origin = pieces[p].First - pieces[p].A * trace.Step;
            for (int j = 0; j < read[p].Windows.Count; j++)
            {
                int a = j + pieces[p].A;
                if (a < 0 || a >= total || present[a]) continue;
                present[a] = true;
                symbolStarts[a] = read[p].Starts[j];
                var turn = Complex.FromPolarCoordinates(1, -2 * Math.PI * shift * (read[p].Starts[j] - origin) / n);
                foreach (int k in Carriers) y[a, k] = read[p].Windows[j][k + shift] * turn;
            }
        }
        double drift = 1 - SymbolLength / trace.Step;
        // Where the transmission starts: by the first piece with any of it.
        var early = pieces.FirstOrDefault(p => p.A + (p.End - p.First) / trace.Step > 0) ?? pieces[0];
        var heard = new Heard(y, present, offsetUsed + shift * ToneHz, drift * 1e6,
                              new Timing(early.First, trace.Step, offsetUsed, shift, early.A, drift), symbolStarts, score);
        return (heard, trace, shift);
    }

    /// <summary>Which symbols each piece holds, and the whole tones off tune: from the steady pilots' signs. Pieces follow
    /// on from each other (a jump shorter than half a symbol), unless a piece's own pilots say clearly it lost or gained more.</summary>
    private static (double Score, int Shift, int[] A) Place((List<Complex[]> Windows, List<int> Starts)[] read, HybridMode mode, Piece[] pieces, double step, int maxShift,
                                                            CancellationToken cancel)
    {
        int total = SyncSymbols + DataSymbols(mode), count = pieces.Length;
        var signs = PilotSigns;
        var steady = new[] { FirstCarrier, MidPilot, LastCarrier };
        // Each piece's first symbol, counted from the first piece's, if each jump is the shortest it can be.
        var follow = new int[count];
        for (int p = 1; p < count; p++) follow[p] = follow[p - 1] + (int)Math.Round((pieces[p].First - pieces[p - 1].First) / step);
        int span = follow[^1] + read[^1].Windows.Count + MostSymbolsLost;
        int longest = Enumerable.Range(0, count).MaxBy(p => read[p].Windows.Count);

        // For matching every place of the first piece at once (AddMatch): the pieces' turns laid out as they follow on.
        int back = -follow.Min(), laid = Enumerable.Range(0, count).Max(p => follow[p] + read[p].Windows.Count) + back;
        int size = 1;
        while (size < total + span + laid) size <<= 1;
        var spectrum = SignSpectrum(mode, size);
        var re = new double[size];
        var im = new double[size];
        (double Score, int Shift, int[] A) best = (-1, 0, follow);
        for (int shift = -maxShift; shift <= maxShift; shift++)
        {
            cancel.ThrowIfCancellationRequested();
            var turns = read.Select(r =>
            {
                var d = new Complex[Math.Max(r.Windows.Count - 1, 0), 3];
                for (int j = 0; j < d.GetLength(0); j++)
                    for (int q = 0; q < 3; q++) d[j, q] = r.Windows[j][steady[q] + shift] * Complex.Conjugate(r.Windows[j + 1][steady[q] + shift]);
                return d;
            }).ToArray();
            void Add(int p, int a0, Complex[] to)
            {
                var d = turns[p];
                for (int j = Math.Max(0, SyncSymbols - a0); j < d.GetLength(0); j++)
                {
                    int a = j + a0;
                    if (a + 1 >= total) break;
                    int s = signs[a - SyncSymbols] * signs[a + 1 - SyncSymbols];
                    if (s > 0) { to[0] += d[j, 0]; to[1] += d[j, 1]; to[2] += d[j, 2]; }
                    else { to[0] -= d[j, 0]; to[1] -= d[j, 1]; to[2] -= d[j, 2]; }
                }
            }
            static double Size(Complex[] v) => v[0].Magnitude + v[1].Magnitude + v[2].Magnitude;

            // How well every place for the first piece fits: with the rest following on, and by the longest piece alone.
            double[] Everywhere(IEnumerable<int> which)
            {
                // Each piece's turns at its place after the first (back: should a piece follow on from before it).
                var sums = new Complex[3][];
                for (int q = 0; q < 3; q++) sums[q] = new Complex[laid];
                foreach (int p in which)
                    for (int j = 0; j < turns[p].GetLength(0); j++)
                        for (int q = 0; q < 3; q++) sums[q][j + follow[p] + back] += turns[p][j, q];
                // Turn m of the sums is symbol m - back + A; A runs from -span, so place i is A = i - span.
                var scores = new double[span + total];
                for (int q = 0; q < 3; q++) AddMatch(TurnSpectrum(sums[q], size), spectrum, scores, span + back, re, im);
                return scores;
            }
            var together = Everywhere(Enumerable.Range(0, count));
            var alone = Everywhere(new[] { longest });
            foreach (int start in new[] { Array.IndexOf(together, together.Max()), Array.IndexOf(alone, alone.Max()) }.Distinct())
            {
                // Outward from the longest piece, each piece where it adds most (following on, unless clearly not).
                var a = new int[count];
                a[longest] = start - span + follow[longest];
                var sum = new Complex[3];
                Add(longest, a[longest], sum);
                foreach (int p in Enumerable.Range(longest + 1, count - longest - 1).Concat(Enumerable.Range(0, longest).Reverse()))
                {
                    int next = p > longest ? p - 1 : p + 1;
                    int usual = a[next] + follow[p] - follow[next];
                    double noise = 0;
                    var d = turns[p];
                    for (int j = 0; j < d.GetLength(0); j++) noise += d[j, 0].Magnitude * d[j, 0].Magnitude + d[j, 1].Magnitude * d[j, 1].Magnitude + d[j, 2].Magnitude * d[j, 2].Magnitude;
                    double margin = PlaceMargin * Math.Sqrt(noise);
                    double At(int where) { var with = (Complex[])sum.Clone(); Add(p, where, with); return Size(with); }
                    int chosen = usual;
                    double top = At(usual) + margin;
                    for (int lost = 1; lost <= MostSymbolsLost; lost++)
                        foreach (int where in new[] { usual + lost, usual - lost })
                        {
                            double v = At(where);
                            if (v > top) { top = v; chosen = where; }
                        }
                    a[p] = chosen;
                    Add(p, chosen, sum);
                }
                double score = Size(sum);
                if (score > best.Score) best = (score, shift, a);
            }
        }
        return best;
    }

    /// <summary>How much better (in units of chance) a piece must fit somewhere else before it's taken not to follow on.</summary>
    internal static double PlaceMargin { get; set; } = 2;

    /// <summary>Refines the tuning, each piece's place and the clocks' difference from the pilots, as RefineTimed does for
    /// a transmission without jumps.</summary>
    private static (Heard Heard, Trace Trace, int Shift) RefinePieces(Stretch sound, HybridMode mode, (Heard Heard, Trace Trace, int Shift) read)
    {
        var (heard, trace, shift) = read;
        int total = SyncSymbols + DataSymbols(mode);
        var y = heard.Y;
        Complex LsAt(int a, int k) => a < SyncSymbols ? y[a, k] / SyncValues[k] : y[a, k] / Pilot(k, a - SyncSymbols);
        bool PilotAt(int a, int k) => a < SyncSymbols || IsPilot(k, a - SyncSymbols);

        Complex turn = 0;
        foreach (int k in new[] { FirstCarrier, MidPilot, LastCarrier })
            for (int a = 0; a + 1 < total; a++)
                if (heard.Present[a] && heard.Present[a + 1]) turn += LsAt(a + 1, k) * Complex.Conjugate(LsAt(a, k));
        double dHz = turn.Magnitude > 0 ? turn.Phase / (2 * Math.PI * trace.Step / Rate) : 0;

        // Where in its window each symbol sits, by the pilots' phase slope across the tones: block by block in each piece.
        const int block = 48;
        var points = new List<(int Piece, double Symbol, Complex Slope)>();
        for (int p = 0; p < trace.Pieces.Length; p++)
        {
            int a0 = Math.Max(0, trace.Pieces[p].A);
            int a1 = p + 1 < trace.Pieces.Length ? Math.Min(total, Math.Max(a0, trace.Pieces[p + 1].A)) : total;
            for (int b = a0; b < a1; b += block)
            {
                Complex sum = 0;
                double at = 0; int heardHere = 0;
                for (int a = b; a < Math.Min(a1, b + block); a++)
                {
                    if (!heard.Present[a]) continue;
                    at += a; heardHere++;
                    for (int k = FirstCarrier; k + 4 <= LastCarrier; k++)
                        if (PilotAt(a, k) && PilotAt(a, k + 4)) sum += LsAt(a, k + 4) * Complex.Conjugate(LsAt(a, k));
                }
                if (heardHere > 0 && sum != Complex.Zero) points.Add((p, at / heardHere, sum));
            }
        }
        if (points.Count == 0) return read;
        Complex whole = 0;
        foreach (var pt in points) whole += pt.Slope;
        double toSamples = FftSize / (8 * Math.PI);
        // Each block's phase against the whole's, then each piece's average and the walk they share within the pieces.
        var off = points.Select(pt => (pt.Piece, pt.Symbol, Phase: (pt.Slope * Complex.Conjugate(whole)).Phase, Weight: pt.Slope.Magnitude)).ToList();
        double sxy = 0, sxx = 0;
        foreach (var group in off.GroupBy(o => o.Piece))
        {
            double w = group.Sum(o => o.Weight), mx = group.Sum(o => o.Weight * o.Symbol) / w, mp = group.Sum(o => o.Weight * o.Phase) / w;
            foreach (var o in group) { sxy += o.Weight * (o.Symbol - mx) * (o.Phase - mp); sxx += o.Weight * (o.Symbol - mx) * (o.Symbol - mx); }
        }
        double dStep = sxx > 1e-9 ? Math.Clamp(sxy / sxx * toSamples, -0.3, 0.3) : 0;   // samples a symbol the windows walk late
        double step = trace.Step - dStep;
        var moved = trace.Pieces.Select((piece, p) =>
        {
            var mine = off.Where(o => o.Piece == p).ToList();
            if (mine.Count == 0) return piece;
            double w = mine.Sum(o => o.Weight), mx = mine.Sum(o => o.Weight * o.Symbol) / w, mp = mine.Sum(o => o.Weight * o.Phase) / w;
            return piece with { First = piece.First - mp * toSamples + dStep * (mx - piece.A) };
        }).ToArray();
        return ListenPieces(sound, mode, new Trace(moved, step, trace.Offset + dHz), shift);
    }

    /// <summary>A jump of very nearly a whole number of symbols (25.3 ms each) leaves the timing where it was, but every
    /// symbol after it is another one than it seems: seen from the steady pilots' signs, which never repeat their pattern.
    /// Followed symbol by symbol, as TraceTiming does the timing. Null when no symbols were skipped.</summary>
    private static (Heard Heard, Trace Trace, int Shift)? FollowSkips(Stretch sound, HybridMode mode, Heard heard, Trace trace, int shift)
    {
        int total = SyncSymbols + DataSymbols(mode), states = 2 * MostSymbolsLost + 1;
        var signs = PilotSigns;
        var steady = new[] { FirstCarrier, MidPilot, LastCarrier };
        // Each heard symbol against the next: the pilots' turn, with the sent signs left in.
        var steps = new List<(int A, double V)>();
        var raw = new List<(int A, Complex D)>();
        for (int a = SyncSymbols; a + 1 < total; a++)
        {
            if (!heard.Present[a] || !heard.Present[a + 1]) continue;
            Complex d = 0;
            foreach (int k in steady) d += heard.Y[a, k] * Complex.Conjugate(heard.Y[a + 1, k]);   // (each tone's own value cancels)
            raw.Add((a, d));
        }
        if (raw.Count < 24) return null;
        // The tuning's small error turns them all alike: taken off (by the signs' own axis: a square forgets the sign).
        Complex axis = 0;
        foreach (var (_, d) in raw) axis += d * d / Math.Max(d.Magnitude, 1e-30);
        var back = Complex.FromPolarCoordinates(1, -axis.Phase / 2);
        if ((back * Complex.One).Real < 0) back = -back;
        double across = 0;
        foreach (var (a, d) in raw) { var v = d * back; steps.Add((a, v.Real)); across += v.Imaginary * v.Imaginary; }
        double spread = Math.Sqrt(across / raw.Count) + 1e-30;
        double strength = Math.Clamp(steps.Average(v => Math.Abs(v.V)) / spread, 0.3, 3);

        var score = new double[states];
        var from = new byte[steps.Count, states];
        double straight = 0;
        for (int i = 0; i < steps.Count; i++)
        {
            int top = 0;
            for (int s = 1; s < states; s++) if (score[s] > score[top]) top = s;
            double jump = score[top] - JumpCost;
            for (int s = 0; s < states; s++)
            {
                if (i > 0 && jump > score[s]) { score[s] = jump; from[i, s] = (byte)top; } else from[i, s] = (byte)s;
                int a = steps[i].A + s - MostSymbolsLost;
                double says = Math.Log(NotThere);
                if (a >= SyncSymbols && a + 1 < total)
                    says = Math.Log(NotThere + (1 - NotThere) * Math.Exp(strength * steps[i].V * signs[a - SyncSymbols] * signs[a + 1 - SyncSymbols] / spread - strength * strength / 2));
                score[s] += says;
                if (s == MostSymbolsLost) straight += says;
            }
        }
        int end = 0;
        for (int s = 1; s < states; s++) if (score[s] > score[end]) end = s;
        if (score[end] <= straight + JumpCost) return null;
        var skip = new int[total];
        int now = end, last = total;
        for (int i = steps.Count - 1; i >= 0; i--)
        {
            for (int a = steps[i].A; a < last; a++) skip[a] = now - MostSymbolsLost;
            last = steps[i].A;
            now = from[i, now];
        }
        for (int a = 0; a < last; a++) skip[a] = skip[last];
        if (skip.All(v => v == 0)) return null;

        // Cut the pieces where the skips are.
        var cut = new List<Piece>();
        foreach (var piece in trace.Pieces)
        {
            int count = (int)Math.Ceiling((Math.Min(piece.End, sound.Audio.Length) - piece.First) / trace.Step), begin = 0;
            int Skip(int j) => skip[Math.Clamp(j + piece.A, 0, total - 1)];
            for (int j = 1; j <= count; j++)
            {
                if (j < count && Skip(j) == Skip(begin)) continue;
                int b = begin == 0 ? 0 : begin + 1;   // the symbol the skip falls in is lost
                if (j > b) cut.Add(new Piece(0, j == count ? piece.End : piece.First + j * trace.Step + 1, piece.First + b * trace.Step, piece.A + b + Skip(begin)));
                begin = j;
            }
        }
        return ListenPieces(sound, mode, trace with { Pieces = cut.ToArray() }, shift);
    }
}
