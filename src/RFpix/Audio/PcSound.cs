// PcSound.cs - "This PC's sound" (Dan, Dec 15-19, 2026): RFpix listening to sound the computer itself is playing,
// not only to a sound input. A WebSDR or KiwiSDR in the browser, an SDR program, or a recording played in another
// program can then be decoded without a virtual audio cable.
//
// On Windows they're extra choices in Settings > Radio's Receive list:
//   - "This PC's sound: Speakers (…)": everything played on that output (WASAPI loopback, a software Stereo Mix;
//     every Windows 10 and 11 PC). It hears alerts and other programs too.
//   - "This PC's sound: Chrome" (say): only that program (Windows' per-program loopback, Windows 10 build 20348 or
//     newer, so in practice Windows 11). Listed while the program has sound open.
// Both take a copy of the mix Windows already makes: no driver, and next to no work for the computer.
//
// This file holds what doesn't need Windows (so it's tested everywhere): the choices' ids, and the clock that keeps
// time moving while nothing plays (loopback then sends nothing at all, and the waterfall and decoders would stop).

namespace RFpix.Audio;

public static class PcSound
{
    /// <summary>Ids of the choices: a whole output ("loopback:" and its Windows id) or one program ("app:" and its
    /// process name, lowercase, since its process number changes each time it runs).</summary>
    public const string DevicePrefix = "loopback:", ProgramPrefix = "app:";

    /// <summary>How the choices start in the list.</summary>
    public const string NamePrefix = "This PC's sound: ";

    public static string DeviceId(string outputId) => DevicePrefix + outputId;
    public static string ProgramId(string processName) => ProgramPrefix + processName.ToLowerInvariant();

    /// <summary>Is this one of these choices (not a sound input)?</summary>
    public static bool Is(string? id) =>
        id is not null && (id.StartsWith(DevicePrefix, StringComparison.Ordinal) || id.StartsWith(ProgramPrefix, StringComparison.Ordinal));

    /// <summary>The output a "whole output" choice listens to, or null.</summary>
    /// <summary>A This PC's sound choice in the Receive list, by its name (Windows' and Linux's alike).</summary>
    public static bool IsListed(string? name) => name is not null && name.StartsWith(NamePrefix, StringComparison.Ordinal);

    /// <summary>The input to go back to when This PC's sound is hidden while one of its choices is picked: the sound
    /// input picked before it, if it's still connected, else the first one listed (null: none connected).</summary>
    public static AudioDeviceInfo? InputAfterHiding(IEnumerable<AudioDeviceInfo> devices, string? before)
    {
        var inputs = devices.Where(d => !IsListed(d.Name) && !Is(d.Id)).ToList();
        return inputs.FirstOrDefault(d => d.Id == before) ?? inputs.FirstOrDefault();
    }

    public static string? OutputOf(string id) => id.StartsWith(DevicePrefix, StringComparison.Ordinal) ? id[DevicePrefix.Length..] : null;

    /// <summary>The program (process name) a program choice listens to, or null.</summary>
    public static string? ProgramOf(string id) => id.StartsWith(ProgramPrefix, StringComparison.Ordinal) ? id[ProgramPrefix.Length..] : null;

    /// <summary>Can Windows give one program's sound on its own? Windows 10 build 20348 or newer.</summary>
    public static bool CanHearOneProgram(Version windows) => windows.Major > 10 || windows.Major == 10 && windows.Build >= 20348;

    /// <summary>A program's name for the list: its description (e.g. "Google Chrome") if it has one, else its
    /// process name with a capital.</summary>
    public static string ProgramName(string processName, string? description) =>
        !string.IsNullOrWhiteSpace(description) ? description.Trim() : processName.Length > 0 ? char.ToUpperInvariant(processName[0]) + processName[1..] : processName;
}

/// <summary>Keeps time moving while a loopback sends nothing (nothing playing): asked at each look, it says how much
/// silence to hand on, so the waterfall scrolls and the decoders' timing goes on. While sound arrives it adds none: a
/// gap is filled only once nothing has come for <see cref="IdleSeconds"/>, and then from the last sound on, so the
/// timing joins up.</summary>
/// <summary>Counts the places where Windows says sound was lost in This PC's sound (its "discontinuity" mark), for the
/// log: RF-Hybrid can't follow a jump in the sound's timing, and the waterfall doesn't show one (code review, Dec 23,
/// 2026). Not filled with silence: Windows doesn't say how much is missing.</summary>
public sealed class PcSoundLosses
{
    /// <summary>How often the log may be told (seconds).</summary>
    public const double NoteEvery = 30;

    private int _unsaid;
    private double _saidAt = double.NegativeInfinity;
    private bool _started;

    /// <summary>All of them so far.</summary>
    public int Total { get; private set; }

    /// <summary>A chunk of sound came. A mark on the first one, or on the first after nothing played, is only the sound
    /// starting. Returns a line for the log when there's something new to say, at most every <see cref="NoteEvery"/>.</summary>
    public string? Heard(bool marked, bool afterQuiet, double now)
    {
        if (marked && _started && !afterQuiet) { _unsaid++; Total++; }
        _started = true;
        if (_unsaid == 0 || now - _saidAt < NoteEvery) return null;
        string note = $"This PC's sound: Windows marked {_unsaid} break{(_unsaid == 1 ? "" : "s")} in it ({Total} since listening started). " +
                      "Pictures arriving then may be missed or poor, though the waterfall looks fine.";
        _unsaid = 0;
        _saidAt = now;
        return note;
    }
}

public sealed class PcSoundClock
{
    /// <summary>How long with nothing before silence is added (a moment's pause in a busy computer is no gap).</summary>
    public const double IdleSeconds = 0.25;

    private readonly int _rate;
    private double _lastSound;     // when sound last came (seconds)
    private double _filledUntil;   // silence handed on up to here (seconds)

    public PcSoundClock(int sampleRate, double now = 0)
    {
        _rate = sampleRate;
        _lastSound = _filledUntil = now;
    }

    /// <summary>Sound came at <paramref name="now"/>.</summary>
    public void Heard(double now) => _lastSound = _filledUntil = now;

    /// <summary>Nothing waiting at <paramref name="now"/>: the samples of silence to hand on (0 until idle).</summary>
    public long SilenceNeeded(double now)
    {
        if (now - _lastSound < IdleSeconds || now <= _filledUntil) return 0;
        long samples = (long)Math.Round((now - _filledUntil) * _rate);
        _filledUntil += samples / (double)_rate;
        return samples;
    }
}
