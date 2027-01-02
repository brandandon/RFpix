// SstvReceiver.cs - receives analog SSTV pictures from the radio's sound.
//
// The steps:
//   1. Frequency: the sound is moved down so 1750 Hz (the middle of SSTV's tones, 1100-2400 Hz)
//      sits at 0 Hz, and filtered to keep only those tones (a narrow, steep filter: noise outside
//      them is what turns a weak picture to speckle). The tone's frequency is read from how fast
//      its phase turns. Kept as a "track", 24 000 a second, with the signal's strength, so a
//      pixel's shade can be read with each moment counted by how strong the signal was then.
//   2. VIS: the start code (1900 Hz leader, 1200 Hz break, leader, then 10 bits of 30 ms)
//      says which mode follows. It's found by checking the track millisecond by millisecond,
//      each part read as the strongest tone in it (noise pulls a plain average towards the
//      middle of the band, which in a fade spoiled the code at about 12 dB).
//      A picture whose VIS code was missed (listening started partway through, or the code was
//      lost in noise) is found from its sync pulses instead, as MMSSTV does: each mode family has
//      its own line time and sync length, so five syncs in a row the right distance apart, and of
//      the right length, say which mode it is. That picture starts at the top of the frame from the
//      line where it was found (where it really was in the picture can't be known).
//   3. The picture: from the end of the VIS code the mode's timing says where every line
//      and every pixel is. Each line's 1200 Hz sync pulse is looked for near where it should
//      be; a straight line through the syncs found gives the true line length, so a sender
//      (or receiver) sound card that runs a little fast or slow doesn't slant the picture.
//      (Analog auto slant, in the Receive tab, can turn that off, as in MMSSTV.) Lines are shown as they
//      arrive, and the whole picture is drawn once more at the end with the best timing.
//      In a fade the tone sinks into the noise (measured on the sync pulses), and a pixel read
//      then is mostly noise: it leans on its neighbours (above, below and either side) instead, by
//      how far its tone stood above the noise, so a fade shows as a softer stretch rather than
//      random colour. Only measured values are mixed, never drawn ones, so nothing is copied on
//      down the picture (on a weak signal that made streaks).
//   4. Colour: back from green/blue/red, or from brightness and colour differences.
//
// After a picture MMSSTV and QSSTV usually send the sender's callsign as an FSK ID; it's read
// from the same frequency track (FskIdDecoder) and reported by IdReceived.
//
// It stops when the picture is complete, when the syncs have been missing for a while (the
// signal has gone), or when a new VIS code starts another picture.

using System.Numerics;
using RFpix.Imaging;

namespace RFpix.Analog;

/// <summary>A picture received (or as much of it as arrived).</summary>
/// <param name="Lines">How many lines arrived (all of them if complete).</param>
/// <param name="JoinedLate">Found from its sync pulses, its VIS code missed: it starts partway through.</param>
public sealed record SstvPicture(SstvModeInfo Mode, DecodedPicture Picture, int Lines, bool Complete, DateTime Ended,
                                 bool JoinedLate = false)
{
    /// <summary>How weak pixels were drawn.</summary>
    public AnalogDrawing Drawing { get; init; }

    /// <summary>How far its tones stood above the noise, in dB (the median over every pixel heard, in the receiver's
    /// narrow filter); null if no noise was measured. For the suggested report (Dec 12, 2026).</summary>
    public double? ToneToNoiseDb { get; init; }

    /// <summary>Finished while another picture was arriving: another station's picture started with its VIS code
    /// partway through this one (the screen shows the new one; this one is only saved).</summary>
    public bool Overlapped { get; init; }

    /// <summary>When this picture's own syncs carried on after another picture started (two stations sending at
    /// once, "doubling"): the line where the other one started. Both were received to their end. Null otherwise.</summary>
    public int? DoubledAt { get; init; }

    /// <summary>Draws the picture again from its measurements in another way (a split second; nothing is listened
    /// to again). Null when the measurements aren't kept. Not on the audio thread's receiver: the picture is done.</summary>
    public Func<AnalogDrawing, DecodedPicture>? Redraw { get; init; }
}

/// <summary>How an analog picture's weak pixels are drawn (Receive tab, "Weak signals"; chosen by Dan, Nov 28, 2026,
/// from his recordings beside MMSSTV's copies).</summary>
public enum AnalogDrawing
{
    /// <summary>A weak pixel leans on its neighbours (the lines just above and below, and either side), the more
    /// the weaker it is; weak colour leans to grey.</summary>
    ShorterGuessing,
    /// <summary>As Shorter guessing, but every pixel keeps at least 40% of its own reading: more speckle, and
    /// detail that was there can't be smoothed away.</summary>
    OwnShare,
    /// <summary>Each pixel is only its own reading, as MMSSTV draws.</summary>
    NoSmoothing,
}

public sealed class SstvReceiver
{
    public const int InputRate = 48000;
    public const int TrackRate = 24000;   // frequency track samples per second

    // ---- step 1: the frequency track ----

    // The sound is moved down by 1750 Hz and filtered, keeping SSTV's tones (600 Hz either way of
    // 1750, so 1150-2350 Hz, falling away over the next 200 Hz or so: 255 taps). Only every second
    // filtered sample is worked out (the track is 24 000 a second). Measured on the HF bench
    // (Nov 2026), this narrower filter gives a much cleaner picture at 8-16 dB than the earlier
    // 600-3200 Hz one, for slightly softer fine detail on a strong signal.
    internal static double CentreHz = 1750, CutoffHz = 600;
    internal static int Taps = 255;
    private static double[] _lowpass = MakeLowpass(Taps, CutoffHz / InputRate);
    private readonly double[] _re = new double[2 * Taps], _im = new double[2 * Taps];   // each sample twice, so a whole window sits in one piece
    private int _at;
    private static int MixPeriod;
    private static double[] MixCos = [], MixSin = [];
    static SstvReceiver() => SetFilter(CentreHz, CutoffHz, Taps);
    private int _mixAt;
    private bool _odd;
    private double _prevRe, _prevIm;
    private double _level = 1e-3;   // running signal strength, to tell sound from silence

    // The track, one entry for every 24 000th of a second:
    //  - the frequency in Hz (0 where there's no signal), for the VIS code, the syncs and the FSK ID;
    //  - the smoothed sound itself (Z, moved down by 1900 Hz), for:
    //    - the turn from one sample to the next (Z times the last Z turned back). Its angle is the
    //      frequency and its size is the signal's strength squared, so adding the turns over a pixel and
    //      taking the angle of the sum reads the pixel's frequency with each moment counted by how strong
    //      the signal was: in a fade, or a burst of noise, the weak moments hardly count;
    //    - how much of a given tone a stretch holds (Tone), for reading the VIS code in noise.
    private readonly List<float> _track = new();
    private readonly List<float> _zRe = new(), _zIm = new();
    private readonly FskIdDecoder _fskId = new(TrackRate);

    public SstvReceiver() => _fskId.Received += call => IdReceived?.Invoke(call);
    private long _trackStart;                      // track samples dropped from the front

    /// <summary>Sound to receive: 48 kHz, -1 to 1.</summary>
    public void AddSamples(ReadOnlySpan<float> samples)
    {
        var h = _lowpass;
        int taps = h.Length;
        foreach (float x in samples)
        {
            double re = x * MixCos[_mixAt], im = x * MixSin[_mixAt];
            if (++_mixAt == MixPeriod) _mixAt = 0;
            _re[_at] = _re[_at + taps] = re;
            _im[_at] = _im[_at + taps] = im;
            if (++_at == taps) _at = 0;
            _odd = !_odd;
            if (_odd) continue;   // every second sample only

            double zr = 0, zi = 0;
            for (int k = 0, i = _at; k < taps; k++, i++) { zr += _re[i] * h[k]; zi += _im[i] * h[k]; }
            double magnitude = Math.Sqrt(zr * zr + zi * zi);
            _level = _level * 0.999 + magnitude * 0.001;
            // The turn since the last track sample.
            double qr = zr * _prevRe + zi * _prevIm, qi = zi * _prevRe - zr * _prevIm;
            _prevRe = zr; _prevIm = zi;
            double hz = CentreHz + Math.Atan2(qi, qr) * TrackRate / (2 * Math.PI);
            // Below a tenth of the usual level it's silence or noise between transmissions.
            float trackHz = magnitude > 0.1 * _level && magnitude > 1e-4 ? (float)hz : 0;
            _track.Add(trackHz);
            _zRe.Add((float)zr);
            _zIm.Add((float)zi);
            _fskId.Add(trackHz);
            OnTrack();
        }
    }

    private static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);

    /// <summary>For trying other filters on the bench.</summary>
    internal static void SetFilter(double centreHz, double cutoffHz, int taps)
    {
        CentreHz = centreHz; CutoffHz = cutoffHz; Taps = taps;
        _lowpass = MakeLowpass(taps, cutoffHz / InputRate);
        _filterPower?.Clear();
        MixPeriod = InputRate / Gcd(InputRate, (int)centreHz);
        MixCos = Enumerable.Range(0, MixPeriod).Select(i => Math.Cos(2 * Math.PI * centreHz * i / InputRate)).ToArray();
        MixSin = Enumerable.Range(0, MixPeriod).Select(i => -Math.Sin(2 * Math.PI * centreHz * i / InputRate)).ToArray();
    }

    private float Track(long t) => t - _trackStart is var i && i >= 0 && i < _track.Count ? _track[(int)i] : 0;
    private long TrackEnd => _trackStart + _track.Count;

    /// <summary>The turn from track sample i - 1 to i (i counted from the front of the track kept).</summary>
    private (double Re, double Im) Turn(int i)
    {
        if (i < 1 || i >= _zRe.Count) return (0, 0);
        double zr = _zRe[i], zi = _zIm[i], pr = _zRe[i - 1], pi = _zIm[i - 1];
        return (zr * pr + zi * pi, zi * pr - zr * pi);
    }

    /// <summary>How much of a steady <paramref name="hz"/> tone track samples [from, to) hold: the size of
    /// the sound's match with that tone (squared), per sample.</summary>
    private double Tone(double hz, double from, double to)
    {
        long a = Math.Max((long)Math.Ceiling(from), _trackStart), b = Math.Min((long)Math.Ceiling(to), TrackEnd);
        if (b <= a) return 0;
        double step = -2 * Math.PI * (hz - CentreHz) / TrackRate, re = 0, im = 0;
        double c = 1, s = 0, dc = Math.Cos(step), ds = Math.Sin(step);   // turned a little more each sample
        for (long t = a; t < b; t++)
        {
            int i = (int)(t - _trackStart);
            re += _zRe[i] * c - _zIm[i] * s;
            im += _zRe[i] * s + _zIm[i] * c;
            (c, s) = (c * dc - s * ds, c * ds + s * dc);
        }
        return (re * re + im * im) / ((b - a) * (double)(b - a));
    }

    private void DropTrack(int count)
    {
        count = Math.Clamp(count, 0, _track.Count);
        _track.RemoveRange(0, count);
        _zRe.RemoveRange(0, count);
        _zIm.RemoveRange(0, count);
        _trackStart += count;
    }

    /// <summary>The frequency over track samples [from, to), each moment counted by the signal's strength
    /// (0 if there's nothing there), and the power there (signal and noise, per sample).</summary>
    private (double Hz, double Power) Weighted(double from, double to)
    {
        double re = 0, im = 0, power = 0;
        int n = 0;
        long a = Math.Max((long)Math.Ceiling(from), _trackStart + 1), b = Math.Min((long)Math.Ceiling(to), TrackEnd);
        for (long t = a; t < b; t++)
        {
            int i = (int)(t - _trackStart);
            var (r, m) = Turn(i);
            re += r; im += m;
            power += _zRe[i] * _zRe[i] + _zIm[i] * _zIm[i];
            n++;
        }
        if (n == 0 || re == 0 && im == 0) return (0, 0);
        return (CentreHz + Math.Atan2(im, re) * TrackRate / (2 * Math.PI), power / n);
    }

    /// <summary>Running totals of the power (signal and noise) from track sample <paramref name="from"/>:
    /// element i is the total of samples [from, from + i).</summary>
    private double[] PowerSums(long from, long to)
    {
        var sums = new double[Math.Max(1, to - from + 1)];
        for (long t = from; t < to; t++)
        {
            long i = t - _trackStart;
            double p = i >= 0 && i < _zRe.Count ? _zRe[(int)i] * _zRe[(int)i] + _zIm[(int)i] * _zIm[(int)i] : 0;
            sums[t - from + 1] = sums[t - from] + p;
        }
        return sums;
    }

    /// <summary>The noise's power (per sample) in track samples [from, to), which hold one steady tone
    /// between <paramref name="lo"/> and <paramref name="hi"/> Hz (a sync pulse, or the VIS code's leader):
    /// all the power less the tone's, in pieces of up to 20 ms (so a fade or a station tuned off doesn't
    /// spoil it). A short piece's tone takes in some noise too (about the share of the noise that one
    /// piece's worth of the filter's 1200 Hz passes), so that share is given back.</summary>
    private double NoiseIn(double from, double to, double lo, double hi)
    {
        int chunk = (int)(0.020 * TrackRate);
        double total = 0, weight = 0;
        for (double c0 = from; c0 + 0.002 * TrackRate <= to; c0 += chunk)
        {
            double c1 = Math.Min(to, c0 + chunk);
            double best = 0;
            for (double hz = lo; hz <= hi; hz += 5) best = Math.Max(best, Tone(hz, c0, c1));
            double power = 0;
            int n = 0;
            long a = Math.Max((long)Math.Ceiling(c0), _trackStart), b = Math.Min((long)Math.Ceiling(c1), TrackEnd);
            for (long t = a; t < b; t++) { int i = (int)(t - _trackStart); power += _zRe[i] * _zRe[i] + _zIm[i] * _zIm[i]; n++; }
            if (n == 0) continue;
            double pieces = Math.Max(1.5, 2 * CutoffHz * n / TrackRate);   // independent noise samples in it
            total += Math.Max(0, power / n - best) * pieces / (pieces - 1) * n;
            weight += n;
        }
        return weight > 0 ? total / weight : 0;
    }

    /// <summary>The noise measured on the last VIS code's leader (0 if none), for the picture it starts.</summary>
    private double _visNoise;

    // ---- events ----

    /// <summary>A picture has started (its VIS code was read).</summary>
    public event Action<SstvModeInfo>? Started;

    /// <summary>Lines have arrived: the picture so far, and how many lines it has.</summary>
    public event Action<DecodedPicture, int>? Progress;

    /// <summary>A picture has ended (complete, or cut short).</summary>
    public event Action<SstvPicture>? Finished;

    /// <summary>The picture's signal has gone (no syncs for 20 lines): it's kept, waiting, in case the
    /// signal comes back before the picture's planned end. Gives the lines drawn so far.</summary>
    public event Action<int>? Faded;

    /// <summary>The signal came back on the waiting picture's beat: it carries on (from this line).</summary>
    public event Action<int>? Resumed;

    /// <summary>A sender's callsign, from the FSK ID MMSSTV and QSSTV send after a picture.</summary>
    public event Action<string>? IdReceived;

    /// <summary>The mode being received (or waiting for its signal to come back), or null between pictures.</summary>
    public SstvModeInfo? Receiving => (_image ?? _faded)?.Mode;

    /// <summary>A picture is arriving, waiting through a fade, or carrying on behind another (doubling).</summary>
    public bool Busy => _image is not null || _faded is not null || _overlapped is not null;

    /// <summary>The picture being received was found without its VIS code (it joined partway through).</summary>
    public bool ReceivingLate => (_image ?? _faded)?.JoinedLate == true;

    /// <summary>The picture's signal has gone and RFpix is waiting to see if it comes back.</summary>
    public bool Waiting => _faded is not null;

    // ---- step 2: VIS ----

    private long _nextVisCheck;

    /// <summary>True to start no new picture (a picture already arriving carries on): set while a digital
    /// transmission is arriving and for a few seconds after, when its sound (or the waterfall text after
    /// it) can briefly look like an analog picture (seen on the air, Nov 20, 2026: "Robot 72" at the end
    /// of an RFpix FM picture, and "Martin 1, joined partway" during a HamDRM one).</summary>
    public bool HoldNewPictures { get => Volatile.Read(ref _hold); set => Volatile.Write(ref _hold, value); }
    private bool _hold;

    /// <summary>Auto slant (Settings, on unless turned off): each picture's line length is measured from
    /// its syncs, so a sound card that runs a little fast or slow (either station's) doesn't slant the
    /// picture. Off: every line is the mode's standard length, as MMSSTV does with its own Auto slant
    /// off; the syncs then only set where the picture starts across. Read when each picture starts.</summary>
    public bool AutoSlant { get => Volatile.Read(ref _autoSlant); set => Volatile.Write(ref _autoSlant, value); }
    private bool _autoSlant = true;

    /// <summary>How weak pixels are drawn (Receive tab, "Weak signals"). Read when each picture starts; a picture
    /// received can be drawn again another way (<see cref="SstvPicture.Redraw"/>).</summary>
    public AnalogDrawing Drawing { get => (AnalogDrawing)Volatile.Read(ref _drawing); set => Volatile.Write(ref _drawing, (int)value); }
    private int _drawing;

    private void OnTrack()
    {
        long end = TrackEnd;
        if (_pendingVis is var (pendingMode, firstEnd, vis))
        {
            // A VIS code found 25 ms ago: now its true end can be pinned down, and the picture begun.
            if (end >= firstEnd + RefineSpan)
            {
                _pendingVis = null;
                long pictureStart = Refine(firstEnd, vis);
                // The bits read again where the code really ends: when first found it can be 10 ms or so early,
                // and on a weak signal a bit read across the edge can come out wrong (seen on the air, Nov 28,
                // 2026: a Martin 1 read as Scottie 2, right once read again).
                if (ReadCode(pictureStart) is int again && again != vis && SstvModes.FromVis(again) is { } corrected)
                    pendingMode = corrected;
                // The noise, on the second leader (300 ms of 1900 Hz, clear of its edges).
                long leader2 = pictureStart - (long)(0.600 * TrackRate);
                _visNoise = NoiseIn(leader2 + 0.02 * TrackRate, leader2 + 0.28 * TrackRate, 1800, 2000);
                _lastVisAt = pictureStart;
                if (!HoldNewPictures) Begin(pendingMode, pictureStart);
            }
        }
        else if (end >= _nextVisCheck)
        {
            _nextVisCheck = end + TrackRate / 1000;   // once a millisecond
            if (FindVis(end) is (var mode, long first, int code)) _pendingVis = (mode, first, code);
        }
        if (_image is not null) _image.Advance(end);
        AdvanceOverlapped(end);
        if (_image is null)
        {
            // A picture whose signal faded is still drawn on its timing, as far as the sound has come (on a
            // weak band the picture's tones often carry on after its syncs can no longer be found). Past
            // its planned end (and a line for the last line's sound) there's nothing left to come back.
            _faded?.Advance(end, waiting: true);
            if (_faded is { } waiting && end > _fadedEnd + waiting.LineSamples) End();
            if (_overlapped is null && FindBySyncs(end - 1 - SmoothHalf) is (var lateMode, long lateStart))
            {
                // On the waiting picture's beat: the same transmission, after a fade. Carry on with it.
                if (_faded is { } faded && faded.Mode == lateMode && faded.LineAt(lateStart) is var (line, jump)) Resume(line, jump);
                else if (!HoldNewPictures) Begin(lateMode, lateStart, joinedLate: true);
            }
            // (While a picture waits, all its sound is kept: it's drawn again from the start at the end.)
            else if (_faded is null && _image is null && _overlapped is null && _track.Count > TrackRate * 12)   // (a waiting picture may just have come back)
            {
                // Between pictures only the last few seconds are needed (for the VIS code, and the
                // syncs of a picture whose VIS code was missed: six lines of the slowest mode).
                DropTrack(_track.Count - TrackRate * 8);
            }
        }
    }

    // ---- step 2b: a picture without its VIS code, found from its syncs ----

    private readonly List<(long At, double Ms)> _pulses = new();   // 1200 Hz pulses heard between pictures
    private long _pulseStart = -1, _pulseLast;
    private long _lastEnd = long.MinValue;                          // where the last picture ended

    /// <summary>For finding syncs: the frequency around track sample t, over half a millisecond either side,
    /// each moment counted by its strength (the frequency of one sample alone flickers in noise).</summary>
    internal static int SmoothHalf = 12;
    internal static double EdgeKnob { set => Image.EdgeMs = value; }
    internal static double FadeWeightKnob { get => Image.FadeWeight; set => Image.FadeWeight = value; }
    // How much a neighbour's value is allowed to differ from the pixel's own by the picture itself (in
    // units of the noise on a clearly heard pixel): above or below, and either side (the frequency track
    // already blurs along a line, so pixels either side say less).
    internal static double DetailV = 0.25, DetailH = 0.5;
    // A pixel whose own and nearest neighbours' trust adds up to less than this (as much as one pixel whose
    // tone is half the power) looks further up and down, up to this many scans.
    internal static double Enough = 1;
    internal static int FadeReach = 2;   // 12 in 0.7.4: in a deep fade that smeared letters past reading (Nov 28, 2026)
    internal static double TrustFloor = 0.05;
    // Own share: the least of its own reading every pixel keeps.
    internal static double OwnShare = 0.4;
    // Weak colour (YCrCb's colour differences) leans to grey: as much say as a pixel this trusted.
    internal static double ChromaPull = 3;
    // How much the sync tone must stand out on the beat (0: noise alone; 1: a clean sync), on average over 16
    // lines, to count the signal as still there after its syncs have gone (and over a picture's first 8 lines
    // to move its start).
    internal static double HeardTone = 0.25;
    private double Smoothed(long t) => SmoothHalf == 0 ? Track(t) : Weighted(t - SmoothHalf, t + SmoothHalf + 1).Hz;

    /// <summary>The smoothed frequency (<see cref="Smoothed"/>) of <paramref name="count"/> track samples from
    /// <paramref name="from"/>, worked out in one pass.</summary>
    private float[] SmoothedRun(long from, int count)
    {
        var hz = new float[count];
        if (SmoothHalf == 0) { for (int i = 0; i < count; i++) hz[i] = Track(from + i); return hz; }
        double re = 0, im = 0;
        long lo = from - SmoothHalf, hi = from - SmoothHalf;   // the window [lo, hi)
        (double, double) Q(long s) => Turn((int)(s - _trackStart));
        for (int k = 0; k < count; k++)
        {
            long want = from + k + SmoothHalf + 1;
            while (hi < want) { var (r, m) = Q(hi++); re += r; im += m; }
            while (lo < from + k - SmoothHalf) { var (r, m) = Q(lo++); re -= r; im -= m; }
            hz[k] = re == 0 && im == 0 ? 0 : (float)(CentreHz + Math.Atan2(im, re) * TrackRate / (2 * Math.PI));
        }
        return hz;
    }

    /// <summary>How many line times in a row must match.</summary>
    private const int SyncsInARow = 4;

    /// <summary>Follows 1200 Hz pulses on the track (one sample at a time); when one ends, looks for a
    /// mode whose line time and sync length fit it and the pulses before it.</summary>
    private (SstvModeInfo, long)? FindBySyncs(long t)
    {
        double f = Smoothed(t);
        bool sync = f > 1050 && f < 1350;
        if (sync)
        {
            if (_pulseStart < 0) _pulseStart = t;
            _pulseLast = t;
            return null;
        }
        if (_pulseStart < 0 || t - _pulseLast < TrackRate / 2000) return null;   // allow a gap of half a millisecond
        double ms = (_pulseLast - _pulseStart + 1) * 1000.0 / TrackRate;
        long at = _pulseStart;
        _pulseStart = -1;
        if (ms < 3 || ms > 25 || at <= _lastEnd) return null;   // not a sync (a VIS bit is 30 ms)
        _pulses.Add((at, ms));
        _pulses.RemoveAll(p => at - p.At > 8L * TrackRate);
        return MatchSyncs();
    }

    private (SstvModeInfo, long)? MatchSyncs()
    {
        var (last, lastMs) = _pulses[^1];
        // The shortest line time that fits (a chain of Robot 36 lines with every other sync lost
        // would also look like Robot 72).
        foreach (var mode in SstvModes.All.OrderBy(m => m.LineMs))
        {
            // Not the black-and-white modes: a picture of 8 or 12 seconds found late would be a scrap, and their
            // short lines make noise easier to take for one.
            if (mode.Color == SstvColor.Mono || !SyncLength(lastMs, mode)) continue;
            double line = mode.LineMs * TrackRate / 1000;
            long first = last;
            bool all = true;
            for (int k = 1; k <= SyncsInARow && all; k++)
            {
                // A sound card is never more than 0.2% off; and a millisecond for finding the edge.
                double expected = last - k * line, tolerance = 0.002 * k * line + TrackRate / 1000.0;
                var match = _pulses.Where(p => Math.Abs(p.At - expected) <= tolerance && SyncLength(p.Ms, mode))
                                   .Select(p => (long?)p.At).FirstOrDefault();
                if (match is long m) first = m; else all = false;
            }
            if (!all) continue;
            _pulses.Clear();
            // The picture starts at the line of the first of those syncs. (For Scottie the sync is in
            // the middle of the line, and Image adds one sync length for the extra one VIS starts with.)
            bool scottie = mode.IsScottie;
            double offset = scottie ? (2 * (mode.GapMs + mode.ScanMs) + mode.SyncMs) * TrackRate / 1000 : 0;
            return (mode, first - (long)Math.Round(offset));
        }
        return null;
    }

    private static bool SyncLength(double ms, SstvModeInfo mode) => ms >= 0.6 * mode.SyncMs && ms <= 1.4 * mode.SyncMs + 1;

    // The frequency over part of the VIS code, each moment counted by the signal's strength (so a short
    // fade or crackle in it doesn't spoil it).
    private double Mean(long from, double ms) => Weighted(from, from + ms * TrackRate / 1000).Hz;

    /// <summary>The strongest tone between <paramref name="lo"/> and <paramref name="hi"/> Hz in the
    /// <paramref name="ms"/> from track sample <paramref name="from"/>: each 20 ms measured on its own and
    /// added (a fade or a station tuned a little off doesn't spoil a long stretch), tones 5 Hz apart.</summary>
    private double Peak(long from, double ms, double lo, double hi)
    {
        int chunk = (int)(0.020 * TrackRate), chunks = Math.Max(1, (int)Math.Round(ms * TrackRate / 1000 / chunk));
        double best = -1, bestHz = 0;
        for (double hz = lo; hz <= hi; hz += 5)
        {
            double sum = 0;
            for (int c = 0; c < chunks; c++) sum += Tone(hz, from + c * chunk, from + (c + 1) * chunk);
            sum /= FilterPower(hz);   // as sent: the input filter takes more off a tone near its edge
            if (sum > best) { best = sum; bestHz = hz; }
        }
        return bestHz;
    }

    /// <summary>How much of a tone's power the input filter lets through: about all of it in the middle of the band,
    /// but at its edge much less. The VIS code's 1 (1100 Hz) loses about 8 dB, its 0 (1300 Hz) about 2 dB, so tones
    /// compared as they come out of the filter favour 0s: on a weak signal, 1s read as 0s (seen on the air, Nov 28,
    /// 2026: Martin 1 read as Robot 36 and as Robot 72). Comparing them as sent puts that right.</summary>
    private static double FilterPower(double hz) =>
        _filterPower.GetOrAdd((int)Math.Round(hz), static f => MeasureFilterPower(f));
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, double> _filterPower = new();

    private static double MeasureFilterPower(double hz)
    {
        var h = _lowpass;
        int mid = h.Length / 2;
        double re = 0, im = 0, w = 2 * Math.PI * (hz - CentreHz) / InputRate;
        for (int i = 0; i < h.Length; i++) { re += h[i] * Math.Cos(w * (i - mid)); im -= h[i] * Math.Sin(w * (i - mid)); }
        return Math.Max(1e-6, re * re + im * im);
    }

    /// <summary>The VIS code whose stop bit ends at <paramref name="end"/>, read again: null if a bit isn't clear or
    /// the parity is wrong.</summary>
    private int? ReadCode(long end)
    {
        double ms = TrackRate / 1000.0;
        long bits = end - (long)(30 * ms) - (long)(8 * 30 * ms);
        int vis = 0, ones = 0;
        for (int i = 0; i < 8; i++)
        {
            double f = Peak(bits + (long)((30 * i + 5) * ms), 20, 1000, 1450);
            if (!Near(f, SstvModes.SyncHz, 180)) return null;
            bool one = f < SstvModes.SyncHz;
            if (i < 7) vis |= (one ? 1 : 0) << i;
            if (one) ones++;
        }
        return ones % 2 == 0 ? vis : null;
    }

    private static bool Near(double hz, double target, double within = 60) => Math.Abs(hz - target) <= within;

    /// <summary>How far, on average, a VIS code's 8 bits sit from the tones they must be (1100 or 1300 Hz, moved by
    /// <paramref name="offsetHz"/>: how far off tune the leader says the sender is), in Hz.</summary>
    internal static double BitSpread(IReadOnlyList<double> bitHz, double offsetHz)
    {
        double off = Math.Clamp(offsetHz, -60, 60), total = 0;
        foreach (double f in bitHz)
            total += Math.Min(Math.Abs(f - (SstvModes.VisOneHz + off)), Math.Abs(f - (SstvModes.VisZeroHz + off)));
        return total / bitHz.Count;
    }

    /// <summary>The most a VIS code's bits may sit from their tones on average (<see cref="BitSpread"/>). Seen Dec 5,
    /// 2026 (Dan's 08:39 recording, 20 m): voice talking over a weak picture passed for 7 VIS codes in 4 minutes
    /// (PD 240, Scottie DX, B/W 12, Robot 72, PD 50, PD 290, PD 120), each starting a picture of noise and cutting
    /// off the real one; their bits sat 39 to 88 Hz from the tones on average, somewhere between 1100 and 1300 Hz.
    /// Every real code in the recordings, weak ones too, sat within 19 Hz.</summary>
    internal static double MaxBitSpread = 25;

    private long? _lastVisAt;


    /// <summary>A VIS code ending at <paramref name="end"/> (the end of its stop bit), or null.</summary>
    private (SstvModeInfo, long, int)? FindVis(long end)
    {
        double ms = TrackRate / 1000.0;
        long stop = end - (long)(30 * ms);                  // the stop bit's start
        long bits = stop - (long)(8 * 30 * ms);             // the 8 bits (7 data + parity)
        long startBit = bits - (long)(30 * ms);
        long leader2 = startBit - (long)(300 * ms);
        if (leader2 - (long)(310 * ms) < _trackStart || end - _lastVisAt < 2 * TrackRate) return null;   // (null: none yet)

        // A quick look first (the frequency counted by strength): the start and stop bits must be well
        // below the picture's tones. In noise, and in a fade, that reading is pulled towards 1900 Hz (the
        // middle of the band, where noise averages out), so it's only a first sieve.
        if (Mean(stop + (long)(5 * ms), 20) > 1550 || Mean(startBit + (long)(5 * ms), 20) > 1550) return null;

        // Then each part's tone, read as the strongest tone in it (which noise doesn't pull aside).
        // Middles of each part, avoiding the edges.
        if (!Near(Peak(stop + (long)(5 * ms), 20, 1000, 1450), SstvModes.SyncHz, 80)) return null;
        if (!Near(Peak(startBit + (long)(5 * ms), 20, 1000, 1450), SstvModes.SyncHz, 80)) return null;
        int vis = 0, ones = 0;
        var bitHz = new double[8];
        for (int i = 0; i < 8; i++)
        {
            double f = bitHz[i] = Peak(bits + (long)((30 * i + 5) * ms), 20, 1000, 1450);
            // A 1 (1100 Hz) or a 0 (1300 Hz): whichever it's nearer, if it's anywhere near either.
            if (!Near(f, SstvModes.SyncHz, 180)) return null;
            bool one = f < SstvModes.SyncHz;
            if (i < 7) vis |= (one ? 1 : 0) << i;
            if (one) ones++;
        }
        if (ones % 2 != 0) return null;   // even parity: the 1s, parity included, are even
        if (SstvModes.FromVis(vis) is not { } mode) return null;
        double leaderHz = Peak(leader2 + (long)(20 * ms), 250, 1700, 2100);
        if (!Near(leaderHz, SstvModes.LeaderHz, 60)) return null;
        if (BitSpread(bitHz, leaderHz - SstvModes.LeaderHz) > MaxBitSpread) return null;
        // The break and first leader (some senders shorten them, so only check part).
        if (!Near(Peak(leader2 - (long)(120 * ms), 100, 1700, 2100), SstvModes.LeaderHz, 60)) return null;

        // The first moment all that holds can be up to 15 ms or so early (a window that takes in part of
        // the next tone still has the right strongest tone), and the picture's timing starts here: so
        // once 25 ms more have arrived the end is moved to where the parts' frequencies best fit the
        // code just read (Refine), and only then is the picture begun.
        _lastVisAt = end;
        return (mode, end, vis);
    }

    private (SstvModeInfo Mode, long FirstEnd, int Vis)? _pendingVis;
    private static readonly int RefineSpan = (int)(0.025 * TrackRate);

    /// <summary>The VIS code's true end, from up to 25 ms after <paramref name="first"/> (where it was
    /// first found): where the end of the leader, the start bit, the bits read and the stop bit best fit
    /// their frequencies (each read over its whole 30 ms but the edges).</summary>
    private long Refine(long first, int vis)
    {
        double ms = TrackRate / 1000.0;
        var expected = new double[11];
        expected[0] = SstvModes.LeaderHz;
        expected[1] = SstvModes.SyncHz;
        for (int i = 0; i < 8; i++)
        {
            bool one = i < 7 ? (vis >> i & 1) == 1 : System.Numerics.BitOperations.PopCount((uint)vis) % 2 == 1;   // the parity bit
            expected[2 + i] = one ? SstvModes.VisOneHz : SstvModes.VisZeroHz;
        }
        expected[10] = SstvModes.SyncHz;
        long best = first;
        double bestCost = double.MaxValue;
        for (long end = first; end <= first + RefineSpan && end <= TrackEnd; end += 2)
        {
            double cost = 0;
            for (int k = 0; k < 11; k++)
            {
                // Part k (0: the last 30 ms of the leader) starts (10 - k) * 30 ms before the stop bit's start.
                long partStart = end - (long)((11 - k) * 30 * ms);
                cost += Math.Abs(Weighted(partStart + 3 * ms, partStart + 27 * ms).Hz - expected[k]);
            }
            if (cost < bestCost) { bestCost = cost; best = end; }
        }
        return best;
    }

    // ---- step 3: the picture ----

    private Image? _image;
    private Image? _faded;   // a picture whose signal has gone, kept in case it comes back
    private double _fadedEnd;  // where it would have ended (worked out once: its timing can't change while it waits)

    /// <summary>The picture's signal has gone: keep it, waiting, rather than end it. Pulses of the same
    /// mode on its beat before its planned end are the same transmission (Resume); anything else ends it.</summary>
    private void Fade()
    {
        if (_image is not { } image) return;
        _image = null;
        _faded = image;
        _fadedEnd = image.PlannedEnd;
        _pulses.Clear();
        _pulseStart = -1;
        Faded?.Invoke(image.Drawn);
    }

    private void Resume(int line, double jump = 0)
    {
        if (_faded is not { } image) return;
        _faded = null;
        _image = image;
        _pulses.Clear();
        _pulseStart = -1;
        if (jump != 0) image.Jump(line, jump);   // the sender's timing jumped while the signal was gone
        image.Resume(line);
        Resumed?.Invoke(line);
    }

    private void Begin(SstvModeInfo mode, long start, bool joinedLate = false)
    {
        // A picture arriving (or waiting through a fade) when another starts with its VIS code: kept going in the
        // background for a few lines, to see whether its syncs carry on (two stations sending at once) or it had
        // ended there.
        // Also a picture waiting through a fade when another is found from its syncs alone (not on the waiting
        // one's beat: that would be Resume). Seen Dec 5, 2026: a louder station's Scottie 2, its VIS code lost under a
        // Scottie 1 already arriving, hid the Scottie 1's syncs; RFpix waited, found the Scottie 2 from its syncs, and
        // cut the Scottie 1 off at line 75, where MMSSTV kept it whole. Its doubling is counted from where it faded.
        bool waitedOn = joinedLate && _image is null && _faded is not null;
        if ((_image ?? _faded) is { } arriving && (waitedOn || !joinedLate && !arriving.JoinedLate))
        {
            EndOverlapped();   // (a third picture: the second one's over)
            _image = _faded = null;
            arriving.ToBackground(fromFade: waitedOn);
            _overlapped = arriving;
        }
        if (_image is not null || _faded is not null) End();   // a new picture cuts the last one short
        _pulses.Clear();
        _pulseStart = -1;
        // Drop the track before the picture (not what a picture still going in the background needs).
        long keepFrom = Math.Min(start - TrackRate / 10, _overlapped?.FirstNeeded ?? long.MaxValue);
        DropTrack((int)Math.Max(0, keepFrom - _trackStart));
        _image = new Image(this, mode, start, joinedLate);
        Started?.Invoke(mode);
    }

    // ---- two pictures at once ----

    private Image? _overlapped;   // the picture arriving when another started, carried on meanwhile

    /// <summary>How many lines after another picture started a picture in the background must show its own syncs
    /// (on <see cref="DoubledSyncs"/> of them) to count as still being sent; otherwise it had ended there.</summary>
    internal const int DoubledLines = 8, DoubledSyncs = 3;
    /// <summary>If that first look fails, a longer one: <see cref="LongDoubledSyncs"/> of the first <see cref="LongDoubledLines"/>
    /// lines. Seen Dec 5, 2026: under a louder station, the first 8 lines fell in a deep fade, and the first picture's
    /// syncs only showed clearly from line 11 on. The longer look needs a larger share: noise alone, with its best match on
    /// every line, passes 3 of 8 about one time in 8, but 9 of 24 hardly ever (about 1 in 3000).</summary>
    internal const int LongDoubledLines = 24, LongDoubledSyncs = 9;

    private void AdvanceOverlapped(long end)
    {
        if (_overlapped is not { } o) return;
        o.Advance(end);
        if (o.Done || end > o.PlannedEnd + 2 * o.LineSamples) EndOverlapped();
        else if (!o.Decided && (o.BackgroundLines == DoubledLines || o.BackgroundLines == LongDoubledLines))
        {
            bool first = o.BackgroundLines == DoubledLines;
            if (o.StillSentCheck(first ? DoubledSyncs : LongDoubledSyncs)) o.StillSent();   // doubling: kept to its end
            else if (!first) EndOverlapped();                                               // it had ended where the other started
        }
    }

    private void EndOverlapped()
    {
        if (_overlapped is not { } o) return;
        _overlapped = null;
        bool doubled = o.Decided;
        var picture = o.Finish(doubled ? null : o.BackgroundFrom);
        if (picture is not null) Finished?.Invoke(picture with { Overlapped = true, DoubledAt = doubled ? o.BackgroundFrom : null });
    }

    /// <summary>Ends the picture being received (the signal has stopped, or listening stops).</summary>
    public void End()
    {
        if (_image is null && _faded is null) EndOverlapped();   // (listening stops: one in the background too)
        if ((_image ?? _faded) is not { } image) return;
        _image = _faded = null;
        _lastEnd = TrackEnd;
        _pulses.Clear();
        _pulseStart = -1;
        var picture = image.Finish();
        if (picture is not null) Finished?.Invoke(picture);
    }

    /// <summary>One picture being received.</summary>
    private sealed class Image
    {
        private readonly SstvReceiver _rx;
        public readonly SstvModeInfo Mode;
        public readonly bool JoinedLate;
        private long _start;                     // track sample where the first line's time begins (checked
                                                 // against the first lines' syncs: CheckStart)
        private readonly double _lineSamples;    // nominal line length, in track samples
        private readonly double _syncOffset;     // where in a line its sync starts (ms)
        private readonly List<(int Line, double At)> _syncs = new();
        private int _lines;                      // sound lines drawn so far
        private int _missedSyncs;
        private readonly byte[] _bgra;
        private readonly bool _autoSlant;        // as set when the picture started
        private AnalogDrawing _drawing;          // as set when the picture started, or asked for by Redraw

        // The noise, measured on the sync pulses (the middle of the last few lines' figures): in a fade, a
        // pixel whose tone is hardly above the noise leans on its neighbours, rather than showing as a random
        // shade (see Smooth). FadeWeight: how much the noise counts against a pixel's tone in judging how far
        // to trust it (10 in 0.7.2-0.7.4, tuned by PSNR, which rewards smoothness; 3 since Nov 28, 2026, picked
        // by eye against MMSSTV on Dan's recordings: a weak pixel keeps more of its own reading).
        internal static double FadeWeight = 3;
        private readonly List<double> _noises = new();
        private double _noise;

        public Image(SstvReceiver rx, SstvModeInfo mode, long start, bool joinedLate = false)
        {
            _rx = rx;
            _autoSlant = rx.AutoSlant;
            _drawing = rx.Drawing;
            // The noise as measured on the VIS code's leader, counted as five syncs' worth.
            if (!joinedLate && rx._visNoise > 0) { for (int i = 0; i < 5; i++) _noises.Add(rx._visNoise); _noise = rx._visNoise; }
            Mode = mode;
            JoinedLate = joinedLate;
            bool scottie = mode.IsScottie;
            // Scottie starts with one extra sync; its lines' own syncs come between blue and red.
            _start = start + (scottie ? (long)Math.Round(mode.SyncMs * TrackRate / 1000) : 0);
            _syncOffset = scottie ? 2 * (mode.GapMs + mode.ScanMs) : 0;
            _lineSamples = mode.LineMs * TrackRate / 1000;
            _bgra = new byte[4 * mode.Width * mode.Height];
            for (int i = 3; i < _bgra.Length; i += 4) _bgra[i] = 255;
        }

        /// <summary>The line's start, by the timing found so far.</summary>
        private double LineStart(int line)
        {
            var (a, b) = Timing();
            return a + b * line + ShiftAt(line);
        }

        // Where the sender's timing jumped (seen on the air, Nov 28, 2026: a Martin 1's lines suddenly came 14 ms
        // early, most likely a hiccup on the sending computer; MMSSTV carried on, RFpix took the rest for a new
        // picture): from this line on, every line comes this many track samples later (earlier if negative).
        private readonly List<(int Line, double Samples)> _jumps = new();

        private double ShiftAt(int line)
        {
            double shift = 0;
            foreach (var (from, samples) in _jumps) if (line >= from) shift += samples;
            return shift;
        }

        /// <summary>The most the sender's timing may have jumped for a returning signal still to count as the same
        /// picture: 25 ms, and at most a tenth of a line (another station's picture in the same mode, found
        /// without its VIS code, falls anywhere in the line).</summary>
        private double JumpLimit => Math.Min(0.025 * TrackRate, 0.1 * _lineSamples);

        /// <summary>The signal came back at <paramref name="line"/> with the sender's timing moved by
        /// <paramref name="samples"/>: from where, between the last sync found and there? Where the sync tone fits
        /// the new timing better than the old from then on.</summary>
        public void Jump(int line, double samples)
        {
            int width = (int)Math.Round(Mode.SyncMs * TrackRate / 1000);
            double offset = _syncOffset * TrackRate / 1000;
            int first = _syncs.Count > 0 ? _syncs[^1].Line + 1 : 0, from = line;
            double gain = 0, best = 0;
            for (int l = line - 1; l >= first; l--)
            {
                double at = LineStart(l) + offset;
                gain += SyncToneAt(at + samples, width) - SyncToneAt(at, width);
                if (gain > best) { best = gain; from = l; }
            }
            _jumps.Add((from, samples));
            _fitted = null;
        }

        // A straight line through the syncs found: where line 0 starts, and the line length. Worked out once for the
        // syncs, jumps and start as they are (anything that changes them clears it): it's asked for with every sample.
        private (double, double)? _fitted;

        private (double Start, double Length) Timing() => _fitted ??= Fit();

        private (double Start, double Length) Fit()
        {
            if (_syncs.Count < 4) return (_start, _lineSamples);
            if (!_autoSlant)
            {
                // The standard line length; where line 0 starts is the middle of where the syncs put it
                // (the middle one, so a few noise bursts taken for syncs don't move it).
                var starts = _syncs.Select(s => s.At - ShiftAt(s.Line) - _lineSamples * s.Line).OrderBy(v => v).ToList();
                return (starts[starts.Count / 2], _lineSamples);
            }
            // Fit, then fit again without the syncs far from the line (noise mistaken for syncs).
            var points = _syncs.Select(s => (s.Line, At: s.At - ShiftAt(s.Line))).ToList();
            (double, double) fit = (_start, _lineSamples);
            for (int pass = 0; pass < 2; pass++)
            {
                if (points.Count < 4) break;
                double n = points.Count, sx = 0, sy = 0, sxx = 0, sxy = 0;
                foreach (var (l, at) in points) { sx += l; sy += at; sxx += (double)l * l; sxy += l * at; }
                double d = n * sxx - sx * sx;
                if (d <= 0) break;
                double b = (n * sxy - sx * sy) / d, a = (sy - b * sx) / n;
                // A sound card is never more than 1% off.
                if (Math.Abs(b / _lineSamples - 1) > 0.01) break;
                fit = (a, b);
                double tolerance = 0.002 * TrackRate;   // 2 ms
                points = points.Where(p => Math.Abs(p.At - (a + b * p.Line)) < tolerance).ToList();
            }
            return fit;
        }

        public double LineSamples => _lineSamples;

        /// <summary>Draws the lines whose sound has all arrived. While <paramref name="waiting"/> (the syncs
        /// have gone), the lines are still drawn on the timing found so far, as MMSSTV does: on a weak band the
        /// picture often carries on after its syncs can no longer be found. If they're found again, on two
        /// lines running, the picture carries on as before.</summary>
        public void Advance(long trackEnd, bool waiting = false)
        {
            while (_lines < Mode.SoundLines)
            {
                double start = LineStart(_lines);
                if (start + _lineSamples * 1.02 + 0.03 * TrackRate > trackEnd) return;   // not all here yet
                bool found = FindSync(_lines);
                DrawLine(_lines, LineStart(_lines));
                _lines++;
                if (_lines == CheckLines && !JoinedLate) CheckStart();
                if (BackgroundFrom is not null)
                {
                    // Drawn on its timing while another picture arrives; its syncs counted to tell if it's still sent.
                    // (Its sync tone right on its beat: the other picture's syncs fall anywhere, and the sync search,
                    // 8 ms either way, would often take one for this picture's.)
                    BackgroundLines++;
                    if (BackgroundLines <= LongDoubledLines) LookForOwnSync(_lines - 1);
                    continue;
                }
                if (waiting)
                {
                    _foundRun = found ? _foundRun + 1 : 0;
                    if (_foundRun >= 2) { _rx.Resume(_lines); return; }   // its syncs are back: Advance goes on from there
                }
                else
                {
                    if (_lines <= _resumeLine) _missedSyncs = 0;   // the gap before a fade's end isn't counted again
                    if (_missedSyncs >= 20)   // no syncs for 20 lines: the signal has gone (perhaps only for a while)
                    {
                        _fadedAt ??= _lines;
                        _rx.Fade();
                        return;
                    }
                }
                if (_lines % 4 == 0 || _lines == Mode.SoundLines) _rx.Progress?.Invoke(Snapshot(), Drawn);
            }
            if (BackgroundFrom is null) _rx.End();   // complete (one in the background is finished by the receiver)
        }

        private int _foundRun;
        private int? _fadedAt;   // the line where the syncs first went (null if they never did)

        // ---- in the background, while another picture arrives ----

        /// <summary>The line where another picture started, or null while this one is the picture arriving.</summary>
        public int? BackgroundFrom { get; private set; }
        public int BackgroundLines { get; private set; }   // lines drawn since
        public int BackgroundSyncs { get; private set; }   // at the last check, how many of them had its sync (at the same place)

        /// <summary>Another picture has started: this one carries on in the background. If its syncs don't, it's kept
        /// only as far as it was heard (as a picture whose signal went).</summary>
        public void ToBackground(bool fromFade = false)
        {
            BackgroundFrom = fromFade && _fadedAt is int faded ? faded : _lines;
            _fadedAt ??= _lines;
        }

        public bool Done => _lines >= Mode.SoundLines;

        /// <summary>Its syncs carried on after the other picture started: it's still being sent, so it's kept to its
        /// end (as a picture whose signal came back), however much the other station covers it.</summary>
        public void StillSent() { _fadedAt = null; Decided = true; }
        public bool Decided { get; private set; }

        // Where this picture's own sync was found on each line since the other picture started (track samples off its
        // beat): its sender may also have jumped meanwhile (seen Nov 28, 2026: the same station, twice).
        private readonly List<double> _ownSyncs = new();

        /// <summary>Looks for this picture's sync on a line, within <see cref="JumpLimit"/> of its beat: 1200 Hz well above
        /// what there is just before and after it (so it's found even under a louder station, whose tones elsewhere
        /// hardly reach 1200 Hz), and not where the other picture's own sync falls (their lines can line up for a few
        /// lines running: 3 lines of Robot 36 take as long as 2 of Martin 2).</summary>
        private void LookForOwnSync(int line)
        {
            int width = (int)Math.Round(Mode.SyncMs * TrackRate / 1000);
            double beat = LineStart(line) + _syncOffset * TrackRate / 1000, edge = Math.Min(Ms(1), width / 4.0);
            double best = 0, bestAt = 0;
            for (double d = -JumpLimit; d <= JumpLimit; d += Ms(0.25))
            {
                double a = beat + d;
                double inside = _rx.Tone(SstvModes.SyncHz, a + edge, a + width - edge);
                double before = _rx.Tone(SstvModes.SyncHz, a - Ms(1) - width + 2 * edge, a - Ms(1));
                double after = _rx.Tone(SstvModes.SyncHz, a + width + Ms(1), a + 2 * width + Ms(1) - 2 * edge);
                double contrast = inside / (0.5 * (before + after) + 1e-12);
                if (contrast > best) { best = contrast; bestAt = d; }
            }
            bool theirs = _rx._image is { } other && !ReferenceEquals(other, this) && other.HasSyncNear(beat + bestAt, width);
            if (best > 4 && !theirs) _ownSyncs.Add(bestAt);
        }

        /// <summary>After <see cref="DoubledLines"/> lines (or <see cref="LongDoubledLines"/>): was this picture still being sent?
        /// Yes if at least <paramref name="needed"/> of its syncs were found, at the same place (within 2 ms); if that place is off its
        /// beat, its sender's timing jumped, and it's followed from where.</summary>
        public bool StillSentCheck(int needed = DoubledSyncs)
        {
            if (_ownSyncs.Count < needed) return false;
            var sorted = _ownSyncs.OrderBy(v => v).ToList();
            double middle = sorted[sorted.Count / 2];
            BackgroundSyncs = sorted.Count(v => Math.Abs(v - middle) <= Ms(2));
            if (BackgroundSyncs < needed) return false;
            if (Math.Abs(middle) > Ms(3)) Jump(_lines, middle);
            return true;
        }

        /// <summary>Whether this picture's own sync covers any of a sync <paramref name="width"/> long at
        /// <paramref name="at"/> (2 ms to spare either way).</summary>
        public bool HasSyncNear(double at, int width)
        {
            var (a, b) = Timing();
            double offset = _syncOffset * TrackRate / 1000;
            int line = (int)Math.Round((at - offset - a - ShiftAt(int.MaxValue)) / b);
            double d = at - (LineStart(line) + offset);
            return d > -width - Ms(2) && d < Mode.SyncMs * TrackRate / 1000 + Ms(2);
        }

        /// <summary>The first track sample this picture still needs (it's drawn again from the start at the end).</summary>
        public long FirstNeeded => (long)Math.Floor(Math.Min(_start, LineStart(0))) - TrackRate / 10;

        // How much of each line's sync window, on its beat, is the 1200 Hz sync tone (scaled: about 0 in noise
        // alone, 1 for a clean sync), much more than noise wherever the picture's signal is still there, however
        // weak its syncs.
        private readonly List<double> _syncTone = new();

        /// <summary>The lines to keep: all of them, unless the syncs went and the signal never came back.
        /// Then up to the last line heard: the last whose sync was found on the beat, or the end of the last
        /// stretch (16 lines) where the sync tone still stood out on it. So a sender who stopped, or a band that
        /// closed, doesn't leave the rest of the picture as noise; and a "picture" never heard at all (noise, or
        /// the start of a digital transmission, taken for a VIS code) is dropped.</summary>
        private int LinesHeard(int lines)
        {
            if (_fadedAt is not int from || from >= lines) return lines;
            const int Run = 16;
            int last = 0;
            foreach (var (line, at) in _syncs)
                if (line < lines && Math.Abs(at - LineStart(line)) <= Ms(2)) last = Math.Max(last, line + 1);
            for (int line = 0; line + Run <= Math.Min(lines, _syncTone.Count); line++)
            {
                double sum = 0;
                for (int k = 0; k < Run; k++) sum += _syncTone[line + k];
                if (sum / Run >= HeardTone) last = Math.Max(last, line + Run);
            }
            // Close to the end: the whole picture.
            return lines - last <= Run ? lines : last;
        }

        public int Drawn => Mode.Color == SstvColor.PD ? 2 * _lines : _lines;

        private int _resumeLine = -1;   // after a fade: the line where the signal came back

        /// <summary>Where the picture would have ended (track sample), by its timing.</summary>
        public double PlannedEnd => LineStart(Mode.SoundLines);

        /// <summary>A picture found from its syncs, starting at <paramref name="start"/> (as
        /// <see cref="MatchSyncs"/> gives it): is it this picture's own line, after a fade? Its line number, after
        /// the last line with a sync and before the end, if it falls on this picture's beat (within 5 ms: Jump 0),
        /// or near it (within <see cref="JumpLimit"/>: the sender's timing jumped by Jump); otherwise null.</summary>
        public (int Line, double Jump)? LineAt(long start)
        {
            if (_syncs.Count == 0) return null;
            double at = start + (Mode.IsScottie ? Math.Round(Mode.SyncMs * TrackRate / 1000) : 0);
            var (a, b) = Timing();
            double shift = ShiftAt(int.MaxValue);
            int line = (int)Math.Round((at - a - shift) / b);
            if (line <= _syncs[^1].Line || line >= Mode.SoundLines) return null;
            double off = at - (a + b * line + shift);
            if (Math.Abs(off) <= 0.005 * TrackRate) return (line, 0);
            return Math.Abs(off) <= JumpLimit ? (line, off) : null;
        }

        /// <summary>Carries on after a fade: the signal came back at <paramref name="line"/>.</summary>
        public void Resume(int line)
        {
            _resumeLine = line;
            _missedSyncs = 0;
            _foundRun = 0;
            _fadedAt = null;   // it came back: the whole picture is kept (a later fade starts the count again)
        }

        // Looks for the line's sync pulse within 8 ms of where it should be: true if it's found.
        private bool FindSync(int line)
        {
            double expected = LineStart(line) + _syncOffset * TrackRate / 1000;
            int width = (int)Math.Round(Mode.SyncMs * TrackRate / 1000);
            int range = (int)(0.008 * TrackRate);
            MeasureSyncTone(line, expected, width);
            double best = -1;
            int bestAt = 0;
            // A sync is a stretch near 1200 Hz between brighter tones: score = samples inside below 1350 Hz.
            long first = (long)Math.Round(expected) - range - 2;
            var hz = _rx.SmoothedRun(first, 2 * range + width + 5);
            float At(long s) => hz[s - first];
            for (int d = -range; d <= range; d++)
            {
                long at = (long)Math.Round(expected) + d;
                int inside = 0;
                for (int k = 0; k < width; k++)
                {
                    float f = At(at + k);
                    if (f > 1000 && f < 1350) inside++;
                }
                float before = At(at - 2), after = At(at + width + 2);
                double score = inside + (before > 1400 ? 2 : 0) + (after > 1400 ? 2 : 0);
                if (score > best) { best = score; bestAt = d; }
            }
            if (best >= 0.7 * width)
            {
                // The noise on this sync (its middle, clear of its edges), if it's long enough to tell.
                double syncAt = Math.Round(expected) + bestAt;
                if (width - Ms(2) >= Ms(2.5))
                {
                    _noises.Add(_rx.NoiseIn(syncAt + Ms(1), syncAt + width - Ms(1), 1050, 1350));
                    if (_noises.Count > 15) _noises.RemoveAt(0);
                    _noise = _noises.OrderBy(v => v).ElementAt(_noises.Count / 2);
                }
                _syncs.Add((line, (long)Math.Round(expected) + bestAt - _syncOffset * TrackRate / 1000));
                _fitted = null;
                _missedSyncs = 0;
                return true;
            }
            _missedSyncs++;
            return false;
        }

        // The sync tone's share of the power in the line's sync window, on the beat (the best within a
        // millisecond either side), clear of the window's edges.
        private void MeasureSyncTone(int line, double expected, int width)
        {
            double best = 0;
            for (double d = -Ms(1); d <= Ms(1); d += Ms(0.25)) best = Math.Max(best, SyncToneAt(expected + d, width));
            while (_syncTone.Count < line) _syncTone.Add(0);
            if (_syncTone.Count == line) _syncTone.Add(best);
        }

        // Scaled so that noise alone reads about 0 and a clean sync 1, whatever the sync's length: in a short
        // window noise alone looks more like a tone (about 1 / the number of independent noise samples in it,
        // given the input filter's width).
        private double SyncToneAt(double at, int width)
        {
            double edge = Math.Min(Ms(1), width / 4.0);
            double from = at + edge, to = at + width - edge;
            double tone = _rx.Tone(SstvModes.SyncHz, from, to);
            var sums = _rx.PowerSums((long)Math.Ceiling(from), (long)Math.Ceiling(to));
            double power = sums[^1] / Math.Max(1, sums.Length - 1);
            if (power <= 0) return 0;
            double noiseAlone = 1 / Math.Max(1.5, (to - from) * 2 * CutoffHz / TrackRate);
            return (tone / power - noiseAlone) / (1 - noiseAlone);
        }

        // Where the picture starts, checked once its first lines have arrived: the VIS code's end gives it to
        // a few milliseconds in noise, sometimes 10-30 ms out (more than the sync search reaches, and then no
        // sync is ever found). The first lines' syncs together, as sync tone on their beat, pin it down.
        private const int CheckLines = 8;

        private void CheckStart()
        {
            int width = (int)Math.Round(Mode.SyncMs * TrackRate / 1000);
            double offset = _syncOffset * TrackRate / 1000, best = 0, bestShift = 0;
            for (double shift = -Ms(30); shift <= Ms(30); shift += Ms(0.25))
            {
                double sum = 0;
                for (int line = 0; line < CheckLines; line++) sum += SyncToneAt(_start + shift + line * _lineSamples + offset, width);
                if (sum > best) { best = sum; bestShift = shift; }
            }
            if (best / CheckLines < HeardTone) return;   // not clear enough: keep what the VIS code said
            _start += (long)Math.Round(bestShift);
            // Syncs found where the old start put them are noise, unless they agree with the new one.
            _syncs.RemoveAll(s => Math.Abs(s.At - (_start + _lineSamples * s.Line)) > Ms(2));
            _fitted = null;
            _missedSyncs = 0;
        }

        // The value (0-255) of a scan's pixels, averaged over each pixel's time. The frequency
        // track blurs sharp changes over a millisecond or more (its filter), so a scan's first and last
        // pixels would take in some of the tone before or after it: a 1200 Hz sync just after
        // Robot's colour scan reads as "no colour", which shows as a green stripe down the right
        // edge. So pixels are read only from the part of the scan clear of that blur; the edge
        // pixels take the nearest clear value.
        internal static double EdgeMs = 1.5;

        // Each scan's own values and how sure of each one we are (0 to 1), per slot in the order they came. The
        // sureness is how much of the power around the pixel (a millisecond either side: fading changes over
        // tenths of a second) is the tone rather than the noise.
        private readonly List<(float[] Raw, float[] Ratio)>[] _scans = { new(), new(), new(), new() };
        private readonly int[] _scanAt = new int[4];   // redrawing (Finish): the next scan of each slot
        private bool _redrawing;

        private double[] Scan(double at, double ms, int width, int slot)
        {
            if (_redrawing) return Smooth(slot, _scanAt[slot]++, below: true);
            var raw = new float[width];
            var sure = new float[width];
            double samples = ms * TrackRate / 1000, step = samples / width;
            double edge = Math.Min(Ms(EdgeMs), samples / 4);
            double lo = at + edge, hi = at + samples - edge;
            long p0 = (long)Math.Floor(at - Ms(1)), p1 = (long)Math.Ceiling(at + samples + Ms(1));
            var sums = _rx.PowerSums(p0, p1);
            int half = (int)Ms(1);
            for (int x = 0; x < width; x++)
            {
                double from = Math.Max(at + x * step, lo), to = Math.Min(at + (x + 1) * step, hi);
                if (Math.Ceiling(from) >= to)
                {
                    // Narrower than a track sample, or in the blurred edge: the nearest clear sample.
                    double centre = Math.Round(Math.Clamp(at + (x + 0.5) * step, lo, hi));
                    from = centre; to = centre + 1;
                }
                var (hz, _) = _rx.Weighted(from, to);
                if (hz <= 0) { raw[x] = 0; sure[x] = 0; continue; }
                raw[x] = (float)Math.Clamp((hz - SstvModes.BlackHz) / (SstvModes.WhiteHz - SstvModes.BlackHz) * 255, 0, 255);
                // Kept: how strong the tone is against the noise (no noise measured yet: clear). How far that's
                // trusted is worked out when drawing (Sure), so the picture can be drawn again another way.
                double ratio = float.PositiveInfinity;
                if (_noise > 0)
                {
                    long c = (long)Math.Round(at + (x + 0.5) * step) - p0;
                    long a = Math.Clamp(c - half, 0, sums.Length - 1), b = Math.Clamp(c + half, 0, sums.Length - 1);
                    double power = b > a ? (sums[b] - sums[a]) / (b - a) : 0;
                    // How much of the power is the tone: all of it on a clean signal, little in a deep fade.
                    ratio = Math.Max(0, power - _noise) / _noise;
                }
                sure[x] = (float)ratio;
            }
            _scans[slot].Add((raw, sure));
            return Smooth(slot, _scans[slot].Count - 1, below: false);
        }

        // A pixel's value from its own and its neighbours' (the scans above and below it, and the pixels
        // either side), each counted by how much it can be trusted: a pixel heard clearly is its own value;
        // a weak one leans on its neighbours, the more the weaker it is. Only the measured values are used,
        // never the drawn ones, so nothing is carried on down the picture (copying down line after line
        // makes streaks on a weak signal). Only in a deep fade, where the lines next to it were lost too,
        // does it look a little further up and down (FadeReach). How it's drawn (_drawing):
        //  - Shorter guessing: as above; a pixel with nothing to lean on is its own reading.
        //  - Own share: the same, but every pixel keeps at least OwnShare of its own reading.
        //  - No smoothing: each pixel its own reading, as MMSSTV draws.
        // In the colour-difference scans of Robot and PD (YCrCb), weak colour leans to grey (ChromaPull): noise
        // reads as the filter's middle, 1750 Hz, which on that scale is green, so a deep fade came out as a
        // green wash (Dan's recordings, Nov 28, 2026).
        private double[] Smooth(int slot, int index, bool below)
        {
            var list = _scans[slot];
            var (raw, ratio) = list[index];
            int width = raw.Length;
            var values = new double[width];
            if (_drawing == AnalogDrawing.NoSmoothing)
            {
                for (int x = 0; x < width; x++) values[x] = raw[x];
                return values;
            }
            bool chroma = slot is 1 or 2 && Mode.Color != SstvColor.Gbr;
            double ownShare = _drawing == AnalogDrawing.OwnShare ? OwnShare : 0;
            // How sure a pixel is, from its tone against the noise: 1 when clear, 0 with no tone at all.
            static double Sure(float r) => float.IsPositiveInfinity(r) ? 1 : r <= 0 ? 0 : r / (r + FadeWeight);
            // Trust, from how sure: none at all for a tone hardly above the noise (noise alone sometimes looks
            // like a little tone, and many such pixels in a deep fade would add up to a lot of noise).
            static double Trust(double k) => k >= 0.999 ? 1000 : k <= TrustFloor ? 0 : (k - TrustFloor) / (1 - k);
            for (int x = 0; x < width; x++)
            {
                double pc = Trust(Sure(ratio[x]));
                if (pc >= 1000) { values[x] = raw[x]; continue; }
                double own = pc * raw[x], ownWeight = pc;
                if (chroma) { own += ChromaPull * 128; ownWeight += ChromaPull; }
                double total = 0, weight = 0;   // the neighbours'
                void Add(float[] r, float[] q, int xx, double detail)
                {
                    if (xx < 0 || xx >= width) return;
                    double k = Sure(q[xx]);
                    if (k <= TrustFloor) return;
                    double p = Trust(k);
                    double w = 1 / (1 / p + detail);
                    total += w * r[xx]; weight += w;
                }
                void AddLine(int i, double detail)
                {
                    if (i < 0 || i >= list.Count || i > index && !below) return;
                    var (r, q) = list[i];
                    if (r.Length != width) return;
                    Add(r, q, x, detail); Add(r, q, x - 1, detail + DetailH); Add(r, q, x + 1, detail + DetailH);
                }
                Add(raw, ratio, x - 1, DetailH);
                Add(raw, ratio, x + 1, DetailH);
                AddLine(index - 1, DetailV);
                AddLine(index + 1, DetailV);
                for (int d = 2; d <= FadeReach && pc + weight < Enough; d++)
                {
                    AddLine(index - d, DetailV * d * d);
                    AddLine(index + d, DetailV * d * d);
                }
                double all = ownWeight + weight;
                double v = all > 1e-9 ? (own + total) / all : raw[x];
                // Own share: the neighbours may say at most the rest.
                if (ownShare > 0 && weight > 1e-9 && ownWeight / all < ownShare)
                {
                    double mine = ownWeight > 1e-9 ? own / ownWeight : raw[x];
                    v = ownShare * mine + (1 - ownShare) * total / weight;
                }
                values[x] = v;
            }
            return values;
        }

        private double Ms(double ms) => ms * TrackRate / 1000;

        // Robot 36's colour: each line carries one colour difference; kept for its pair. Which one each line
        // carried, for drawing it again.
        private double[]? _cr, _cb;
        private readonly Dictionary<int, bool> _isCr = new();

        // The lines take turns, R-Y then B-Y, and the tone between says which (1500 Hz before R-Y, 2300 Hz before
        // B-Y). One line's tone alone can't be trusted: noise reads as about 1750 Hz, "R-Y" nearly every time, so in a
        // fade no new B-Y was taken and one line's was repeated down the picture as stripes (Dan's ISS pictures,
        // Jan 2, 2027). So whose turn it is comes from every line heard: noise, reading the same on even and odd
        // lines, cancels out.
        private readonly Dictionary<int, double> _turns = new();
        private double _turn;   // their total: 0 or more, the even lines carry R-Y

        private void HearSeparator(int line, double start)
        {
            var m = Mode;
            double sep = start + Ms(m.SyncMs + m.PorchMs + m.ScanMs);
            double hz = MeanHz(sep + Ms(0.5), Ms(m.GapMs - 1));
            // +1 for a clear R-Y tone, -1 for a clear B-Y one (nothing for silence), turned over on odd lines.
            double says = hz > 0 ? Math.Clamp((1900 - hz) / 400, -1, 1) : 0;
            if (line % 2 != 0) says = -says;
            _turn += says - _turns.GetValueOrDefault(line);
            _turns[line] = says;
        }

        private void DrawLine(int line, double start)
        {
            var m = Mode;
            int w = m.Width;
            switch (m.Color)
            {
                case SstvColor.Gbr when m.Mode is SstvMode.Martin1 or SstvMode.Martin2:
                {
                    double g = start + Ms(m.SyncMs + m.PorchMs);
                    double b = g + Ms(m.ScanMs + m.GapMs), r = b + Ms(m.ScanMs + m.GapMs);
                    PutRgb(line, Scan(r, m.ScanMs, w, 0), Scan(g, m.ScanMs, w, 1), Scan(b, m.ScanMs, w, 2));
                    break;
                }
                case SstvColor.Gbr:
                {
                    double g = start + Ms(m.GapMs);
                    double b = g + Ms(m.ScanMs + m.GapMs), r = b + Ms(m.ScanMs + m.SyncMs + m.GapMs);
                    PutRgb(line, Scan(r, m.ScanMs, w, 0), Scan(g, m.ScanMs, w, 1), Scan(b, m.ScanMs, w, 2));
                    break;
                }
                case SstvColor.Robot when m.Mode == SstvMode.Robot36:
                {
                    double y0 = start + Ms(m.SyncMs + m.PorchMs);
                    double sep = y0 + Ms(m.ScanMs);
                    double c = sep + Ms(m.GapMs + 1.5);
                    var y = Scan(y0, m.ScanMs, w, 0);
                    // Which colour difference: they take turns, and the separators say whose turn (HearSeparator).
                    bool isCr;
                    if (_redrawing && _isCr.TryGetValue(line, out bool known)) isCr = known;   // (the sound may be gone)
                    else
                    {
                        HearSeparator(line, start);
                        isCr = (line % 2 == 0) == (_turn >= 0);
                        _isCr[line] = isCr;
                    }
                    var colour = Scan(c, m.ScanMs / 2, w, isCr ? 1 : 2);
                    if (isCr) _cr = colour; else _cb = colour;
                    PutYcc(line, y, _cr ?? Gray(w), _cb ?? Gray(w));
                    // The line above shared this colour difference: draw it again with both.
                    if (line > 0 && !isCr && _cr is not null) Redraw(line - 1);
                    if (isCr) _lastY = y;
                    break;
                }
                case SstvColor.Mono:
                {
                    var y = Scan(start + Ms(m.SyncMs + m.PorchMs), m.ScanMs, w, 0);
                    PutRgb(line, y, y, y);
                    break;
                }
                case SstvColor.Robot:
                {
                    double y0 = start + Ms(m.SyncMs + m.PorchMs);
                    double cr = y0 + Ms(m.ScanMs + m.GapMs + 1.5);
                    double cb = cr + Ms(m.ScanMs / 2 + m.GapMs + 1.5);
                    PutYcc(line, Scan(y0, m.ScanMs, w, 0), Scan(cr, m.ScanMs / 2, w, 1), Scan(cb, m.ScanMs / 2, w, 2));
                    break;
                }
                default:
                {
                    double y0 = start + Ms(m.SyncMs + m.PorchMs);
                    var ya = Scan(y0, m.ScanMs, w, 0);
                    var cr = Scan(y0 + Ms(m.ScanMs), m.ScanMs, w, 1);
                    var cb = Scan(y0 + Ms(2 * m.ScanMs), m.ScanMs, w, 2);
                    var yb = Scan(y0 + Ms(3 * m.ScanMs), m.ScanMs, w, 0);
                    PutYcc(2 * line, ya, cr, cb);
                    if (2 * line + 1 < m.Height) PutYcc(2 * line + 1, yb, cr, cb);
                    break;
                }
            }
        }

        private double[]? _lastY;
        private void Redraw(int line) { if (_lastY is not null && _cr is not null && _cb is not null) PutYcc(line, _lastY, _cr, _cb); }

        private double MeanHz(double from, double samples) => _rx.Weighted(from, from + samples).Hz;

        private static double[] Gray(int w) => Enumerable.Repeat(128.0, w).ToArray();

        private void PutRgb(int line, double[] r, double[] g, double[] b)
        {
            if (line >= Mode.Height) return;
            for (int x = 0; x < Mode.Width; x++)
            {
                int i = 4 * (line * Mode.Width + x);
                _bgra[i] = (byte)Math.Round(b[x]);
                _bgra[i + 1] = (byte)Math.Round(g[x]);
                _bgra[i + 2] = (byte)Math.Round(r[x]);
            }
        }

        private void PutYcc(int line, double[] y, double[] cr, double[] cb)
        {
            if (line >= Mode.Height) return;
            for (int x = 0; x < Mode.Width; x++)
            {
                double Y = y[x], R = cr[x] - 128, B = cb[x] - 128;
                int i = 4 * (line * Mode.Width + x);
                _bgra[i] = Clamp(Y + 1.772 * B);
                _bgra[i + 1] = Clamp(Y - 0.344136 * B - 0.714136 * R);
                _bgra[i + 2] = Clamp(Y + 1.402 * R);
            }
        }

        private static byte Clamp(double v) => (byte)Math.Clamp(Math.Round(v), 0, 255);

        private DecodedPicture Snapshot() => new(Mode.Width, Mode.Height, (byte[])_bgra.Clone());

        /// <summary>The picture with the final timing (drawn again from the start), or null if
        /// hardly any of it arrived.</summary>
        public SstvPicture? Finish(int? stopAt = null)
        {
            // The sync tone measured again with the final timing (while arriving, the timing may still have
            // been settling), then the lines heard.
            int width = (int)Math.Round(Mode.SyncMs * TrackRate / 1000);
            _syncTone.Clear();
            for (int line = 0; line < _lines; line++) MeasureSyncTone(line, LineStart(line) + _syncOffset * TrackRate / 1000, width);
            int lines = Math.Min(LinesHeard(_lines), stopAt ?? int.MaxValue);   // (stopAt: where another picture started)
            if (lines < 8) return null;
            _cr = _cb = _lastY = null;
            foreach (var list in _scans) list.Clear();
            if (Mode.Mode == SstvMode.Robot36)
            {
                // Every line's separator first, so the whole picture has its say from the top line down.
                _turns.Clear();
                _turn = 0;
                for (int line = 0; line < lines; line++) HearSeparator(line, LineStart(line));
            }
            for (int line = 0; line < lines; line++) DrawLine(line, LineStart(line));
            // Again, now that each scan's neighbours below are known too (while arriving, a line is drawn
            // from the ones above it only).
            _lines = lines;
            DrawAgain();
            bool complete = lines == Mode.SoundLines;
            return new SstvPicture(Mode, Snapshot(), Drawn, complete, DateTime.Now, JoinedLate)
                { Drawing = _drawing, Redraw = Redraw, ToneToNoiseDb = MedianToneToNoiseDb() };
        }

        // The middle of every pixel's tone-to-noise ratio (a clean pixel's is unmeasured: counted as 40 dB).
        private double? MedianToneToNoiseDb()
        {
            if (_noise <= 0) return null;
            var all = _scans.SelectMany(list => list).SelectMany(scan => scan.Ratio).Where((_, i) => i % 7 == 0)
                            .Select(r => float.IsInfinity(r) ? 1e4 : Math.Max(r, 1e-3)).ToList();
            if (all.Count == 0) return null;
            all.Sort();
            return 10 * Math.Log10(all[all.Count / 2]);
        }

        // Draws every line again from the measurements kept (no sound needed), with the scans below known too;
        // the lines after the last one heard stay black.
        private void DrawAgain()
        {
            _cr = _cb = _lastY = null;
            Array.Clear(_scanAt);
            Array.Clear(_bgra);
            for (int i = 3; i < _bgra.Length; i += 4) _bgra[i] = 255;
            _redrawing = true;
            for (int line = 0; line < _lines; line++) DrawLine(line, LineStart(line));
            _redrawing = false;
        }

        /// <summary>The finished picture drawn again another way (SstvPicture.Redraw). Only once the picture is
        /// finished, when nothing else draws it.</summary>
        private DecodedPicture Redraw(AnalogDrawing drawing)
        {
            lock (_bgra)
            {
                _drawing = drawing;
                DrawAgain();
                return Snapshot();
            }
        }
    }

    // A windowed-sinc low-pass filter: cutoff as a fraction of the sample rate.
    private static double[] MakeLowpass(int taps, double cutoff)
    {
        var h = new double[taps];
        double sum = 0;
        int mid = taps / 2;
        for (int i = 0; i < taps; i++)
        {
            int n = i - mid;
            double sinc = n == 0 ? 2 * cutoff : Math.Sin(2 * Math.PI * cutoff * n) / (Math.PI * n);
            double window = 0.42 - 0.5 * Math.Cos(2 * Math.PI * i / (taps - 1)) + 0.08 * Math.Cos(4 * Math.PI * i / (taps - 1));
            h[i] = sinc * window;
            sum += h[i];
        }
        for (int i = 0; i < taps; i++) h[i] /= sum;
        return h;
    }
}
