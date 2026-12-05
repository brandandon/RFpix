// WaterfallMarksTests.cs - the Receive tab's waterfall marks: one set for each kind of picture (Dan, Dec 4, 2026),
// following the kind being received, and going back to the kind picked when that's changed.

using RFpix.Receive;
using RFpix.Settings;
using Xunit;

namespace RFpix.Tests;

public class WaterfallMarksTests
{
    [Fact]
    public void They_start_by_matching_the_kind_picked()
    {
        foreach (var kind in Enum.GetValues<PictureMode>())
        {
            Assert.Equal(kind, new WaterfallMarks(kind).Marks);
            Assert.Equal(kind, new WaterfallMarks(kind).Update(kind, arriving: null));   // nothing arriving: still as picked
        }
    }

    [Fact]
    public void They_switch_when_another_kind_arrives_and_stay_after_it_ends()
    {
        var marks = new WaterfallMarks(PictureMode.Analog);
        Assert.Equal(PictureMode.Drm, marks.Update(PictureMode.Analog, PictureMode.Drm));   // a HamDRM transmission arrives
        Assert.Equal(PictureMode.Drm, marks.Update(PictureMode.Analog, null));              // it ends: still HamDRM's marks
        Assert.Equal(PictureMode.Hybrid, marks.Update(PictureMode.Analog, PictureMode.Hybrid));
        Assert.Equal(PictureMode.Hybrid, marks.Update(PictureMode.Analog, null));
        Assert.Equal(PictureMode.Analog, marks.Update(PictureMode.Analog, PictureMode.Analog));
        Assert.Equal(PictureMode.Analog, marks.Update(PictureMode.Analog, null));
    }

    [Fact]
    public void Changing_the_choice_puts_them_back_to_match_it()
    {
        var marks = new WaterfallMarks(PictureMode.Drm);
        Assert.Equal(PictureMode.Analog, marks.Update(PictureMode.Drm, PictureMode.Analog));
        Assert.Equal(PictureMode.Analog, marks.Update(PictureMode.Drm, null));    // the analog picture ended: stays analog
        Assert.Equal(PictureMode.Fm, marks.Update(PictureMode.Fm, null));         // RF-FM+ picked: its marks
        Assert.Equal(PictureMode.Drm, marks.Update(PictureMode.Drm, null));       // and back to DRM: HamDRM's marks
        // While a picture is arriving, its own marks show, whatever is picked.
        Assert.Equal(PictureMode.Fm, marks.Update(PictureMode.Hybrid, PictureMode.Fm));
        Assert.Equal(PictureMode.Fm, marks.Update(PictureMode.Hybrid, null));     // choice unchanged since: stays
    }

    [Fact]
    public void Each_kind_marks_where_its_own_signal_is()
    {
        // DRM: HamDRM's three steady pilots. RF-FM+: its band's edges. RF-Hybrid: its three steady pilots.
        Assert.Equal(new double[] { 725, 1475, 1850 }, RFpix.HamDrm.FrequencyLock.PilotFrequencies);
        Assert.Equal(304.7, WaterfallMarks.FmEdges[0], 1);
        Assert.Equal(2976.6, WaterfallMarks.FmEdges[1], 1);
        Assert.Equal(new[] { 328.1, 1500.0, 2671.9 }, WaterfallMarks.HybridPilots.Select(f => Math.Round(f, 1)));
        // ...and they're the tones RF-Hybrid really sends steadily (HybridPicture's steady pilots).
        foreach (double hz in WaterfallMarks.HybridPilots)
            Assert.True(RFpix.Hybrid.HybridPicture.IsSteadyPilot((int)Math.Round(hz / (48000.0 / 1024))));
    }
}
