// FtpPage.axaml.cs - the code half of the FTP server tab. The boxes show the saved settings;
// Save keeps them (the password encrypted) and starts, restarts or stops uploading; Test
// logs in to the server and lists its folder.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using RFpix.Gallery;
using RFpix.Settings;
using RFpix.Upload;

namespace RFpix.Views;

public partial class FtpPage : UserControl, IDisposable
{
    private static readonly string[] Protocols = { "FTP", "FTPS", "SFTP" };

    public FtpPage()
    {
        InitializeComponent();
        FolderBox.Watermark = UploadSettings.DefaultFolder;
        if (!OperatingSystem.IsWindows())
            PasswordHint.Text = $"The password is kept encrypted, with a key only your {(OperatingSystem.IsMacOS() ? "Mac account" : "account")} can read. " +
                                "FTPS is FTP with encryption (explicit TLS); SFTP is file transfer over SSH (usually port 22).";
        ProtocolBox.ItemsSource = new[] { "FTP (plain)", "FTPS (FTP with encryption)", "SFTP (over SSH)" };
        ProtocolBox.SelectionChanged += (_, _) => OnProtocolChanged();
        SaveCopiesBox.IsCheckedChanged += (_, _) => StampPanel.IsEnabled = CopySentBox.IsEnabled = SaveCopiesBox.IsChecked == true;
        NoVisPercentBox.ItemsSource = UploadSettings.NoVisPercents.Select(p => $"{p}%").ToArray();
        NoVisBox.IsCheckedChanged += (_, _) => NoVisPercentBox.IsEnabled = NoVisBox.IsChecked == true;
        AllInOneBox.IsCheckedChanged += (_, _) => ShowAllInOne();
        Show(AppSettings.Current.Upload);
        LogBox.Text = string.Join("\n", UploadService.RecentLog);
        UploadService.Logged += OnLogged;
    }

    private void Show(UploadSettings s)
    {
        SaveCopiesBox.IsChecked = s.SaveCopies;
        StampBox.IsChecked = s.StampCopies;
        StampBandBox.IsChecked = s.StampBand;
        StampFrequencyBox.IsChecked = s.StampFrequency;
        StampModeBox.IsChecked = s.StampMode;
        StampCallBox.IsChecked = s.StampCallsign;
        StampTextBox.Text = s.StampText;
        CopySentBox.IsChecked = s.CopySent;
        StampPanel.IsEnabled = CopySentBox.IsEnabled = s.SaveCopies;
        FolderBox.Text = s.Folder;
        UploadBox.IsChecked = s.Upload;
        NoVisBox.IsChecked = s.UploadNoVis;
        NoVisPercentBox.SelectedIndex = Math.Max(0, Array.IndexOf(UploadSettings.NoVisPercents, s.NoVisMinPercent));
        NoVisPercentBox.IsEnabled = s.UploadNoVis;
        ProtocolBox.SelectedIndex = Math.Max(0, Array.IndexOf(Protocols, s.Protocol));
        HostBox.Text = s.Host;
        PortBox.Text = s.Port.ToString();
        UserBox.Text = s.Username;
        PasswordBox.Text = "";
        PasswordBox.Watermark = s.ProtectedPassword is null ? "" : "(saved; type to change)";
        AllInOneBox.IsChecked = s.AllInOne;
        RemoteFolderBox.Text = s.RemoteFolder;
        RemoteFolderAnalogBox.Text = s.RemoteFolderAnalog;
        RemoteFolderHybridBox.Text = s.RemoteFolderHybrid ?? s.RemoteFolderAnalog;   // until set: the analog one, as before
        CountBox.Text = s.ImageCount.ToString();
        CountAnalogBox.Text = s.ImageCountAnalog.ToString();
        CountHybridBox.Text = (s.ImageCountHybrid ?? s.ImageCountAnalog).ToString();
        ShowAllInOne();
        PrefixBox.Text = s.RemotePrefix;
        ExtensionBox.Text = s.RemoteExtension;
        ArchiveBox.Text = s.ArchiveName;
        StableBox.Text = s.StableSeconds.ToString("0.#");
    }

    /// <summary>"Upload all pictures to one folder": one server folder and one count for every kind, or one each.</summary>
    private void ShowAllInOne()
    {
        bool one = AllInOneBox.IsChecked == true;
        RemoteFolderLabel.Text = one ? "Folder on the server for all pictures" : "Folder on the server for digital pictures";
        CountLabel.Text = one ? "Pictures shown\nAll" : "Pictures shown\nDigital";
        RemoteFolderAnalogPanel.IsVisible = RemoteFolderHybridPanel.IsVisible = !one;
        CountAnalogPanel.IsVisible = CountHybridPanel.IsVisible = !one;
    }

    // FTP and FTPS use port 21, SFTP 22: switch it if it's still one of those.
    private void OnProtocolChanged()
    {
        string port = (PortBox.Text ?? "").Trim();
        if (port is "21" or "22" or "") PortBox.Text = ProtocolBox.SelectedIndex == 2 ? "22" : "21";
    }

    /// <summary>The settings as the boxes show them, or a problem.</summary>
    private (UploadSettings? Settings, string? Problem) Read()
    {
        var old = AppSettings.Current.Upload;
        if (!int.TryParse(PortBox.Text?.Trim(), out int port)) return (null, "The port must be a number (usually 21, or 22 for SFTP).");
        bool one = AllInOneBox.IsChecked == true;
        if (!int.TryParse(CountBox.Text?.Trim(), out int count) || count < 1) return (null, $"Pictures shown ({(one ? "all" : "digital")}) must be a whole number, 1 or more.");
        // Hidden with "all to one folder": kept as they were if they don't read.
        if (!int.TryParse(CountAnalogBox.Text?.Trim(), out int countAnalog) || countAnalog < 1)
        {
            if (!one) return (null, "Pictures shown (analog) must be a whole number, 1 or more.");
            countAnalog = old.ImageCountAnalog;
        }
        if (!int.TryParse(CountHybridBox.Text?.Trim(), out int countHybrid) || countHybrid < 1)
        {
            if (!one) return (null, "Pictures shown (RF-Hybrid) must be a whole number, 1 or more.");
            countHybrid = old.ImageCountHybrid ?? old.ImageCountAnalog;
        }
        if (!double.TryParse(StableBox.Text?.Trim(), out double stable) || stable < 0) return (null, "The wait must be a number of seconds (0 or more).");
        string ext = (ExtensionBox.Text ?? "").Trim();
        if (ext.Length > 0 && !ext.StartsWith('.')) ext = "." + ext;
        string folder = (FolderBox.Text ?? "").Trim();
        if (folder.Length == 0) return (null, "Choose the folder for the copies.");
        string archive = (ArchiveBox.Text ?? "").Trim();
        if (archive.Length == 0 || archive.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return (null, "Enter a name for the archive subfolder (such as Archives).");
        string typed = PasswordBox.Text ?? "";
        var s = new UploadSettings
        {
            SaveCopies = SaveCopiesBox.IsChecked == true,
            StampCopies = StampBox.IsChecked == true,
            StampBand = StampBandBox.IsChecked == true,
            StampFrequency = StampFrequencyBox.IsChecked == true,
            StampMode = StampModeBox.IsChecked == true,
            StampCallsign = StampCallBox.IsChecked == true,
            StampText = (StampTextBox.Text ?? "").Trim(),
            CopySent = CopySentBox.IsChecked == true,
            Folder = folder,
            Upload = UploadBox.IsChecked == true,
            UploadNoVis = NoVisBox.IsChecked == true,
            NoVisMinPercent = UploadSettings.NoVisPercents[Math.Clamp(NoVisPercentBox.SelectedIndex, 0, UploadSettings.NoVisPercents.Length - 1)],
            ArchiveName = archive,
            Protocol = Protocols[Math.Clamp(ProtocolBox.SelectedIndex, 0, 2)],
            Host = (HostBox.Text ?? "").Trim(),
            Port = port,
            Username = (UserBox.Text ?? "").Trim(),
            ProtectedPassword = typed.Length > 0 ? Secrets.Protect(typed) : old.ProtectedPassword,
            AllInOne = one,
            RemoteFolder = (RemoteFolderBox.Text ?? "").Trim(),
            RemoteFolderAnalog = (RemoteFolderAnalogBox.Text ?? "").Trim(),
            RemoteFolderHybrid = (RemoteFolderHybridBox.Text ?? "").Trim(),
            StableSeconds = stable,
            ImageCount = count,
            ImageCountAnalog = countAnalog,
            ImageCountHybrid = countHybrid,
            RemotePrefix = (PrefixBox.Text ?? "").Trim(),
            RemoteExtension = ext,
        };
        if (s.Upload && s.Problem() is { } problem) return (null, problem);
        return (s, null);
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        var (s, problem) = Read();
        if (s is null) { ShowStatus(problem!, problem: true); return; }
        AppSettings.Current.Upload = s;
        AppSettings.Current.Save();
        UploadService.Restart();
        Show(s);
        string folders = $"the Digital, Analog and RF-Hybrid folders in {s.Folder}";
        ShowStatus(s.Upload ? $"Saved. Uploading new pictures from {folders} to {s.Host}.{Sharing(s)}"
                   : s.SaveCopies ? $"Saved. Copies go to {folders}; uploading is off."
                   : "Saved. Copies and uploading are off.", problem: false);
    }

    /// <summary>A note when kinds share a server folder (not all of them, which "all to one folder" already says): they
    /// share one numbering, image1 to the largest number set for them.</summary>
    private static string Sharing(UploadSettings s)
    {
        if (s.AllInOne) return $" All of them go to one folder, image1 to image{s.ImageCount}.";
        var groups = PictureKinds.All.Select(s.SharingWith).Where(g => g.Length > 1).DistinctBy(g => g[0]).ToList();
        return string.Concat(groups.Select(g =>
            $" {string.Join(" and ", g.Select(k => k.Name()))} go to the same server folder, so they share one numbering, image1 to image{s.SharedCount(g[0])}."));
    }

    /// <summary>Forgets the server's remembered identity (FTPS and SFTP), for one that really changed: the next
    /// connection remembers it again (KnownServers, since 0.8.2).</summary>
    private void OnForgetServerClick(object? sender, RoutedEventArgs e)
    {
        var (s, _) = Read();
        if (s is null || string.IsNullOrWhiteSpace(s.Host))
        {
            ShowStatus("Fill in the server first.", problem: true);
            return;
        }
        if (s.Protocol == "FTP")
        {
            ShowStatus("Plain FTP has nothing to remember: only FTPS and SFTP check the server.", problem: false);
            return;
        }
        bool had;
        try { had = KnownServers.Default.Forget(KnownServers.Key(s.Protocol, s.Host, s.Port)); }
        catch (IOException ex)
        {
            ShowStatus($"Couldn't change the file of remembered servers: {ex.Message}", problem: true);
            return;
        }
        string message = had
            ? $"Forgot {s.Host} ({s.Protocol}, port {s.Port}). The next test or upload remembers it again."
            : $"Nothing was remembered for {s.Host} ({s.Protocol}, port {s.Port}) yet.";
        ShowStatus(message, problem: false);
        UploadService.Add(message);
    }

    private async void OnTestClick(object? sender, RoutedEventArgs e)
    {
        var (s, problem) = Read();
        if (s is null || s.Problem() is { } p2) { ShowStatus(problem ?? s!.Problem()!, problem: true); return; }
        TestButton.IsEnabled = false;
        ShowStatus($"Connecting to {s.Host} ({s.Protocol}, port {s.Port})…", problem: false);
        try
        {
            // Each folder on the server (kinds sharing one are tested once): digital, analog, RF-Hybrid.
            var groups = PictureKinds.All.Select(s.SharingWith).DistinctBy(g => g[0]).ToList();
            string result = await Task.Run(() => string.Join("\n", groups.Select(g =>
                $"{string.Join(", ", g.Select(k => k.Name()))}: {FolderUploader.Test(s.For(g[0]), RemoteFolders.Connect)}")));
            ShowStatus(result, problem: false);
            UploadService.Add($"Test: {result}");
        }
        catch (Exception ex)
        {
            ShowStatus($"The test failed: {ex.Message}", problem: true);
            UploadService.Add($"Test failed: {ex.Message}");
        }
        finally
        {
            TestButton.IsEnabled = true;
        }
    }

    private async void OnBrowseClick(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        var start = Directory.Exists(FolderBox.Text) ? await top.StorageProvider.TryGetFolderFromPathAsync(FolderBox.Text!) : null;
        var folders = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Folder for the website copies",
            SuggestedStartLocation = start,
        });
        if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } path) FolderBox.Text = path;
    }

    private void OnLogged(string line) => Dispatcher.UIThread.Post(() =>
    {
        var lines = (LogBox.Text ?? "").Split('\n').Where(l => l.Length > 0).TakeLast(199).Append(line);
        LogBox.Text = string.Join("\n", lines);
        LogBox.CaretIndex = LogBox.Text.Length;
    });

    private void ShowStatus(string message, bool problem) => StatusLine.Show(StatusText, message, problem, "FTP");

    public void Dispose() => UploadService.Logged -= OnLogged;
}
