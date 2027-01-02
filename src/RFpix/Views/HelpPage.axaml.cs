// HelpPage.axaml.cs - the Help page (HelpPage.axaml), in two tabs since Dec 26, 2026 (Dan). Manual: the user manual,
// shown from the copy RFpix carries (Help/ManualText.cs), so the two can't drift apart: the whole manual since
// Dec 20, 2026, a section at a time, with a contents list, a search, its pictures, and links inside it that go to
// that part of it. Logs and updates: RFpix's version and a check for new versions, the log (moved from Settings >
// Misc, Dec 5, 2026), and where RFpix keeps its files.

using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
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
        ShowManual();
        ManualGrid.SizeChanged += (_, _) => FitContents();
        ManualGrid.AddHandler(PointerWheelChangedEvent, OnManualWheel, RoutingStrategies.Tunnel);
        ShowTextSize();
    }

    // ---- the manual's size ----

    private int _percent = HelpTextSize.Valid(AppSettings.Current.HelpTextPercent);

    private void OnSmallerClick(object? sender, RoutedEventArgs e) => SetTextSize(HelpTextSize.Next(_percent, larger: false));
    private void OnLargerClick(object? sender, RoutedEventArgs e) => SetTextSize(HelpTextSize.Next(_percent, larger: true));
    private void OnUsualSizeClick(object? sender, RoutedEventArgs e) => SetTextSize(100);

    // The keys are heard by the whole window while this page shows: a click on the manual's words gives nothing the
    // focus, so it may still be on the pages' list.
    private TopLevel? _window;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this);
        _window?.AddHandler(KeyDownEvent, OnSizeKey, RoutingStrategies.Tunnel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _window?.RemoveHandler(KeyDownEvent, OnSizeKey);
        _window = null;
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>Ctrl (Command on a Mac) with +, − or 0, as in a web browser.</summary>
    private void OnSizeKey(object? sender, KeyEventArgs e)
    {
        if (e.Handled || !IsEffectivelyVisible || Tabs.SelectedItem != ManualTab || !Zooming(e.KeyModifiers)) return;
        int? size = e.Key switch
        {
            Key.OemPlus or Key.Add => HelpTextSize.Next(_percent, larger: true),
            Key.OemMinus or Key.Subtract => HelpTextSize.Next(_percent, larger: false),
            Key.D0 or Key.NumPad0 => 100,
            _ => null,
        };
        if (size is not { } s) return;
        SetTextSize(s);
        e.Handled = true;
    }

    private void OnManualWheel(object? sender, PointerWheelEventArgs e)
    {
        if (!Zooming(e.KeyModifiers) || e.Delta.Y == 0) return;
        SetTextSize(HelpTextSize.Next(_percent, larger: e.Delta.Y > 0));
        e.Handled = true;
    }

    private static bool Zooming(KeyModifiers keys) =>
        (keys & ~KeyModifiers.Shift) == (OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control);

    private void SetTextSize(int percent)
    {
        if (percent == _percent) return;
        _percent = percent;
        AppSettings.Current.HelpTextPercent = percent;
        AppSettings.Current.Save();
        // The same place stays in view: as far down the section as before.
        double down = ManualScroll.Extent.Height > 0 ? ManualScroll.Offset.Y / ManualScroll.Extent.Height : 0;
        ShowTextSize();
        Avalonia.Threading.Dispatcher.UIThread.Post(() => ManualScroll.Offset = new Vector(0, down * ManualScroll.Extent.Height),
            Avalonia.Threading.DispatcherPriority.Background);
    }

    /// <summary>Everything in the manual and its contents list grows together: words, pictures and the room between.</summary>
    private void ShowTextSize()
    {
        double scale = _percent / 100.0;
        ManualScale.LayoutTransform = new ScaleTransform(scale, scale);
        ContentsScale.LayoutTransform = new ScaleTransform(scale, scale);
        SizeButton.Content = $"{_percent}%";
        SmallerButton.IsEnabled = _percent > HelpTextSize.Steps[0];
        LargerButton.IsEnabled = _percent < HelpTextSize.Steps[^1];
        FitContents();
    }

    /// <summary>The contents list widens with its text, but leaves most of the window to the manual.</summary>
    private void FitContents()
    {
        double width = 280 * Math.Max(1, _percent / 100.0);
        if (ManualGrid.Bounds.Width > 0) width = Math.Min(width, Math.Max(200, ManualGrid.Bounds.Width * 0.35));
        ManualGrid.ColumnDefinitions[0].Width = new GridLength(width);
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
        CheckStatus.IsVisible = true;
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
            LogStatus.IsVisible = true;
            StatusLine.Show(LogStatus, $"Saved \"{Path.GetFileName(zip)}\" in {folder}. Attach it to an email to whoever is helping you.", problem: false, "Help");
            ShowInFolder(zip);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            LogStatus.IsVisible = true;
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
            status.IsVisible = true;
            StatusLine.Show(status, $"Couldn't open {folder}: {ex.Message}", problem: true, "Help");
        }
    }

    // ---- your files ----

    // The page is kept while another shows, so the folders are listed afresh each time it comes back: the pictures folder
    // may have been changed on the Gallery page since (Dec 29, 2026: the old one stayed listed until RFpix was restarted).
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty && change.GetNewValue<bool>()) ShowFiles();
    }

    private void ShowFiles()
    {
        FilesGrid.Children.Clear();
        FilesGrid.RowDefinitions.Clear();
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
            var open = new Button { Content = "Open", FontSize = 17, Padding = new Thickness(14, 6), VerticalAlignment = VerticalAlignment.Center };
            open.Click += async (_, _) => await OpenFolder(folder, FilesStatus);
            Grid.SetRow(label, i); Grid.SetRow(path, i); Grid.SetRow(open, i);
            Grid.SetColumn(path, 1); Grid.SetColumn(open, 2);
            FilesGrid.Children.Add(label); FilesGrid.Children.Add(path); FilesGrid.Children.Add(open);
        }
    }

    // ---- the manual ----

    private static readonly IBrush RowLine = new SolidColorBrush(Color.FromArgb(0x40, 0x80, 0x80, 0x80));
    private static readonly IBrush HeaderBack = new SolidColorBrush(Color.FromArgb(0x26, 0x80, 0x80, 0x80));
    private static readonly IBrush LinkBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x88, 0xE5));
    private static readonly Dictionary<string, Bitmap?> Pictures = new();

    private IReadOnlyList<ManualSection> _sections = [];
    private int _shown = -1;
    private bool _listing;                          // filling the contents list: no section change from it
    private readonly List<(Control Control, string Text, string? Anchor)> _placed = new();   // the section's blocks, to find a place in it

    private void ShowManual()
    {
        _sections = ManualText.Sections(ManualText.Manual());
        ListContents();
        if (_sections.Count == 0)
        {
            ManualPanel.Children.Add(new TextBlock { Text = "The user manual isn't in this copy of RFpix: click The manual online.", TextWrapping = TextWrapping.Wrap });
            return;
        }
        // The Quick start the first time (Dan, Dec 26, 2026), also for those who used an earlier Help page, then where it
        // was left (Dec 20, 2026).
        int quick = Math.Max(0, _sections.ToList().FindIndex(x => x.Title == "Quick start"));
        int first = AppSettings.Current.HelpQuickStartShown && AppSettings.Current.HelpSection is { } saved
                    && ManualText.SectionOf(_sections, saved) is int s ? s : quick;
        if (!AppSettings.Current.HelpQuickStartShown)
        {
            AppSettings.Current.HelpQuickStartShown = true;
            AppSettings.Current.Save();
        }
        ShowSection(first, null, null);
    }

    /// <summary>The contents: each part's name, then its sections (or, while searching, the places found).</summary>
    private void ListContents()
    {
        _listing = true;
        var items = new List<ListBoxItem>();
        string part = "";
        for (int i = 0; i < _sections.Count; i++)
        {
            var section = _sections[i];
            if (section.Part != part && section.Part.Length > 0)
            {
                part = section.Part;
                items.Add(new ListBoxItem
                {
                    Content = new TextBlock { Text = part, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
                    IsEnabled = false, Margin = new Thickness(0, items.Count == 0 ? 0 : 8, 0, 0),
                });
            }
            items.Add(new ListBoxItem
            {
                Content = new TextBlock { Text = section.Heading, TextWrapping = TextWrapping.Wrap },
                Tag = new Spot(i, null, null),
                Padding = new Thickness(section.Part.Length > 0 ? 14 : 4, 4, 4, 4),
            });
        }
        ContentsList.ItemsSource = items;
        ContentsList.SelectedItem = items.FirstOrDefault(x => x.Tag is Spot p && p.Section == _shown);
        _listing = false;
    }

    private sealed record Spot(int Section, string? Anchor, string? Words);

    private void OnSearchChanged(object? sender, TextChangedEventArgs e)
    {
        string query = SearchBox.Text?.Trim() ?? "";
        if (query.Length < 2) { ListContents(); return; }
        _listing = true;
        var hits = ManualText.Search(_sections, query);
        var items = new List<ListBoxItem>();
        if (hits.Count == 0)
            items.Add(new ListBoxItem { Content = new TextBlock { Text = "Not found in the manual.", TextWrapping = TextWrapping.Wrap }, IsEnabled = false });
        foreach (var hit in hits)
        {
            var text = new StackPanel { Spacing = 1 };
            text.Children.Add(new TextBlock { Text = _sections[hit.Section].Heading, FontWeight = FontWeight.SemiBold, FontSize = 14, TextWrapping = TextWrapping.Wrap });
            text.Children.Add(new TextBlock { Text = hit.Snippet, TextWrapping = TextWrapping.Wrap });
            items.Add(new ListBoxItem { Content = text, Tag = new Spot(hit.Section, hit.Anchor, query), Padding = new Thickness(4, 5) });
        }
        ContentsList.ItemsSource = items;
        _listing = false;
    }

    private void OnContentsChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_listing || ContentsList.SelectedItem is not ListBoxItem { Tag: Spot place }) return;
        ShowSection(place.Section, place.Anchor, place.Words);
    }

    /// <summary>Shows a section, scrolled to the heading <paramref name="anchor"/> or the first block with
    /// <paramref name="words"/> in it (or its top).</summary>
    private void ShowSection(int index, string? anchor, string? words)
    {
        if (index < 0 || index >= _sections.Count) return;
        if (index != _shown)
        {
            _shown = index;
            var section = _sections[index];
            AppSettings.Current.HelpSection = section.Anchor;
            AppSettings.Current.Save();
            ManualPanel.Children.Clear();
            _placed.Clear();
            if (section.Part.Length > 0) ManualPanel.Children.Add(new TextBlock { Text = section.Part, Classes = { "Hint" } });
            ManualPanel.Children.Add(new TextBlock { Text = section.Heading, FontSize = 24, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
            foreach (var block in ManualText.Parse(section.Lines)) Place(block);
            ManualPanel.Children.Add(PreviousNext(index));
            if (SearchBox.Text?.Trim() is not { Length: >= 2 })
            {
                _listing = true;
                ContentsList.SelectedItem = ContentsList.Items.OfType<ListBoxItem>().FirstOrDefault(x => x.Tag is Spot p && p.Section == index);
                _listing = false;
            }
        }
        Control? target = null;
        if (anchor is not null) target = _placed.FirstOrDefault(p => p.Anchor == anchor).Control;
        if (words is not null)
        {
            var all = words.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            int from = target is null ? 0 : _placed.FindIndex(p => p.Control == target);
            target = _placed.Skip(Math.Max(0, from)).FirstOrDefault(p => all.All(w => p.Text.Contains(w, StringComparison.OrdinalIgnoreCase))).Control ?? target;
        }
        // After the new section is laid out: to the place, or the top.
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (target is null) ManualScroll.Offset = new Vector(0, 0);
            else target.BringIntoView();
        }, Avalonia.Threading.DispatcherPriority.Background);
    }

    private void Place(ManualBlock block)
    {
        (Control Shown, string Text, string? Anchor) placed = block switch
        {
            ManualHeading h => (Text(h.Text, size: h.Level <= 4 ? 20 : 18, bold: true, top: 10), ManualText.Plain(h.Text), h.Anchor),
            ManualParagraph p => (Indented(Text(p.Text), p.Indent), ManualText.Plain(p.Text), null),
            ManualBullet b => (Marked(b.Checkbox ? "☐" : b.Indent > 0 ? "◦" : "•", b.Text, b.Indent), ManualText.Plain(b.Text), null),
            ManualNumbered n => (Marked($"{n.Number}.", n.Text, n.Indent), ManualText.Plain(n.Text), null),
            ManualTable t => (Indented(Table(t), t.Indent), string.Join(" ", new[] { t.Header }.Concat(t.Rows).SelectMany(r => r).Select(ManualText.Plain)), null),
            ManualPicture pic => (Picture(pic), pic.Description + " " + (pic.Caption is null ? "" : ManualText.Plain(pic.Caption)), null),
            _ => (new TextBlock(), "", null),
        };
        ManualPanel.Children.Add(placed.Shown);
        _placed.Add(placed);
    }

    private static Control Indented(Control c, int indent) { c.Margin = new Thickness(indent * 22, c.Margin.Top, 0, 0); return c; }

    /// <summary>A bullet, a checklist box or a numbered step: its mark, then its text.</summary>
    private Control Marked(string mark, IReadOnlyList<ManualSpan> spans, int indent) => new Grid
    {
        ColumnDefinitions = new ColumnDefinitions("26,*"),
        Margin = new Thickness(indent * 22, 0, 0, 0),
        Children = { new TextBlock { Text = mark, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 8, 0) }, Column(Text(spans), 1) },
    };

    /// <summary>A picture the manual shows, as wide as the page allows (never wider than it was taken), and its caption.</summary>
    private Control Picture(ManualPicture picture)
    {
        var panel = new StackPanel { Spacing = 4, Margin = new Thickness(0, 6, 0, 6) };
        if (!Pictures.TryGetValue(picture.File, out var bitmap))
        {
            try { using var stream = ManualText.Picture(picture.File); bitmap = stream is null ? null : new Bitmap(stream); }
            catch (Exception) { bitmap = null; }
            Pictures[picture.File] = bitmap;
        }
        if (bitmap is not null)
        {
            var image = new Image { Source = bitmap, Stretch = Stretch.Uniform, MaxWidth = bitmap.PixelSize.Width, HorizontalAlignment = HorizontalAlignment.Left };
            Avalonia.Automation.AutomationProperties.SetName(image, picture.Description);
            panel.Children.Add(new Border { BorderBrush = RowLine, BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left, Child = image });
        }
        var caption = picture.Caption ?? [new ManualSpan(picture.Description, Italic: true)];
        var words = Text(caption, size: 15);
        words.Opacity = 0.8;
        panel.Children.Add(words);
        return panel;
    }

    /// <summary>Buttons to the sections either side.</summary>
    private Control PreviousNext(int index)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(0, 24, 0, 0) };
        if (index > 0)
        {
            var back = new Button { Content = "‹ " + _sections[index - 1].Heading };
            back.Click += (_, _) => ShowSection(index - 1, null, null);
            row.Children.Add(back);
        }
        if (index + 1 < _sections.Count)
        {
            var next = new Button { Content = _sections[index + 1].Heading + " ›" };
            next.Click += (_, _) => ShowSection(index + 1, null, null);
            row.Children.Add(Column(next, 2));
        }
        return row;
    }

    /// <summary>Goes to a part of the manual (a link "#setting-the-receive-level"); false if it isn't in it.</summary>
    private bool GoTo(string link)
    {
        if (ManualText.SectionOf(_sections, link) is not int index) return false;
        string anchor = link.TrimStart('#').ToLowerInvariant();
        ShowSection(index, _sections[index].Anchor == anchor ? null : anchor, null);
        return true;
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

    /// <summary>Text with its bold, italic, code and links. A link to a part of the manual goes there; any other opens
    /// in the web browser.</summary>
    private TextBlock Text(IReadOnlyList<ManualSpan> spans, double size = 16, bool bold = false, double top = 0)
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
            bool inside = first.StartsWith('#');
            text.PointerPressed += async (_, e) =>
            {
                if (!e.GetCurrentPoint(text).Properties.IsLeftButtonPressed) return;
                if (inside && GoTo(first)) return;
                await Open(ManualText.LinkTarget(first));
            };
            ToolTip.SetTip(text, inside ? "Goes to that part of the manual." : "Opens it in your web browser.");
        }
        return text;
    }
}
