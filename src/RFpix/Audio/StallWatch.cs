// StallWatch.cs - notices when a sound output has stopped asking for sound.
//
// If the radio's sound device goes away while a picture is being sent on a Mac (its cable pulled, say), macOS just
// stops asking for the next part of the sound, and says nothing. Without this, RFpix went on saying "Transmitting"
// until Stop was clicked (found in the Dec 23, 2026 code review).

namespace RFpix.Audio;

public sealed class StallWatch(TimeSpan limit)
{
    private long _last = long.MinValue;
    private DateTime _since;

    /// <summary>Whether <paramref name="progress"/> (any count that goes up as the sound plays) hasn't changed for the limit.</summary>
    public bool Stalled(long progress, DateTime now)
    {
        if (progress != _last) { _last = progress; _since = now; return false; }
        return now - _since >= limit;
    }
}
