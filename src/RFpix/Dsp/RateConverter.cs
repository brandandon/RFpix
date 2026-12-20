// RateConverter.cs - turns sound at any rate into 48 000 samples a second, for the receivers.
//
// RFpix's receivers (analog SSTV, RF-FM+, RF-Hybrid) work at 48 000 samples a second. Many sound cards are set to
// 44 100 in Windows (KF5KWO's SignaLink, Dec 19, 2026): the receivers then got nothing, and no picture came, while
// MMSSTV on the same card decoded. Now sound at any other rate is converted before they see it.
//
// How: each output sample is worked out from the input samples around its moment, weighed by a "windowed sinc"
// (the ideal way to rebuild a smooth signal from its samples, cut to 24 samples each side). The weights for 256
// in-between moments are worked out once, and moments between those are blended. Going down in rate (96 000, say),
// the weights also filter out what 48 000 can't hold. In the sound RFpix uses (up to 3 kHz) the result is within
// a hundredth of a dB of the original, and the timing is kept exactly.

namespace RFpix.Dsp;

public sealed class RateConverter
{
    /// <summary>Samples per second coming out.</summary>
    public const int OutputRate = 48000;

    private const int Half = 24;        // input samples used each side of the moment
    private const int Phases = 256;     // in-between moments worked out ahead

    private int _inputRate;
    private double _step;               // input samples per output sample
    private float[,] _weights = new float[0, 0];
    private float[] _input = new float[4096];
    private int _inputCount;
    private double _position;           // the next output sample's moment, in input samples from _input[0]
    private float[] _output = new float[4096];

    /// <summary>The rate last converted from (0 before any sound).</summary>
    public int InputRate => _inputRate;

    /// <summary>The sound in <paramref name="samples"/> at <paramref name="sampleRate"/>, at 48 000 samples a second.
    /// The array returned is reused by the next call.</summary>
    public (float[] Samples, int Count) Convert(float[] samples, int count, int sampleRate)
    {
        if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        if (sampleRate != _inputRate) Start(sampleRate);

        // Keep the new sound after what's left of the last.
        if (_inputCount + count > _input.Length) Array.Resize(ref _input, Math.Max(_input.Length * 2, _inputCount + count));
        Array.Copy(samples, 0, _input, _inputCount, count);
        _inputCount += count;

        int most = (int)((_inputCount - _position) / _step) + 2;
        if (_output.Length < most) _output = new float[Math.Max(most, _output.Length * 2)];
        int made = 0;
        while (true)
        {
            int whole = (int)Math.Floor(_position);
            if (whole + Half >= _inputCount) break;       // its last input sample hasn't come yet
            double fraction = (_position - whole) * Phases;
            int phase = (int)fraction;
            float blend = (float)(fraction - phase);
            int first = whole - Half + 1;
            double sum = 0;
            for (int k = 0; k < 2 * Half; k++)
            {
                float w = _weights[phase, k] + blend * (_weights[phase + 1, k] - _weights[phase, k]);
                sum += w * _input[first + k];
            }
            _output[made++] = (float)sum;
            _position += _step;
        }

        // Drop the input no longer needed, keeping the 2 x 24 around the next moment.
        int drop = Math.Max(0, (int)Math.Floor(_position) - Half + 1);
        if (drop > 0)
        {
            Array.Copy(_input, drop, _input, 0, _inputCount - drop);
            _inputCount -= drop;
            _position -= drop;
        }
        return (_output, made);
    }

    private void Start(int sampleRate)
    {
        _inputRate = sampleRate;
        _step = sampleRate / (double)OutputRate;
        // Up to 92% of the lower rate's highest frequency is kept; above it, filtered out.
        double cutoff = 0.5 * Math.Min(1.0, OutputRate / (double)sampleRate) * 0.92;   // cycles per input sample
        _weights = new float[Phases + 1, 2 * Half];
        for (int p = 0; p <= Phases; p++)
        {
            double fraction = p / (double)Phases;
            for (int k = 0; k < 2 * Half; k++)
            {
                double t = (k - Half + 1) - fraction;     // input sample's distance from the moment
                double x = 2 * cutoff * t;
                double sinc = Math.Abs(x) < 1e-12 ? 1 : Math.Sin(Math.PI * x) / (Math.PI * x);
                _weights[p, k] = (float)(2 * cutoff * sinc * Kaiser(t / Half));
            }
        }
        // Pre-roll of silence, so the first output sample has the samples before it.
        _inputCount = Half;
        Array.Clear(_input, 0, Half);
        _position = Half;
    }

    // The Kaiser window (beta 8.6: about 90 dB down outside the band), over -1..1.
    private static double Kaiser(double x)
    {
        if (Math.Abs(x) >= 1) return 0;
        const double beta = 8.6;
        return Bessel0(beta * Math.Sqrt(1 - x * x)) / Bessel0(beta);
    }

    private static double Bessel0(double x)
    {
        double sum = 1, term = 1, half = x / 2;
        for (int k = 1; k < 40; k++)
        {
            term *= half / k;
            sum += term * term;
        }
        return sum;
    }
}
