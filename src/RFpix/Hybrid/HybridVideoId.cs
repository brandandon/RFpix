// HybridVideoId.cs - RF-Hybrid's Video ID: "RF-Hybrid" written on everyone's waterfall just before the picture
// (Dan, Dec 16, 2026), so anyone watching a waterfall (MMSSTV, EasyPal, an SDR) can see what the signal is. Only
// the mode: RFpix already reads the callsign and the speed from the picture itself, and only RFpix decodes it.
// It's the same waterfall text DRM and RF-FM+ send (Send/WaterfallText.cs), with the same 0.2 s gap before the
// picture. The Send tab's tick box turns it on (AppSettings.HybridVideoId, unticked to start with).

using RFpix.Send;

namespace RFpix.Hybrid;

public static class HybridVideoId
{
    /// <summary>The text written on the waterfall.</summary>
    public const string Text = "RF-Hybrid";

    /// <summary>The picture's sound with the Video ID before it.</summary>
    public static float[] Before(float[] picture) => WaterfallText.Around(picture, Text, null);

    /// <summary>How much time the Video ID adds: the text and the gap after it.</summary>
    public static TimeSpan Time => WaterfallText.Extra(Text, null);
}
