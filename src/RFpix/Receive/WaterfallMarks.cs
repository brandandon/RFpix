// WaterfallMarks.cs - which marks the Receive tab's waterfall shows: one set for each kind of picture
// (decided by Dan, Dec 4, 2026; before 0.8.0 there were two, analog's and HamDRM's, the latter shown for every
// digital signal though only HamDRM has those tones):
//   - Analog SSTV: S, B, V, W (sync, black, VIS leader, white), as MMSSTV shows them;
//   - DRM: HamDRM's three steady pilot tones (725, 1475, 1850 Hz);
//   - RF-FM+: its band's edges (about 305 and 2977 Hz): it's an even block with no tone standing out;
//   - RF-Hybrid: its three steady pilot tones (328, 1500 and 2672 Hz): the band's edges and its middle.
// On SSB, a signal off its marks shows the two stations are off frequency.
//
//   - When RFpix starts, they match the kind picked (Send or Receive tab).
//   - When a transmission of another kind starts arriving (a recording played in, say), they switch to its marks.
//   - They stay on the last kind received, after it ends, until another kind arrives or the choice is changed.
//     Changing it puts them back to match it.

using RFpix.Settings;

namespace RFpix.Receive;

public sealed class WaterfallMarks
{
    /// <summary>RF-FM+'s band edges: its lowest and highest tones (FmSignalLayout: 305 and 2977 Hz).</summary>
    public static readonly double[] FmEdges =
    {
        RFpix.FmSignal.FmSignalLayout.FirstCarrier * (double)RFpix.FmSignal.FmSignalLayout.Rate / RFpix.FmSignal.FmSignalLayout.FftSize,
        RFpix.FmSignal.FmSignalLayout.LastCarrier * (double)RFpix.FmSignal.FmSignalLayout.Rate / RFpix.FmSignal.FmSignalLayout.FftSize,
    };

    /// <summary>RF-Hybrid's three steady pilot tones: its lowest and highest tones and one in the middle
    /// (HybridPicture, the speeds' shape: 328, 1500 and 2672 Hz).</summary>
    public static readonly double[] HybridPilots = new[]
    {
        RFpix.Hybrid.HybridShape.Normal.FirstCarrier, RFpix.Hybrid.HybridShape.Normal.MidPilot, RFpix.Hybrid.HybridShape.Normal.LastCarrier,
    }.Select(k => k * (double)RFpix.Hybrid.HybridPicture.Rate / RFpix.Hybrid.HybridShape.Normal.FftSize).ToArray();

    private PictureMode _picked;

    /// <summary>Starts matching the kind picked.</summary>
    public WaterfallMarks(PictureMode picked) => _picked = Marks = picked;

    /// <summary>The kind whose marks show.</summary>
    public PictureMode Marks { get; private set; }

    /// <summary>Called whenever the screen is brought up to date: the kind picked, and the kind arriving now
    /// (null: nothing). Returns <see cref="Marks"/>.</summary>
    public PictureMode Update(PictureMode picked, PictureMode? arriving)
    {
        if (picked != _picked)
        {
            _picked = picked;
            Marks = picked;
        }
        if (arriving is { } kind) Marks = kind;
        return Marks;
    }
}
