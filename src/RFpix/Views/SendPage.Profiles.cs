// SendPage.Profiles.cs - part of SendPage (SendPage.axaml.cs): the DRM (HamDRM) and RF-FM+ send settings and saved
// profiles (each profile is for one of the two: the list shows those for the kind picked).

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using RFpix.Analog;
using RFpix.Audio;
using RFpix.Gallery;
using RFpix.HamDrm;
using RFpix.Imaging;
using RFpix.Radio;
using RFpix.Send;
using RFpix.Settings;
using RFpix.Templates;

namespace RFpix.Views;

public partial class SendPage
{
    // ---- the send settings and profiles ----

    /// <summary>The send settings the drop-downs show, as a profile (named after the chosen one, if any).</summary>
    private SendProfile CurrentSettings() => new(
        (ProfileBox.SelectedItem as string) ?? "",
        Modes[Math.Max(0, ModeBox.SelectedIndex)],
        Bandwidths[Math.Max(0, BandwidthBox.SelectedIndex)],
        Qams[Math.Max(0, QamBox.SelectedIndex)],
        Interleaves[Math.Max(0, InterleaveBox.SelectedIndex)],
        Protections[Math.Max(0, ProtectionBox.SelectedIndex)],
        ReedSolomonBox.SelectedIndex is >= 1 and <= 4 ? ReedSolomonBox.SelectedIndex : 0,
        TargetTimes[Math.Max(0, TargetBox.SelectedIndex)],
        Timeouts[Math.Max(0, TimeoutBox.SelectedIndex)],
        LeadIns[Math.Max(0, LeadInBox.SelectedIndex)],
        FountainPercentAt(ReedSolomonBox.SelectedIndex),
        _fm ? Math.Max(0, SpeedBox.SelectedIndex) + 1 : 0);

    /// <summary>Whether the repeater time-out and lead-in apply (and show): always with RF-FM+ (made for FM repeaters), with
    /// DRM and analog SSTV only when Settings > Operator says so, never with RF-Hybrid (Dan, Dec 5, 2026).</summary>
    private bool RepeaterShown => _fm || !_hybrid && AppSettings.Current.ShowRepeater;

    /// <summary>The settings a picture goes out with: <see cref="CurrentSettings"/>, but with no time-out and the usual
    /// lead-in when the repeater settings don't apply (their boxes keep their values, for when they're shown again).</summary>
    private SendProfile SendingSettings() => RepeaterShown ? CurrentSettings()
        : CurrentSettings() with { TimeoutSeconds = 0, LeadInSeconds = Transmission.LeadIn.TotalSeconds };

    // RF-FM+'s speeds.
    private const int DefaultFmSpeed = 3;

    private static IEnumerable<string> SpeedChoices() =>
        RFpix.FmSignal.FmSignalMode.Offered.Select(m => $"{m.ShortName}  ·  {m.BitsPerSecond / 1000:0.0} kbit/s");

    /// <summary>Shows the boxes for DRM (HamDRM's settings) or RF-FM+ (its speed). RF-FM+ always carries the
    /// fountain code, so Reed-Solomon or none becomes fountain 20%.</summary>
    private void ShowSignalChoice()
    {
        bool fm = _fm;
        if (_analog) { FmHint.IsVisible = false; return; }   // analog SSTV and RF-Hybrid: none of these show (ShowSendAs)
        SpeedPanel.IsVisible = FmHint.IsVisible = fm;
        ModePanel.IsVisible = BandwidthPanel.IsVisible = QamPanel.IsVisible = InterleavePanel.IsVisible = ProtectionPanel.IsVisible = !fm;
        if (fm && ReedSolomonBox.SelectedIndex < FirstFountain)
        {
            bool was = _updating;
            _updating = true;
            ReedSolomonBox.SelectedIndex = FirstFountain;
            _updating = was;
        }
    }

    // The repair-data choices: None, RS1-RS4, then RFpix's repair code (the fountain code) at
    // each of its sizes, which only RFpix stations can read.
    private const int FirstFountain = 5;
    private static int FountainPercentAt(int index)
    {
        int f = index - FirstFountain;
        return f >= 0 && f < SendProfile.FountainChoices.Count ? SendProfile.FountainChoices[f] : 0;
    }

    private static IEnumerable<string> RepairChoices() =>
        new[] { "None", "RS1", "RS2", "RS3", "RS4" }.Concat(SendProfile.FountainChoices.Select(p => $"Fountain {p}%"));

    private void ShowSendSettings(SendProfile p)
    {
        int speed = p.FmSpeed > 0 ? p.FmSpeed : AppSettings.Current.FmSpeedChosen > 0 ? AppSettings.Current.FmSpeedChosen : DefaultFmSpeed;
        SpeedBox.SelectedIndex = Math.Clamp(speed - 1, 0, RFpix.FmSignal.FmSignalMode.Offered.Count - 1);
        ModeBox.SelectedIndex = Array.IndexOf(Modes, p.Mode);
        BandwidthBox.SelectedIndex = Array.IndexOf(Bandwidths, p.Bandwidth);
        QamBox.SelectedIndex = Math.Max(0, Array.IndexOf(Qams, p.Qam));
        InterleaveBox.SelectedIndex = Array.IndexOf(Interleaves, p.Interleave);
        ProtectionBox.SelectedIndex = Array.IndexOf(Protections, p.Protection);
        ReedSolomonBox.SelectedIndex = p.RepairPercent > 0 ? FirstFountain + SendProfile.NearestFountainChoice(p.RepairPercent)
                                                           : Math.Clamp(p.ReedSolomon, 0, 4);
        int target = Array.IndexOf(TargetTimes, p.TargetSeconds);
        TargetBox.SelectedIndex = target >= 0 ? target : Array.IndexOf(TargetTimes, 120);
        int timeout = Array.IndexOf(Timeouts, p.TimeoutSeconds);
        TimeoutBox.SelectedIndex = timeout >= 0 ? timeout : 0;
        int lead = Array.FindIndex(LeadIns, l => Math.Abs(l - p.LeadInSeconds) < 0.01);
        LeadInBox.SelectedIndex = lead >= 0 ? lead : 0;
        ShowSignalChoice();
    }

    /// <summary>Keeps the transmit time within the repeater's time-out (the longer choices can't be picked).</summary>
    private bool KeepTargetInsideTimeout()
    {
        int timeout = RepeaterShown ? Timeouts[Math.Max(0, TimeoutBox.SelectedIndex)] : 0;
        int target = TargetTimes[Math.Max(0, TargetBox.SelectedIndex)];
        if (timeout <= 0 || target <= timeout) return false;
        int best = Array.FindLastIndex(TargetTimes, t => t <= timeout);
        bool was = _updating;
        _updating = true;
        TargetBox.SelectedIndex = Math.Max(0, best);
        _updating = was;
        return true;
    }

    /// <summary>The waterfall text's time (before and after the picture), from Settings > Operator.</summary>
    private static TimeSpan TextTime =>
        WaterfallText.Extra(AppSettings.Current.WaterfallTextBefore, AppSettings.Current.WaterfallTextAfter);

    /// <summary>The profiles for the kind picked: DRM's (HamDRM settings) or RF-FM+'s (an FM speed).</summary>
    private IEnumerable<SendProfile> AllProfiles =>
        SendProfile.BuiltIn.Concat(AppSettings.Current.SendProfiles).Where(p => p.FmSpeed > 0 == _fm);

    /// <summary>Lists the profiles, and picks the one the drop-downs match (if any).</summary>
    private void FillProfiles()
    {
        bool was = _updating;
        _updating = true;
        ProfileBox.ItemsSource = AllProfiles.Select(p => p.Name).ToList();
        var current = CurrentSettings();
        string? wanted = AppSettings.Current.SendSettings?.Name;
        var match = AllProfiles.FirstOrDefault(p => p.Name == wanted && p.SameAs(current))
                    ?? AllProfiles.FirstOrDefault(p => p.SameAs(current));
        ProfileBox.SelectedItem = match?.Name;
        DeleteProfileButton.IsEnabled = match is not null && !SendProfile.BuiltIn.Contains(match);
        _updating = was;
        ShowProfileLevel();
    }

    /// <summary>The profile picked in the Profile list (for the kind picked), if any.</summary>
    private SendProfile? ChosenProfile => AllProfiles.FirstOrDefault(p => p.Name == ProfileBox.SelectedItem as string);

    /// <summary>RF-FM+ (0.9.0): the note under the Transmit level slider while it isn't at the chosen profile's saved level.</summary>
    private void ShowProfileLevel()
    {
        if (ProfileLevelNote is null) return;   // still being built
        string? note = _fm && !_analog ? SendProfile.LevelNote(ChosenProfile, LevelSlider.Value) : null;
        ProfileLevelNote.Text = note ?? "";
        ProfileLevelNote.IsVisible = note is not null;
    }

    private void OnProfileChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_updating) return;
        var profile = AllProfiles.FirstOrDefault(p => p.Name == ProfileBox.SelectedItem as string);
        DeleteProfileButton.IsEnabled = profile is not null && !SendProfile.BuiltIn.Contains(profile);
        if (profile is null) return;
        _updating = true;
        ShowSendSettings(profile);
        _updating = false;
        SaveSendSettings();
        // An RF-FM+ profile with a saved level puts the slider there (saved and shared, as when it's moved by hand).
        if (_fm && profile.TransmitLevelDb is { } level)
            LevelSlider.Value = Math.Clamp(Math.Round(level), LevelSlider.Minimum, 0);
        ShowProfileLevel();
        Refit(auto: true);
    }

    private void OnSendSettingChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_updating) return;
        bool repairWas = ReedSolomonBox.SelectedIndex >= FirstFountain;
        ShowSignalChoice();
        if (_fm && sender == ReedSolomonBox && !repairWas)
            ShowStatus("RF-FM+ always carries the fountain code: pick 20, 50 or 75%.", problem: false);
        if (KeepTargetInsideTimeout())
            ShowStatus("The transmit time can't be longer than the repeater's time-out.", problem: false);
        FillProfiles();   // the chosen profile no longer matches, perhaps (or another now does)
        SaveSendSettings();
        Refit(auto: true);
    }

    private void SaveSendSettings()
    {
        AppSettings.Current.SendSettings = CurrentSettings();
        if (_fm) AppSettings.Current.FmSpeedChosen = Math.Max(0, SpeedBox.SelectedIndex) + 1;
        AppSettings.Current.Save();
    }

    private void OnSaveProfileClick(object? sender, RoutedEventArgs e)
    {
        string name = (ProfileNameBox.Text ?? "").Trim();
        if (name.Length == 0) { ProfileNameProblem.Text = "Type a name first."; return; }
        if (SendProfile.BuiltIn.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            ProfileNameProblem.Text = "That name comes with RFpix: pick another.";
            return;
        }
        var saved = AppSettings.Current.SendProfiles;
        saved.RemoveAll(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));   // saving again replaces it
        // RF-FM+ profiles keep the Transmit level too (0.9.0); DRM profiles don't.
        var profile = CurrentSettings() with { Name = name, TransmitLevelDb = _fm ? LevelSlider.Value : null };
        saved.Add(profile);
        AppSettings.Current.SendSettings = profile;
        AppSettings.Current.Save();
        FillProfiles();
        ProfileNameProblem.Text = "";
        ProfileNameBox.Text = "";
        SaveProfileButton.Flyout?.Hide();
        ShowStatus($"Saved the profile \"{name}\"" + (_fm ? $", with the Transmit level at {SendSupport.LevelLabel(LevelSlider.Value)}." : "."), problem: false);
    }

    /// <summary>After a level check's Use this level: keeps the new level in the chosen RF-FM+ profile.</summary>
    private void OnSaveLevelToProfileClick(object? sender, RoutedEventArgs e)
    {
        SaveLevelToProfileButton.IsVisible = false;
        if (!_fm || ChosenProfile is not { } chosen || SendProfile.BuiltIn.Contains(chosen)) return;
        var saved = AppSettings.Current.SendProfiles;
        int at = saved.FindIndex(p => p.Name == chosen.Name);
        if (at < 0) return;
        saved[at] = chosen with { TransmitLevelDb = LevelSlider.Value };
        AppSettings.Current.Save();
        ShowProfileLevel();
        ShowStatus($"Saved the Transmit level {SendSupport.LevelLabel(LevelSlider.Value)} to the profile \"{chosen.Name}\".", problem: false);
    }

    private void OnDeleteProfileClick(object? sender, RoutedEventArgs e)
    {
        if (ProfileBox.SelectedItem is not string name) return;
        if (AppSettings.Current.SendProfiles.RemoveAll(p => p.Name == name) == 0) return;
        AppSettings.Current.SendSettings = CurrentSettings() with { Name = "" };
        AppSettings.Current.Save();
        FillProfiles();
        ShowStatus($"Deleted the profile \"{name}\". The settings it had are still in use.", problem: false);
    }
}
