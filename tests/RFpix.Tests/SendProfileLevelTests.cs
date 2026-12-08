// SendProfileLevelTests.cs - RF-FM+ profiles keep the Transmit level (0.9.0; decided by Dan, Dec 8, 2026): saved with
// Save as profile, set on the slider when the profile is picked; moving the slider keeps the profile picked, with a
// note under it while it isn't at the profile's level. Profiles saved before 0.9.0 have no level.

using System.Text.Json;
using RFpix.HamDrm;
using RFpix.Send;
using Xunit;

namespace RFpix.Tests;

public class SendProfileLevelTests
{
    private static SendProfile Fm(string name, double? level) =>
        new(name, HamDrmMode.B, HamDrmBandwidth.Wide, 16, HamDrmInterleave.Long, HamDrmProtection.High, 0, 120,
            TimeoutSeconds: 180, LeadInSeconds: 0.5, RepairPercent: 20, FmSpeed: 3, TransmitLevelDb: level);

    [Fact]
    public void The_saved_level_doesnt_count_when_matching_the_settings_to_a_profile()
    {
        // The settings on the screen carry no level, so a profile with one still matches them...
        Assert.True(Fm("Net FM", -24).SameAs(Fm("", null)));
        Assert.True(Fm("", null).SameAs(Fm("Net FM", -24)));
        // ...but any other difference still does.
        Assert.False(Fm("Net FM", -24).SameAs(Fm("", null) with { FmSpeed = 4 }));
    }

    [Fact]
    public void The_note_shows_the_profiles_level_only_while_the_slider_is_elsewhere()
    {
        var profile = Fm("Net FM", -24);
        Assert.Equal("Profile: −24 dB", SendProfile.LevelNote(profile, -20));
        Assert.Null(SendProfile.LevelNote(profile, -24));
        Assert.Null(SendProfile.LevelNote(profile, -24.3));   // the slider moves in whole dB
        Assert.Null(SendProfile.LevelNote(Fm("Old FM", null), -20));   // saved before 0.9.0: no level
        Assert.Null(SendProfile.LevelNote(null, -20));                  // no profile picked
        Assert.Equal("Profile: 0 dB", SendProfile.LevelNote(Fm("Loud", 0), -6));
    }

    [Fact]
    public void Profiles_saved_before_the_level_load_without_one_and_new_ones_keep_it()
    {
        // A profile as 0.8.x saved it: no TransmitLevelDb at all.
        string old = JsonSerializer.Serialize(Fm("Old FM", null)).Replace(",\"TransmitLevelDb\":null", "");
        Assert.DoesNotContain("TransmitLevelDb", old);
        Assert.Null(JsonSerializer.Deserialize<SendProfile>(old)!.TransmitLevelDb);

        var kept = JsonSerializer.Deserialize<SendProfile>(JsonSerializer.Serialize(Fm("Net FM", -24)))!;
        Assert.Equal(-24, kept.TransmitLevelDb);
        Assert.Equal(Fm("Net FM", -24), kept);
    }

    [Fact]
    public void The_net_repeater_profile_for_DRM_keeps_no_level()
    {
        Assert.Null(SendProfile.NetRepeater.TransmitLevelDb);
    }
}
