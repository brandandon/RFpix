// AppSettings.cs - remembers your choices between runs.
//
// Settings are saved as a small text file (JSON) at
//   C:\Users\<you>\AppData\Roaming\RFpix\settings.json
// (on the Mac, ~/Library/Application Support/RFpix/settings.json)
// If the file is missing or damaged, RFpix just starts with the defaults.

using System.Text.Json;
using System.Text.Json.Serialization;
using RFpix.Imaging;
using RFpix.Radio;
using RFpix.Send;

namespace RFpix.Settings;

public sealed class AppSettings
{
    /// <summary>Permanent Windows ID of the radio's recording device.</summary>
    public string? InputDeviceId { get; set; }

    /// <summary>"System" (follow Windows), "Light" or "Dark".</summary>
    public string Theme { get; set; } = "System";

    /// <summary>Folder the "Play recording…" button opened last time.</summary>
    public string? LastRecordingFolder { get; set; }

    /// <summary>Where received files are saved, if set before there was a pictures folder
    /// (otherwise null: the pictures folder's Received).</summary>
    public string? ReceivedFolder { get; set; }

    /// <summary>The pictures folder, holding Received and Sent (Gallery page, Change folder…).
    /// Null means the first one, Documents\RFpix.</summary>
    public string? PicturesFolder { get; set; }

    /// <summary>Permanent Windows ID of the radio's playback device (Send page).</summary>
    public string? OutputDeviceId { get; set; }

    /// <summary>Transmit level in dB below QSSTV's level (Send page): 0 is QSSTV's, -20 is a tenth of it.</summary>
    public double TransmitLevelDb { get; set; } = -20;

    /// <summary>The operator's callsign, sent with every transmission (Settings, Operator tab).</summary>
    public string? Callsign { get; set; }

    /// <summary>The operator's Maidenhead grid square, 4 or 6 characters (Settings, Operator tab; %qth in templates).</summary>
    public string? GridSquare { get; set; }

    // ---- the Send tab ----

    /// <summary>The send settings in use (Send tab), whether or not they're a saved profile.</summary>
    public SendProfile? SendSettings { get; set; }

    /// <summary>Profiles the operator has saved (the built-in ones aren't stored).</summary>
    public List<SendProfile> SendProfiles { get; set; } = new();

    /// <summary>The picture format sent: JPEG 2000 unless changed.</summary>
    public PictureFormat SendFormat { get; set; } = PictureFormat.Jpeg2000;

    /// <summary>Folder the "Open picture…" button opened last time.</summary>
    public string? LastPictureFolder { get; set; }

    /// <summary>Waterfall text sent before and after each picture (Settings, Operator tab); empty for none.</summary>
    public string WaterfallTextBefore { get; set; } = "";
    public string WaterfallTextAfter { get; set; } = "";

    /// <summary>The Send tab: analog SSTV (instead of HamDRM), its mode, and whether the whole
    /// picture is fitted in (black bars) rather than filling the frame.</summary>
    public bool SendAnalog { get; set; }
    public RFpix.Analog.SstvMode AnalogMode { get; set; } = RFpix.Analog.SstvMode.Martin1;
    public bool AnalogWhole { get; set; }
    /// <summary>Analog SSTV: send your callsign in CW after the picture (and its FSK ID), half a second later.</summary>
    public bool AnalogCw { get; set; }
    /// <summary>Digital (HamDRM or RFpix FM), Send tab pictures only: send your callsign in CW after the
    /// picture (and its waterfall text), half a second later. Its own setting, unticked to start with.</summary>
    public bool DigitalCw { get; set; }
    /// <summary>The Beta Testing page (0.9.0, Dan, Dec 8, 2026): send your callsign in CW after each test (every mode),
    /// half a second after it, as the Send tab's CW boxes do. Its own setting, unticked to start with.</summary>
    public bool TestCw { get; set; }
    /// <summary>The Send tab: RF-Hybrid, RFpix's HF picture mode (instead of Digital or Analog SSTV), its speed
    /// (HybridMode.Id), and whether to send the callsign in CW after the picture: its own setting, ticked to
    /// start with (a new mode on HF). The picture is fitted as for analog (AnalogWhole).</summary>
    public bool SendHybrid { get; set; }
    public int HybridSpeed { get; set; } = 2;
    public bool HybridCw { get; set; } = true;
    /// <summary>RF-Hybrid's Video ID: "RF-Hybrid" written on the waterfall before the picture (HybridVideoId; Dan,
    /// Dec 16, 2026). Unticked to start with.</summary>
    public bool HybridVideoId { get; set; }
    /// <summary>The This PC's sound choices shown in Settings' Receive list (Dan, Dec 19, 2026). Unticked to start with,
    /// so the list holds only sound inputs; shown anyway while one is the input picked.</summary>
    public bool ShowPcSound { get; set; }
    /// <summary>The part of the manual the Help page showed last (its link name, "20-troubleshooting"): it opens there
    /// next time (Dan, Dec 20, 2026). Null: the Quick start.</summary>
    public string? HelpSection { get; set; }
    /// <summary>The Help page has opened on the Quick start once (Dec 26, 2026).</summary>
    public bool HelpQuickStartShown { get; set; }

    /// <summary>How large the Help page shows the manual, in percent (Help/HelpTextSize.cs).</summary>
    public int HelpTextPercent { get; set; } = 100;
    /// <summary>The network output's address (Dec 23, 2026): a remote radio's WebSocket for transmit sound, e.g.
    /// wss://shack.example.ts.net/api/txaudio.</summary>
    public string? NetworkAudioAddress { get; set; }
    /// <summary>The network output's password, kept protected as the FTP one is (Upload/Secrets.cs).</summary>
    public string? NetworkAudioProtectedPassword { get; set; }
    /// <summary>The last sound input picked that isn't This PC's sound: gone back to when Show this PC's sound is
    /// unticked (Dan, Dec 19, 2026).</summary>
    public string? RadioInputDeviceId { get; set; }

    /// <summary>The kind of picture the Send and Receive tabs are set to (one choice, shown on both tabs): kept in
    /// SendAnalog, SendHybrid and the send settings' FM speed (0 for DRM), as before the four choices.</summary>
    [JsonIgnore]
    public PictureMode Mode => SendHybrid ? PictureMode.Hybrid : SendAnalog ? PictureMode.Analog
                             : (SendSettings?.FmSpeed ?? 0) > 0 ? PictureMode.Fm : PictureMode.Drm;

    /// <summary>Settings > Operator: show the repeater time-out and lead-in for DRM and Analog SSTV too (Dan, Dec 5, 2026).
    /// RF-FM+ always shows them (it's made for FM repeaters); RF-Hybrid never (it's for HF). Unticked, DRM and analog
    /// pictures go out with no time-out and the usual 0.3 s lead-in (the shortest choice). Missing (null) in a settings
    /// file from before: worked out when it's read (<see cref="SettleShowRepeater"/>), so nothing changes for a station
    /// already using a time-out or a longer lead-in. A new installation starts with it unticked.</summary>
    public bool? ShowRepeaterSettings { get; set; }

    /// <summary><see cref="ShowRepeaterSettings"/>, unticked if not set.</summary>
    [JsonIgnore]
    public bool ShowRepeater => ShowRepeaterSettings ?? false;

    /// <summary>For a settings file from before the tick box: ticked if the send settings use a repeater time-out or a
    /// lead-in longer than the usual 0.3 s (they applied to DRM and analog too then).</summary>
    internal void SettleShowRepeater()
    {
        if (ShowRepeaterSettings is not null) return;
        var p = SendSettings ?? SendProfile.NetRepeater;
        ShowRepeaterSettings = p.TimeoutSeconds > 0 || p.LeadInSeconds > Transmission.LeadIn.TotalSeconds + 0.01;
    }

    /// <summary>Sets <see cref="ShowRepeaterSettings"/>, saves, and tells the Send tab.</summary>
    public void SetShowRepeater(bool show)
    {
        if (ShowRepeaterSettings == show) return;
        ShowRepeaterSettings = show;
        Save();
        ShowRepeaterChanged?.Invoke();
    }

    /// <summary>Raised when the Settings > Operator repeater tick box changes.</summary>
    public static event Action? ShowRepeaterChanged;

    /// <summary>The RF-FM+ speed last used (1 to 6), for when RF-FM+ is picked again after DRM.</summary>
    public int FmSpeedChosen { get; set; } = 3;

    /// <summary>Sets the kind of picture (from either tab), saves, and tells both tabs (ModeChanged).</summary>
    public void SetMode(PictureMode mode, bool save = true)
    {
        if (mode == Mode) return;
        SendAnalog = mode == PictureMode.Analog;
        SendHybrid = mode == PictureMode.Hybrid;
        if (mode is PictureMode.Drm or PictureMode.Fm)
        {
            var p = SendSettings ?? SendProfile.NetRepeater;
            if (mode == PictureMode.Fm)
                p = p with
                {
                    FmSpeed = Math.Clamp(FmSpeedChosen, 1, RFpix.FmSignal.FmSignalMode.Offered.Count),
                    RepairPercent = p.RepairPercent > 0 ? p.RepairPercent : SendProfile.FountainChoices[0],
                };
            else
            {
                if (p.FmSpeed > 0) FmSpeedChosen = p.FmSpeed;
                p = p with { FmSpeed = 0 };
            }
            SendSettings = p with { Name = "" };   // a profile is for one kind: it no longer matches
        }
        if (save) Save();
        ModeChanged?.Invoke();
    }

    /// <summary>Raised (on the screen's thread) when the kind of picture is changed on the Send or Receive tab,
    /// so both show it.</summary>
    public static event Action? ModeChanged;

    /// <summary>When RFpix starts, ask GitHub whether there's a newer version.</summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>The overlay template in use on the Send tab (null: none), and its fill-in boxes.</summary>
    public string? TemplateName { get; set; }

    /// <summary>The templates' order in the Template window, by name (0.9.0; the first five shown are the Send tab's
    /// favourites). Templates not in it follow in RFpix's order. See Templates/TemplateArrangement.</summary>
    public List<string> TemplateOrder { get; set; } = new();
    /// <summary>Templates hidden from the Template window and the favourites (0.9.0), by name.</summary>
    public List<string> HiddenTemplates { get; set; } = new();
    /// <summary>Your short labels for RFpix's built-in templates (which can't be changed), by name (0.9.0).</summary>
    public Dictionary<string, string> TemplateLabels { get; set; } = new();
    /// <summary>What's typed in a template's text boxes on the Send tab, by template name and item number (0.9.0).</summary>
    public Dictionary<string, string> TemplateTexts { get; set; } = new();
    public string TemplateTo { get; set; } = "";
    public string TemplateToName { get; set; } = "";
    public string TemplateRst { get; set; } = "595";
    /// <summary>The Listening on box (a template's %qsy, e.g. the Split template), since 0.8.2.</summary>
    public string TemplateQsy { get; set; } = "";
    /// <summary>The Send tab's Frequency box (MHz, for %freq and %band; 0.9.0): filled in from the radio when it can be read.</summary>
    public string TemplateFreq { get; set; } = "";
    /// <summary>The QSL card the Send tab's QSL choice sends (0.9.0; QslCards). Null: the first one.</summary>
    public string? QslCard { get; set; }

    // ---- the contact (Dec 12, 2026; Logbook/Contact): the Send tab's QSL details and Log QSO, kept in step. Its call,
    // name and RST sent are TemplateTo, TemplateToName and TemplateRst above. ----
    public string ContactRstReceived { get; set; } = "";
    public string ContactGrid { get; set; } = "";
    public string ContactComment { get; set; } = "";
    /// <summary>When the contact started (UTC): the first picture to or from its call. Null: not yet.</summary>
    public DateTime? ContactStartUtc { get; set; }
    /// <summary>The suggested report (RST sent) as RSV ("595"), P ("P4") or both ("595 P4"): Settings > Logging.</summary>
    public RFpix.Logbook.ReportStyle ReportStyle { get; set; } = RFpix.Logbook.ReportStyle.Both;

    /// <summary>Keep analog pictures found without their VIS code (they start partway down) in the
    /// Gallery... (Settings, Misc tab; separate from the website rule on the FTP server tab).</summary>
    public bool KeepNoVis { get; set; } = true;

    /// <summary>Record each picture received by itself (Receive tab, "Record each picture"; asked by Dan, Nov 28, 2026),
    /// into Recordings\Automatic: from a few seconds before it was found to a few seconds after it ends.</summary>
    public bool AutoRecord { get; set; }

    /// <summary>How many days automatic recordings are kept (1 to 7; Settings > Misc).</summary>
    public int AutoRecordDays { get; set; } = 7;

    /// <summary>The most space automatic recordings may take, in MB (Settings > Misc): the oldest go first.</summary>
    public int AutoRecordMaxMb { get; set; } = 1000;
    /// <summary>...when at least this much of the picture arrived (25, 50, 75 or 100 percent, as
    /// <see cref="RFpix.Upload.UploadSettings.NoVisPercents"/>).</summary>
    public int KeepNoVisMinPercent { get; set; } = 50;

    /// <summary>Analog Auto slant (Settings): each picture's line length measured from its syncs, so
    /// either station's sound card running a little fast or slow doesn't slant it. Off: the mode's
    /// standard line length, as MMSSTV with its Auto slant off.</summary>
    public bool AutoSlant { get; set; } = true;

    /// <summary>Whether the radio's sound is still decoded while RFpix transmits (Settings > Misc). On, so a station can
    /// check its own signal on another receiver (Dan, Dec 30, 2026); off saves a slower computer the work.</summary>
    public bool DecodeWhileSending { get; set; } = true;

    /// <summary>Whether RFpix also listens for the other kinds of picture, to say when it hears one (Settings > Misc,
    /// "Watch for other picture types"; Dan, Jan 1, 2027: off saves a slower computer the work).</summary>
    public bool WatchOtherModes { get; set; } = true;

    /// <summary>How weak analog pixels are drawn (Receive tab, "Weak signals": Shorter guessing to start with, Own share,
    /// or No smoothing; chosen by Dan, Nov 28, 2026). New pictures follow it; a recent one can be drawn again.</summary>
    public RFpix.Analog.AnalogDrawing AnalogDrawing { get; set; } = RFpix.Analog.AnalogDrawing.ShorterGuessing;

    /// <summary>Whether an analog picture is saved to the Gallery. Pictures that started with their
    /// VIS code always are, even cut short; one found without it only by the two settings above.
    /// <paramref name="lines"/> of the picture's <paramref name="height"/> arrived.</summary>
    public bool ShouldKeepAnalog(bool foundWithoutVis, int lines, int height) =>
        !foundWithoutVis || KeepNoVis && height > 0 && lines * 100L >= (long)KeepNoVisMinPercent * height;

    /// <summary>Logging contacts (Log QSO on the TX/RX page; Settings, Logging tab).</summary>
    public RFpix.Logbook.LoggingSettings Logging { get; set; } = new();

    /// <summary>Copies for the website, and uploading them (Settings, FTP server tab).</summary>
    public RFpix.Upload.UploadSettings Upload { get; set; } = new();

    /// <summary>The text last sent with WF TXT on the Send tab, offered again next time.</summary>
    public string? LastWaterfallText { get; set; }

    /// <summary>Where the popped-out Receive window was, and whether it was out when RFpix closed.</summary>
    public WindowPlacement? ReceiveWindow { get; set; }
    public bool ReceivePoppedOut { get; set; }

    /// <summary>Where the picture viewer (double-click the Receive tab's picture) was last time.</summary>
    public WindowPlacement? PictureViewer { get; set; }


    // ---- sound-card calibration (Settings, Radio tab) ----

    /// <summary>The measured clock error of the radio's sound input and output, or null if not measured.</summary>
    public ClockCalibration? InputClock { get; set; }
    public ClockCalibration? OutputClock { get; set; }

    /// <summary>The correction to use for a device, in ppm: its measurement, if it was measured
    /// on that very device; otherwise none.</summary>
    public static double Correction(ClockCalibration? measured, string? deviceId) =>
        measured is not null && deviceId is not null && measured.DeviceId == deviceId ? measured.Ppm : 0;

    // ---- the window ----

    /// <summary>The window's size (in screen units, as the layout measures) and position (in
    /// pixels) when RFpix was last closed, and whether it was maximized. Null: never saved.</summary>
    public WindowPlacement? Window { get; set; }

    /// <summary>How RFpix reaches the radio (Radio page).</summary>
    public RadioSettings Radio { get; set; } = new();

    /// <summary>Raised (on the screen's thread) when the sound devices are changed on the Settings page,
    /// so the TX/RX page can switch over at once.</summary>
    public static event Action? SoundDevicesChanged;

    public static void RaiseSoundDevicesChanged() => SoundDevicesChanged?.Invoke();

    /// <summary>Raised (on the screen's thread) when the transmit level is moved on the Send tab or the
    /// Beta Testing page, so the other follows.</summary>
    public static event Action? TransmitLevelChanged;

    public static void RaiseTransmitLevelChanged() => TransmitLevelChanged?.Invoke();

    // ---- loading and saving ----

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RFpix", "settings.json");

    /// <summary>The folder the settings are kept in (for the Help page).</summary>
    public static string Folder => Path.GetDirectoryName(FilePath) ?? "";

    /// <summary>The settings in use. Loaded once when RFpix starts.</summary>
    public static AppSettings Current { get; } = Load();

    /// <summary>Set when the settings file couldn't be read at start-up (and what was used instead),
    /// for the log once it's open.</summary>
    public static string? LoadProblem { get; private set; }

    private static AppSettings Load()
    {
        var (settings, problem) = ReadFile(FilePath);
        LoadProblem = problem;
        settings?.SettleShowRepeater();   // a file from before the repeater tick box (0.8.1)
        return settings ?? new AppSettings();
    }

    private static readonly object SaveLock = new();

    public void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            lock (SaveLock) WriteFile(FilePath, json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // Not worth stopping RFpix over, but worth knowing about.
            RFpix.Diagnostics.AppLog.Error("Settings", $"Couldn't save the settings: {ex.Message}");
        }
    }

    // ---- the file, written safely ----
    // The settings are written to a new file first, which then takes the old one's place in one
    // step, the old one kept beside it as settings.json.bak. A power cut or crash part-way through
    // a save can't leave a half-written settings file: there's always the whole old one or the
    // whole new one. If the file is damaged anyway, the last good copy (.bak) is used.

    /// <summary>Writes <paramref name="json"/> to <paramref name="path"/> safely (see above).</summary>
    internal static void WriteFile(string path, string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var bytes = new System.Text.UTF8Encoding(false).GetBytes(json);
                file.Write(bytes, 0, bytes.Length);
                file.Flush(flushToDisk: true);   // on the disk before it replaces the old one
            }
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak", ignoreMetadataErrors: true);
            else File.Move(temp, path);
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch (IOException) { }
        }
    }

    /// <summary>Reads the settings from <paramref name="path"/>, or from its .bak if that's missing or
    /// damaged. Null (and why) if neither can be read; null and no problem if there are none yet.</summary>
    internal static (AppSettings? Settings, string? Problem) ReadFile(string path)
    {
        string? problem = null;
        foreach (string file in new[] { path, path + ".bak" })
        {
            try
            {
                if (!File.Exists(file)) continue;
                var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(file));
                if (settings is null) throw new JsonException("it's empty");
                return (settings, problem is null ? null : $"{problem} The last good copy ({Path.GetFileName(file)}) was used.");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
            {
                problem ??= $"The settings file ({file}) couldn't be read: {ex.Message}.";
            }
        }
        return (null, problem is null ? null : problem + " RFpix started with its usual settings.");
    }

}

/// <summary>Where the window was: its normal (not maximized) size and position, and whether it was maximized.</summary>
public sealed record WindowPlacement(double Width, double Height, int Left, int Top, bool Maximized);

/// <summary>A sound device's measured clock error: + means it runs fast, in parts per million.</summary>
public sealed record ClockCalibration(string DeviceId, string DeviceName, double Ppm, DateTime Measured);

/// <summary>The four kinds of picture, in the order the Send and Receive tabs show them (decided by Dan, Dec 4,
/// 2026): analog SSTV; DRM (HamDRM, as EasyPal and QSSTV send); RF-FM+ (RFpix's own signal for FM radios, called
/// RFpix FM before 0.8.0); RF-Hybrid (RFpix's HF picture mode).</summary>
public enum PictureMode { Analog, Drm, Fm, Hybrid }

