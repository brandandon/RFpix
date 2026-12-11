// OtherSignals.cs - hears the kinds of picture the Receive tab isn't listening for, so it can say so
// ("Analog Signal Detected") and the operator can switch (Dan, Dec 11, 2026). It never switches by itself.
//
// It runs a quiet copy of each other kind's own receiver on the same sound, and calls a kind heard only when
// something certain comes through, so noise doesn't set it off:
//   - analog SSTV: a VIS code read, and at least 16 lines of the picture after it;
//   - DRM (HamDRM): its settings block (FAC) decoded;
//   - RF-FM+: a frame decoded;
//   - RF-Hybrid: a transmission found and its speed told from the pilots.
// Once a kind is heard, its copy is reset and rests for 30 seconds (it only has to say it's there, not decode it),
// so it costs little. The copies don't save, upload or log anything.

using RFpix.Analog;
using RFpix.FmSignal;
using RFpix.HamDrm;
using RFpix.Hybrid;
using RFpix.Settings;

namespace RFpix.Receive;

public sealed class OtherSignals
{
    /// <summary>Lines of an analog picture after its VIS code before it counts as heard.</summary>
    public const int AnalogLines = 16;

    /// <summary>How long a kind's copy rests once it's been heard.</summary>
    public static readonly TimeSpan Rest = TimeSpan.FromSeconds(30);

    private readonly HamDrmReceiver _drm = new();
    private readonly FmSignalLiveReceiver _fm = new();
    private readonly HybridLiveReceiver _hybrid;
    private readonly SstvReceiver _analog = new();
    private volatile bool _hybridFound;
    private volatile int _analogLines;
    private long _samples;                                  // sound seen so far, at the rate it came
    private readonly long[] _restUntil = new long[4];       // by PictureMode
    private PictureMode? _listening;
    private readonly object _lock = new();

    /// <param name="inline">RF-Hybrid's search on the calling thread (tests), not on a worker.</param>
    public OtherSignals(bool inline = false)
    {
        _hybrid = new HybridLiveReceiver { Inline = inline };
        _hybrid.Started += _ => _hybridFound = true;
        _analog.Started += _ => _analogLines = 0;
        _analog.Progress += (_, lines) => _analogLines = lines;
    }

    /// <summary>A kind other than the one listened for was heard (on the sound's thread).</summary>
    public event Action<PictureMode>? Heard;

    /// <summary>A digital kind was heard in the last few seconds (so its sound isn't taken for an analog picture).</summary>
    public bool DigitalHeardLately(int sampleRate) => _samples - _lastDigital < 10L * sampleRate;
    private long _lastDigital = long.MinValue / 2;

    /// <summary>The sound, with the kind the Receive tab is listening for (that one isn't checked here).
    /// <paramref name="holdAnalog"/>: a digital picture is arriving, so no analog picture may start.</summary>
    public void AddSamples(float[] samples, int count, int sampleRate, PictureMode listening, bool holdAnalog)
    {
        lock (_lock)
        {
            if (_listening != listening)
            {
                // Another kind listened for: the copies start afresh (the one now listened for isn't needed).
                ResetAll();
                _listening = listening;
            }
            _samples += count;

            if (listening != PictureMode.Drm && Awake(PictureMode.Drm))
            {
                _drm.AddSamples(samples, count, sampleRate);
                if (_drm.Fac is not null) { _drm.Reset(); Found(PictureMode.Drm, sampleRate); }
            }
            if (listening != PictureMode.Fm && Awake(PictureMode.Fm))
            {
                _fm.AddSamples(samples, count, sampleRate);
                if (_fm.Heard is not null) { _fm.Reset(); Found(PictureMode.Fm, sampleRate); }
            }
            if (listening != PictureMode.Hybrid && Awake(PictureMode.Hybrid))
            {
                _hybrid.AddSamples(samples, count, sampleRate);
                if (_hybridFound) { _hybrid.Reset(); _hybridFound = false; Found(PictureMode.Hybrid, sampleRate); }
            }
            if (listening != PictureMode.Analog && Awake(PictureMode.Analog) && sampleRate == SstvReceiver.InputRate)
            {
                _analog.HoldNewPictures = holdAnalog || DigitalHeardLately(sampleRate);
                _analog.AddSamples(samples.AsSpan(0, count));
                if (_analogLines >= AnalogLines) { _analog.End(); _analogLines = 0; Found(PictureMode.Analog, sampleRate); }
            }
        }
    }

    /// <summary>Forget everything heard (a recording opened, listening stopped).</summary>
    public void Reset()
    {
        lock (_lock)
        {
            ResetAll();
            _listening = null;
        }
    }

    private void ResetAll()
    {
        _drm.Reset();
        _fm.Reset();
        _hybrid.Reset();
        _hybridFound = false;
        _analog.End();
        _analogLines = 0;
        Array.Clear(_restUntil);
    }

    private bool Awake(PictureMode mode) => _samples >= _restUntil[(int)mode];

    private void Found(PictureMode mode, int sampleRate)
    {
        _restUntil[(int)mode] = _samples + (long)(Rest.TotalSeconds * sampleRate);
        if (mode != PictureMode.Analog) _lastDigital = _samples;
        Heard?.Invoke(mode);
    }

    /// <summary>The note shown: short, as Dan asked ("Analog Signal Detected").</summary>
    public static string Note(PictureMode mode) => mode switch
    {
        PictureMode.Analog => "Analog Signal Detected",
        PictureMode.Fm => "RF-FM+ Signal Detected",
        PictureMode.Hybrid => "RF-Hybrid Signal Detected",
        _ => "DRM Signal Detected",
    };
}
