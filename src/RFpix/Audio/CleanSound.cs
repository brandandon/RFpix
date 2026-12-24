// CleanSound.cs - takes out samples that can't be sound.
//
// A sound device or a sound file (32-bit "float" samples) can hold a sample that isn't a number, or is absurdly
// large. The receivers keep running averages of the sound, and one such sample stays in them for good: the RF-FM+
// receiver then heard nothing more until RFpix was restarted (found in the Dec 23, 2026 code review). So they're
// made silence before anything hears them.

namespace RFpix.Audio;

public static class CleanSound
{
    /// <summary>Full scale is 1. Anything past this isn't sound (100 is 40 dB over full scale).</summary>
    public const float Largest = 100;

    /// <summary>Makes every impossible sample silence; returns how many there were.</summary>
    public static int Clean(float[] samples, int count)
    {
        int bad = 0;
        for (int i = 0; i < count; i++)
        {
            if (Math.Abs(samples[i]) <= Largest) continue;   // (false for "not a number")
            samples[i] = 0;
            bad++;
        }
        return bad;
    }
}
