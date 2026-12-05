// SettingsFileTests.cs - the settings file is written safely: a new file takes the old one's place
// in one step, the old one kept as .bak; a damaged file falls back to the last good copy.

using RFpix.Settings;
using Xunit;

namespace RFpix.Tests;

public sealed class SettingsFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "rfpix-settings-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_folder, "settings.json");

    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    private static string Json(string call) =>
        System.Text.Json.JsonSerializer.Serialize(new AppSettings { Callsign = call });

    [Fact]
    public void Each_save_replaces_the_file_and_keeps_the_last_one_as_a_backup()
    {
        AppSettings.WriteFile(FilePath, Json("N0AAA"));
        Assert.False(File.Exists(FilePath + ".bak"));   // nothing to keep the first time
        AppSettings.WriteFile(FilePath, Json("N0BBB"));
        Assert.Equal("N0BBB", AppSettings.ReadFile(FilePath).Settings!.Callsign);
        Assert.Contains("N0AAA", File.ReadAllText(FilePath + ".bak"));
        // No half-written files left behind.
        Assert.Empty(Directory.GetFiles(_folder, "*.tmp"));
    }

    [Fact]
    public void A_damaged_file_falls_back_to_the_last_good_copy()
    {
        AppSettings.WriteFile(FilePath, Json("N0AAA"));
        AppSettings.WriteFile(FilePath, Json("N0BBB"));
        File.WriteAllText(FilePath, "{ \"Callsign\": \"N0BB");   // cut short, as a power cut might
        var (settings, problem) = AppSettings.ReadFile(FilePath);
        Assert.Equal("N0AAA", settings!.Callsign);
        Assert.Contains("last good copy", problem);
    }

    [Fact]
    public void No_file_yet_is_not_a_problem_but_two_damaged_ones_are()
    {
        var (none, noProblem) = AppSettings.ReadFile(FilePath);
        Assert.Null(none);
        Assert.Null(noProblem);
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, "not json");
        File.WriteAllText(FilePath + ".bak", "");
        var (damaged, problem) = AppSettings.ReadFile(FilePath);
        Assert.Null(damaged);
        Assert.Contains("usual settings", problem);
    }

    // ---- the repeater tick box on Settings > Operator (Dan, Dec 5, 2026) ----

    [Theory]
    // A file from before the tick box: ticked if the send settings use a time-out or a longer lead-in (they applied to DRM and
    // analog then), so a station sending DRM through a repeater loses nothing.
    [InlineData("{ \"Callsign\": \"N0CALL\" }", true)]   // no send settings yet: the built-in Net repeater (70 cm), 3:00 time-out
    [InlineData("{ \"SendSettings\": { \"Name\": \"\", \"Mode\": 1, \"Bandwidth\": 1, \"Qam\": 16, \"TimeoutSeconds\": 180, \"LeadInSeconds\": 0.3 } }", true)]
    [InlineData("{ \"SendSettings\": { \"Name\": \"\", \"Mode\": 1, \"Bandwidth\": 1, \"Qam\": 16, \"TimeoutSeconds\": 0, \"LeadInSeconds\": 1.0 } }", true)]
    [InlineData("{ \"SendSettings\": { \"Name\": \"\", \"Mode\": 1, \"Bandwidth\": 1, \"Qam\": 16, \"TimeoutSeconds\": 0, \"LeadInSeconds\": 0.3 } }", false)]
    // Already chosen: kept as it is.
    [InlineData("{ \"ShowRepeaterSettings\": false, \"SendSettings\": { \"Name\": \"\", \"Mode\": 1, \"Bandwidth\": 1, \"Qam\": 16, \"TimeoutSeconds\": 180 } }", false)]
    [InlineData("{ \"ShowRepeaterSettings\": true }", true)]
    public void The_repeater_tick_box_starts_from_what_the_station_already_uses(string json, bool shown)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, json);
        var settings = AppSettings.ReadFile(FilePath).Settings!;
        settings.SettleShowRepeater();   // (as AppSettings.Load does)
        Assert.Equal(shown, settings.ShowRepeater);
        Assert.Contains($"\"ShowRepeaterSettings\": {(shown ? "true" : "false")}",
                        System.Text.Json.JsonSerializer.Serialize(settings, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    }

    [Fact]
    public void A_new_installation_starts_with_the_repeater_settings_hidden_for_DRM_and_analog()
    {
        Assert.False(new AppSettings().ShowRepeater);
    }
}
