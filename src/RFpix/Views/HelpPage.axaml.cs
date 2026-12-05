// HelpPage.axaml.cs - the Help page (HelpPage.axaml): RFpix's version and a check for new versions, the log (moved from
// Settings > Misc, Dan, Dec 5, 2026), where RFpix keeps its files, and the manual's Troubleshooting section, shown from
// the manual RFpix carries (Help/ManualText.cs), so the two can't drift apart.

using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using RFpix.Diagnostics;
using RFpix.Help;
using RFpix.Settings;

namespace RFpix.Views;

public partial class HelpPage : UserControl
{
    private RFpix.Update.UpdateInfo? _update;

    public HelpPage()
    {
        InitializeComponent();
        VersionLine.Text = $"Version {RunningVersion.Replace('-', ' ')}, by KD9DD. Free and open source: github.com/brandandon/RFpix";
        CheckButton.IsVisible = Installer is not null;   // (a copy RFpix can't update, such as one built at home: no check)
        ShowFiles();
        ShowTroubleshooting();
    }

    // ---- RFpix's version, and new versions ----

    private static string RunningVersion =>
        Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "";

    private static string? Installer => RFpix.Update.UpdateCheck.InstallerPattern(OperatingSystem.IsWindows(), OperatingSystem.IsMacOS(),
        System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture, RFpix.Update.UpdateCheck.LinuxKind());

    private async void OnCheckClick(object? sender, RoutedEventArgs e)
    {
        if (Installer is not { } installer || RFpix.Update.AppVersion.Parse(RunningVersion) is not { } running) return;
        CheckButton.IsEnabled = false;
        DownloadButton.IsVisible = false;
        CheckStatus.Text = "Checking…";
        try
        {
            _update = await RFpix.Update.UpdateCheck.CheckAsync(running, installer);
            AppLog.Info("RFpix", _update is null ? "Checked for a new version (Help page): none, or GitHub couldn't be reached."
                                                 : $"Checked for a new version (Help page): RFpix {_update.Version} is out.");
            CheckStatus.Text = _update is null
                ? $"No newer version found (you have {running}). If you're not connected to the internet, try again once you are."
                : $"RFpix {_update.Version} is out (you have {running}). Download it and install it as before: your settings and pictures stay.";
            DownloadButton.IsVisible = _update is not null;
        }
        finally { CheckButton.IsEnabled = true; }
    }

    private async void OnDownloadClick(object? sender, RoutedEventArgs e)
    {
        if (_update is not null) await Open(_update.DownloadUrl);
    }

    private async void OnManualClick(object? sender, RoutedEventArgs e) => await Open(ManualText.OnlineUrl);

    private async Task Open(string url)
    {
        try
        {
            var launcher = TopLevel.GetTopLevel(this)?.Launcher;
            if (launcher is not null) await launcher.LaunchUriAsync(new Uri(url));
        }
        catch (Exception) { /* no browser: nothing to do */ }
    }

    // ---- the log ----

    private async void OnSaveLogClick(object? sender, RoutedEventArgs e)
    {
        SaveLogButton.IsEnabled = false;
        try
        {
            string folder = AppLog.HelpFolder();
            string zip = await Task.Run(() => AppLog.SaveForHelp(folder));
            StatusLine.Show(LogStatus, $"Saved \"{Path.GetFileName(zip)}\" in {folder}. Attach it to an email to whoever is helping you.", problem: false, "Help");
            ShowInFolder(zip);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            StatusLine.Show(LogStatus, $"Couldn't save the log: {ex.Message}", problem: true, "Help");
        }
        finally
        {
            SaveLogButton.IsEnabled = true;
        }
    }

    private async void OnOpenLogFolderClick(object? sender, RoutedEventArgs e) => await OpenFolder(AppLog.Folder, LogStatus);

    /// <summary>Opens the file's folder with the file picked out (Explorer, Finder, the Linux file manager).</summary>
    private static void ShowInFolder(string path)
    {
        try
        {
            if (OperatingSystem.IsWindows()) System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{path}\"");
            else if (OperatingSystem.IsMacOS()) RFpix.Platform.MacFiles.ShowInFinder(path);
            else if (OperatingSystem.IsLinux()) RFpix.Platform.LinuxFiles.ShowInFileManager(path);
        }
        catch (Exception)
        {
            // The message says where it is.
        }
    }

    private async Task OpenFolder(string folder, TextBlock status)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var launcher = TopLevel.GetTopLevel(this)?.Launcher;
            if (launcher is not null) await launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(folder));
        }
        catch (Exception ex)
        {
            StatusLine.Show(status, $"Couldn't open {folder}: {ex.Message}", problem: true, "Help");
        }
    }

    // ---- your files ----

    private void ShowFiles()
    {
        var rows = new (string What, string Folder)[]
        {
            ("Pictures (received and sent)", RFpix.Gallery.PictureFolders.Root),
            ("Recordings", RFpix.Receive.AudioRecorder.DefaultFolder),
            ("Test results (Test results.csv)", Path.GetDirectoryName(RFpix.Receive.TestResults.LogPath) ?? ""),
            ("Logs", AppLog.Folder),
            ("Settings", AppSettings.Folder),
        };
        for (int i = 0; i < rows.Length; i++)
        {
            var (what, folder) = rows[i];
            FilesGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var label = new TextBlock { Text = what, VerticalAlignment = VerticalAlignment.Center };
            var path = new TextBlock { Text = folder, Classes = { "Hint" }, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            var open = new Button { Content = "Open", FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            open.Click += async (_, _) => await OpenFolder(folder, FilesStatus);
            Grid.SetRow(label, i); Grid.SetRow(path, i); Grid.SetRow(open, i);
            Grid.SetColumn(path, 1); Grid.SetColumn(open, 2);
            FilesGrid.Children.Add(label); FilesGrid.Children.Add(path); FilesGrid.Children.Add(open);
        }
    }

    // ---- the manual's Troubleshooting section ----

    private static readonly IBrush RowLine = new SolidColorBrush(Color.FromArgb(0x40, 0x80, 0x80, 0x80));
    private static readonly IBrush HeaderBack = new SolidColorBrush(Color.FromArgb(0x26, 0x80, 0x80, 0x80));
    private static readonly IBrush LinkBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x88, 0xE5));

    private void ShowTroubleshooting()
    {
        var lines = ManualText.Section(ManualText.Manual(), "Troubleshooting");
        if (lines.Count == 0)
        {
            TroubleshootingPanel.Children.Add(new TextBlock { Text = "The manual's Troubleshooting section isn't in this copy of RFpix: see the user manual online.", TextWrapping = TextWrapping.Wrap });
            return;
        }
        foreach (var block in ManualText.Parse(lines))
        {
            Control shown = block switch
            {
                ManualHeading h => Text(h.Text, size: h.Level <= 3 ? 18 : 16, bold: true, top: 8),
                ManualParagraph p => Text(p.Text),
                ManualBullet b => new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                    Children = { new TextBlock { Text = "•", Margin = new Thickness(6, 0, 8, 0) }, Column(Text(b.Text), 1) },
                },
                ManualTable t => Table(t),
                _ => new TextBlock(),
            };
            TroubleshootingPanel.Children.Add(shown);
        }
    }

    private static Control Column(Control c, int column) { Grid.SetColumn(c, column); return c; }

    /// <summary>A table: its header row, then its rows, each cell's text wrapping (the manual's are two columns: what
    /// you see, and what to do).</summary>
    private Control Table(ManualTable table)
    {
        int columns = Math.Max(1, table.Header.Count);
        string widths = columns == 2 ? "2*,3*" : string.Join(",", Enumerable.Repeat("*", columns));
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(widths) };
        var all = new[] { table.Header }.Concat(table.Rows).ToList();
        for (int r = 0; r < all.Count; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (int c = 0; c < columns; c++)
            {
                var spans = c < all[r].Count ? all[r][c] : Array.Empty<ManualSpan>();
                var cell = new Border
                {
                    BorderBrush = RowLine,
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Background = r == 0 ? HeaderBack : null,
                    Padding = new Thickness(8, 6),
                    Child = Text(spans, bold: r == 0),
                };
                Grid.SetRow(cell, r);
                Grid.SetColumn(cell, c);
                grid.Children.Add(cell);
            }
        }
        return grid;
    }

    /// <summary>Text with its bold, italic, code and links. A link opens in the web browser (a part of the manual: the
    /// manual online).</summary>
    private TextBlock Text(IReadOnlyList<ManualSpan> spans, double size = 14, bool bold = false, double top = 0)
    {
        var text = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = size, Margin = new Thickness(0, top, 0, 0) };
        if (bold) text.FontWeight = FontWeight.SemiBold;
        text.Inlines ??= new InlineCollection();
        string? link = null;
        foreach (var span in spans)
        {
            var run = new Run(span.Text);
            if (span.Bold) run.FontWeight = FontWeight.SemiBold;
            if (span.Italic) run.FontStyle = FontStyle.Italic;
            if (span.Code) run.FontFamily = new FontFamily("Consolas, Menlo, DejaVu Sans Mono, monospace");
            if (span.Link is { } l) { run.Foreground = LinkBrush; run.TextDecorations = TextDecorations.Underline; link ??= l; }
            text.Inlines.Add(run);
        }
        if (link is { } first)
        {
            // (A TextBlock can't tell which run was clicked: a click opens its first link. The manual's tables have at
            // most one link a cell.)
            text.Cursor = new Cursor(StandardCursorType.Hand);
            text.PointerPressed += async (_, e) => { if (e.GetCurrentPoint(text).Properties.IsLeftButtonPressed) await Open(ManualText.LinkTarget(first)); };
            ToolTip.SetTip(text, "Opens that part of the user manual online.");
        }
        return text;
    }
}
