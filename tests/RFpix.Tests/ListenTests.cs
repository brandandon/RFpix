// ListenTests.cs - the Receive tab listens for the kind of picture picked on the Send tab (decided by Dan,
// Nov 23, 2026), so on a noisy repeater frequency noise can't pass for an analog picture while digital
// pictures are being sent (seen in his log that night: four analog "pictures" between RFpix FM pictures).

using RFpix.Send;
using RFpix.Settings;
using RFpix.Views;
using Xunit;

namespace RFpix.Tests;

public class ListenTests
{
    [Fact]
    public void Receive_listens_for_the_kind_picked_on_the_Send_tab()
    {
        Assert.Equal(ReceivePage.ListenFor.Drm, ReceivePage.Listening(new AppSettings()));
        Assert.Equal(ReceivePage.ListenFor.Analog, ReceivePage.Listening(new AppSettings { SendAnalog = true }));
        Assert.Equal(ReceivePage.ListenFor.Hybrid, ReceivePage.Listening(new AppSettings { SendHybrid = true }));
        // RF-FM+ (RFpix FM before 0.8.0): the send settings' FM speed, as kept since 0.7.1.
        Assert.Equal(ReceivePage.ListenFor.Fm, ReceivePage.Listening(new AppSettings { SendSettings = SendProfile.NetRepeater with { FmSpeed = 3 } }));
        Assert.Contains("DRM", ReceivePage.ListenText(ReceivePage.ListenFor.Drm));
        Assert.Contains("RF-FM+", ReceivePage.ListenText(ReceivePage.ListenFor.Fm));
        Assert.Contains("analog SSTV", ReceivePage.ListenText(ReceivePage.ListenFor.Analog));
    }

    [Fact]
    public void The_four_kinds_are_one_choice_kept_between_runs()
    {
        // The Send and Receive tabs share it (Dan, Dec 4, 2026): picking one sets what both show and listen for.
        var s = new AppSettings();
        Assert.Equal(PictureMode.Drm, s.Mode);
        s.SendSettings = SendProfile.NetRepeater;
        int told = 0;
        void Told() => told++;
        AppSettings.ModeChanged += Told;
        try
        {
            // (SetMode saves the settings file; this test's AppSettings is its own, so only Mode is checked.)
            SetModeWithoutSaving(s, PictureMode.Fm);
            Assert.Equal(PictureMode.Fm, s.Mode);
            Assert.Equal(3, s.SendSettings!.FmSpeed);                 // the RF-FM+ speed used last (3 to start with)
            Assert.True(s.SendSettings.RepairPercent >= 20);          // RF-FM+ always carries the fountain code
            s.SendSettings = s.SendSettings with { FmSpeed = 5 };
            SetModeWithoutSaving(s, PictureMode.Drm);
            Assert.Equal(PictureMode.Drm, s.Mode);
            Assert.Equal(0, s.SendSettings!.FmSpeed);
            SetModeWithoutSaving(s, PictureMode.Fm);
            Assert.Equal(5, s.SendSettings!.FmSpeed);                 // back at the speed it was on
            SetModeWithoutSaving(s, PictureMode.Hybrid);
            Assert.Equal(PictureMode.Hybrid, s.Mode);
            Assert.False(s.SendAnalog);
            SetModeWithoutSaving(s, PictureMode.Analog);
            Assert.Equal(PictureMode.Analog, s.Mode);
            Assert.False(s.SendHybrid);
            Assert.Equal(5, told);
        }
        finally { AppSettings.ModeChanged -= Told; }
    }

    private static void SetModeWithoutSaving(AppSettings s, PictureMode mode) => s.SetMode(mode, save: false);

    [Fact]
    public void The_Send_tab_offers_all_six_FM_speeds()
    {
        Assert.Equal(6, RFpix.FmSignal.FmSignalMode.Offered.Count);
        Assert.Equal("FM 6", RFpix.FmSignal.FmSignalMode.Offered[^1].ShortName);
    }
}
