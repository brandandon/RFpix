// SendPage.axaml.cs - the code half of the Send tab (sending your own pictures).
//
// What happens here:
//   1. Open a picture (button, or drag it onto the page). It's opened in the background:
//      turned the right way up, see-through parts made white (Pictures.Load).
//   2. The optimizer (PictureFitter) fits it to the transmit time automatically, in the
//      background: when it opens, and again when the send settings, target time or format
//      change. The size and quality sliders then fine-tune it: moving one makes the picture
//      at exactly that size and quality (waiting a moment after the last move). A newer
//      change cancels an older fit.
//   3. The fitted file is read back and shown beside the original, so you see exactly
//      what the receiver will get, with the time it takes: green (fits), yellow (up to 7 s
//      over) or red. The automatic fit may use 3 s more than the target and still be green.
//   4. The send settings can be saved as named profiles. Everything is remembered.
//   5. Send, and Save as sound file, work as on the Beta Testing page (SendSupport), with the
//      waterfall text from Settings (Operator tab) before and after the picture.
//   6. CW sends the callsign in Morse code; ID writes it on the waterfall.
//   8. An overlay template (Templates/) can be picked: it's drawn on the picture at the size
//      that goes out, with its codes (%to, %rst...) filled from the boxes beside it.
//   9. The kind of picture (Send as, the same choice as on the Receive tab: AppSettings.Mode, Dec 4, 2026):
//      Analog SSTV, DRM (HamDRM), RF-FM+ (RFpix's own FM signal, FmSignal/, at the chosen speed, always with
//      the fountain code) or RF-Hybrid (Hybrid/). Only the boxes for the kind picked show (SendPage.Analog.cs).
//   7. Analog SSTV and RF-Hybrid: the picture is fitted to the chosen mode's frame instead (each
//      mode has a fixed size and time) and sent without waterfall text (ID, WF TXT and WF PIC are
//      hidden then; they come back with DRM and RF-FM+).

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
using RFpix.Hybrid;
using RFpix.Imaging;
using RFpix.Radio;
using RFpix.Send;
using RFpix.Settings;
using RFpix.Templates;

namespace RFpix.Views;

public partial class SendPage : UserControl, IDisposable
{
    // The drop-downs' choices, in order.
    private static readonly HamDrmMode[] Modes = { HamDrmMode.A, HamDrmMode.B, HamDrmMode.E };
    private static readonly HamDrmBandwidth[] Bandwidths = { HamDrmBandwidth.Narrow, HamDrmBandwidth.Wide };
    private static readonly int[] Qams = { 4, 16, 64 };
    private static readonly HamDrmInterleave[] Interleaves = { HamDrmInterleave.Long, HamDrmInterleave.Short };
    private static readonly HamDrmProtection[] Protections = { HamDrmProtection.High, HamDrmProtection.Low };
    private static readonly int[] TargetTimes = { 30, 45, 60, 90, 120, 150, 180, 240 };
    private static readonly int[] Timeouts = { 0, 60, 90, 120, 150, 180, 210, 240, 300, 600 };   // 0: no repeater
    private static readonly double[] LeadIns = { 0.3, 0.5, 0.75, 1.0, 1.25, 1.5 };
    private static readonly int[] PresetSides = { 320, 640, 800, 1024, 1280, 1920 };

    /// <summary>The largest longer side Manual offers, in pixels.</summary>
    private const int MaxManualSide = 1920;

    /// <summary>The longest side of the copy of the original shown on screen (zoom never needs more:
    /// it shows the original at the sent picture's size, at most 1920).</summary>
    private const int OnScreenSide = 2048;

    private static readonly IBrush FitsBrush = new SolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x32));
    private static readonly IBrush SlightlyOverBrush = new SolidColorBrush(Color.FromRgb(0xF2, 0xC2, 0x00));
    private static readonly IBrush OverBrush = new SolidColorBrush(Color.FromRgb(0xC6, 0x28, 0x28));
    private static readonly IBrush DarkText = new SolidColorBrush(Color.FromRgb(0x1B, 0x1B, 0x1B));
    private static readonly IBrush WaitingBrush = new SolidColorBrush(Color.FromArgb(0x40, 0x80, 0x80, 0x80));

    private readonly IAudioOutput _output = AudioSystem.CreateOutput();
    private readonly PictureFitter _fitter = new(Pictures.Encode);
    private readonly DispatcherTimer _refitTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };

    private DecodedPicture? _original;
    private string _baseName = "picture";
    private FittedPicture? _fitted;
    private CancellationTokenSource? _fitting;   // the fit in progress; cancelled by a newer one
    private int _fitNumber;                      // counts fits, so an older one can't replace a newer
    private CancellationTokenSource? _sending;   // set while sending; cancelling it = Stop
    private bool _updating;                      // true while code (not the operator) sets the controls
    private double _gain;                        // the level slider as a multiplier, read as it plays
    private bool _analog;                        // sending analog SSTV or RF-Hybrid (a fixed frame), not DRM or RF-FM+
    private bool _hybrid;                        // sending RF-Hybrid (SendPage.Hybrid.cs)
    private bool _fm;                            // sending RF-FM+ (RFpix's own FM signal), not DRM
    private DecodedPicture? _analogPicture;      // the picture fitted to the analog mode's frame
    private OverlayTemplate? _template;          // drawn on the picture as it goes out (null: none)
    private string? _autoTo;                     // the To callsign filled in from the picture chosen
    private readonly DispatcherTimer _fieldsTimer = new() { Interval = TimeSpan.FromMilliseconds(600) };

    // The widest boxes under the pictures are kept within their own column: in a narrow window, the Profile box ran under
    // the Send button (Dan, Dec 25, 2026).
    private void FitToColumns()
    {
        double column = (PreviewGrid.Bounds.Width - PreviewGrid.ColumnSpacing) / 2;
        ProfileBox.Width = Math.Clamp(column, 90, 200);
        ReedSolomonBox.Width = Math.Clamp(column, 90, 136);   // "Fountain 20%" whole
        TimeoutBox.Width = Math.Clamp(column, 90, 120);
        SpeedBox.Width = Math.Clamp(column, 90, 150);
        LevelStepBox.MinWidth = Math.Clamp(column, 90, 200);
    }

    public SendPage()
    {
        InitializeComponent();
        PreviewGrid.SizeChanged += (_, _) => FitToColumns();
        _updating = true;
        ModeBox.ItemsSource = Modes.Select(m => m.ToString()).ToList();
        BandwidthBox.ItemsSource = new[] { "2.2 kHz", "2.5 kHz" };
        QamBox.ItemsSource = Qams.Select(q => q.ToString()).ToList();
        InterleaveBox.ItemsSource = new[] { "Long", "Short" };
        ProtectionBox.ItemsSource = new[] { "High", "Low" };
        ReedSolomonBox.ItemsSource = RepairChoices().ToArray();
        SpeedBox.ItemsSource = SpeedChoices().ToList();
        TargetBox.ItemsSource = TargetTimes.Select(Clock).ToList();
        TimeoutBox.ItemsSource = Timeouts.Select(t => t == 0 ? "None" : Clock(t)).ToList();
        LeadInBox.ItemsSource = LeadIns.Select(l => $"{l:0.0#} s").ToList();

        var settings = AppSettings.Current;
        TakeMode(settings.Mode);
        ShowSendSettings(settings.SendSettings ?? SendProfile.NetRepeater);
        FillProfiles();
        (settings.SendFormat switch
        {
            PictureFormat.Jpeg => JpegButton,
            PictureFormat.Avif => AvifButton,
            _ => Jpeg2000Button,
        }).IsChecked = true;
        SizeSlider.Value = 640;
        QualitySlider.Value = 50;
        ShowSliderTexts();
        ShowManualControls();
        AnalogModeBox.ItemsSource = SstvModes.All.Select(m => $"{m.Name}  ({m.Width} × {m.Height}, {Clock((int)Math.Ceiling(SstvEncoder.Duration(m).TotalSeconds))})").ToList();
        AnalogModeBox.SelectedIndex = Math.Max(0, SstvModes.All.ToList().FindIndex(m => m.Mode == settings.AnalogMode));
        (settings.AnalogWhole ? WholeButton : FillButton).IsChecked = true;
        AnalogCwBox.IsChecked = settings.AnalogCw;
        DigitalCwBox.IsChecked = settings.DigitalCw;
        HybridSpeedBox.ItemsSource = HybridMode.Speeds.Select(m => m.Details).ToList();
        HybridSpeedBox.SelectedIndex = Math.Max(0, HybridMode.Speeds.ToList().FindIndex(m => m.Id == settings.HybridSpeed));
        HybridCwBox.IsChecked = settings.HybridCw;
        HybridVideoIdBox.IsChecked = settings.HybridVideoId;
        ModeButton(settings.Mode).IsChecked = true;
        ShowSendAs();
        _updating = false;
        // Each radio button reports being switched on and off; only the one switched on counts
        // (the other is still on for a moment while the switch happens).
        _template = TemplateStore.Find(settings.TemplateName);
        ToBox.Text = settings.TemplateTo;
        NameBox.Text = settings.TemplateToName;
        RstBox.Text = settings.TemplateRst;
        QsyBox.Text = settings.TemplateQsy;
        FreqBox.Text = settings.TemplateFreq;
        RstReceivedBox.Text = settings.ContactRstReceived;   // Dec 12, 2026: the rest of the contact (QSL details)
        GridBox.Text = settings.ContactGrid;
        CommentBox.Text = settings.ContactComment;
        ShowBandText();
        FreqBox.TextChanged += (_, _) => ShowBandText();
        ShowTemplate();
        foreach (var box in new[] { ToBox, NameBox, RstBox, QsyBox, FreqBox, RstReceivedBox, GridBox, CommentBox })
            box.TextChanged += (_, _) => { if (!_updating) { _fieldsTimer.Stop(); _fieldsTimer.Start(); } };
        RFpix.Logbook.Contact.Changed += by => { if (by != this) Dispatcher.UIThread.Post(ShowContact); };   // Log QSO, a picture heard, Log
        ReceivePage.LastPictureChanged += () => Dispatcher.UIThread.Post(ShowSuggestion);
        _qslClock.Tick += (_, _) => ShowQslTime();
        ShowSuggestion();
        ReceivedFlyout.Opening += (_, _) => BuildReceivedTiles();   // SendPage.Received.cs
        SendSupport.GalleryChanged += () => Dispatcher.UIThread.Post(() => { if (ReceivedField.IsVisible) FillReceivedChoices(); });
        _fieldsTimer.Tick += (_, _) => { _fieldsTimer.Stop(); OnFieldsChanged(); };
        foreach (var mode in Enum.GetValues<PictureMode>())
        {
            var button = ModeButton(mode);
            button.IsCheckedChanged += (_, _) => { if (button.IsChecked == true) OnSendAsChanged(mode); };
        }
        AppSettings.ModeChanged += () => Dispatcher.UIThread.Post(ShowMode);   // picked here or on the Receive tab
        AppSettings.ShowRepeaterChanged += () => Dispatcher.UIThread.Post(() => { ShowSendAs(); Refit(auto: true); });   // Settings > Operator
        HybridSpeedBox.SelectionChanged += (_, _) => OnHybridChanged();
        HybridCwBox.IsCheckedChanged += (_, _) => OnHybridChanged();
        HybridVideoIdBox.IsCheckedChanged += (_, _) => OnHybridChanged();
        AnalogModeBox.SelectionChanged += (_, _) => OnAnalogChanged();
        // Fill and Whole: each acts only when it's the one switched on (as for Digital and Analog).
        FillButton.IsCheckedChanged += (_, _) => { if (FillButton.IsChecked == true) OnAnalogChanged(); };
        WholeButton.IsCheckedChanged += (_, _) => { if (WholeButton.IsChecked == true) OnAnalogChanged(); };
        AnalogCwBox.IsCheckedChanged += (_, _) => OnAnalogChanged();
        DigitalCwBox.IsCheckedChanged += (_, _) =>
        {
            if (_updating) return;
            AppSettings.Current.DigitalCw = DigitalCwBox.IsChecked == true;
            AppSettings.Current.Save();
            if (!_analog) Refit(auto: true);   // the CW adds a few seconds: the time box, and a repeater's time-out
        };

        _refitTimer.Tick += (_, _) => { _refitTimer.Stop(); Refit(auto: false); };
        SentAdjustCanvas.SizeChanged += (_, _) => ShowAdjustSelection();
        // handledEventsToo: a box on the page (a text box takes dragged text) mustn't keep a
        // dropped picture from reaching the page.
        AddHandler(DragDrop.DragOverEvent, OnDragOver, handledEventsToo: true);
        AddHandler(DragDrop.DropEvent, OnDrop, handledEventsToo: true);
        // Callsign, level, sound output and keying are set elsewhere too: show them
        // as they are whenever this tab appears.
        AppSettings.TransmitLevelChanged += ShowShared;   // the level moved on the other page
        ShowShared();
    }

    private static string Clock(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

    // ---- the overlay template ----

    private TemplateFields Fields() => new(SendSupport.Callsign, (ToBox.Text ?? "").Trim().ToUpperInvariant(),
                                           (NameBox.Text ?? "").Trim(), (RstBox.Text ?? "").Trim(), DateTime.Now,
                                           AppSettings.Current.GridSquare ?? "", Layout?.UsesReceivedPicture == true ? _received : null,
                                           Qsy: (QsyBox.Text ?? "").Trim(),
                                           Freq: FrequencyMHz is double mhz ? TemplateFields.FreqText(mhz) : "",
                                           Band: FrequencyMHz is double m ? RFpix.Logbook.Bands.For(m) ?? "" : "", Mode: ModeName(),
                                           RstReceived: (RstReceivedBox.Text ?? "").Trim(), Grid: (GridBox.Text ?? "").Trim(),
                                           Comment: (CommentBox.Text ?? "").Trim());

    /// <summary>Draws the template on a picture (null if there's no template).</summary>
    private Func<DecodedPicture, DecodedPicture>? Decorator()
    {
        if (Layout is not { } chosen) return null;   // as adjusted on As sent for this picture, if it was (0.9.0)
        var t = TemplateArrangement.WithTexts(AppSettings.Current, chosen);   // with the Send tab's texts (0.9.0)
        var fields = Fields();
        return p => OverlayRenderer.Draw(p, t, fields);
    }

    private void ShowTemplate()
    {
        var settings = AppSettings.Current;
        var favourites = TemplateArrangement.FavouritesOf(TemplateArrangement.Ordered(settings), settings);
        BuildFavourites(favourites);
        // The name only for a template that isn't one of the favourites (they show which is ticked).
        TemplateText.IsVisible = !_qsl && _template is not null && !favourites.Any(f => f.Name == _template.Name);
        TemplateText.Text = _template is null ? "" : $"Template: {_template.Name}";
        BuildTexts();
        var codes = Layout is null ? new HashSet<string>() : TemplateArrangement.WithTexts(settings, Layout).Codes();
        // A QSL card (Dec 12, 2026): the whole contact, for the card and the log, kept in step with Log QSO.
        ToField.IsVisible = _qsl || codes.Contains("%to");
        NameField.IsVisible = _qsl || codes.Contains("%name");
        RstField.IsVisible = _qsl || codes.Contains("%rst");
        RstReceivedField.IsVisible = GridField.IsVisible = CommentField.IsVisible = QslTimeText.IsVisible = _qsl;
        ToLabel.Text = _qsl ? "Call" : "To";
        RstLabel.Text = _qsl ? "RST sent" : "RST";
        if (_qsl) { ShowQslTime(); _qslClock.Start(); } else _qslClock.Stop();
        QsyField.IsVisible = codes.Contains("%qsy");
        bool wasFreq = FreqField.IsVisible;
        FreqField.IsVisible = NeedsFrequency;
        if (FreqField.IsVisible && !wasFreq) _ = FillFrequencyAsync();
        ReceivedField.IsVisible = _template?.UsesReceivedPicture == true;
        if (ReceivedField.IsVisible) FillReceivedChoices();
        UpdateAdjustCanvas();
    }

    // ---- a template's received picture: SendPage.Received.cs ----

    private async void OnTemplateClick(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not Window owner) return;
        var picker = new TemplatePickerWindow(_original, _template?.Name, Fields());
        var chosen = await picker.ShowDialog<string?>(owner);
        // Cancelled while sending a QSL card: the card, read again (it may have been changed in the QSL Card Editor).
        if (chosen is null && _qsl)
        {
            if (QslCards.All().Count > 0) UseQsl(); else UseTemplate(null);
            return;
        }
        // Cancelled: the same template, read again (it may have been changed in the editor, or deleted).
        chosen ??= AppSettings.Current.TemplateName ?? "";   // (the editor may have renamed it)
        UseTemplate(chosen.Length == 0 ? null : TemplateStore.Find(chosen));
    }

    private void UseTemplate(OverlayTemplate? template)
    {
        _qsl = false;          // a template (or none): the picture opened again, not the QSL card
        _qslPicture = null;
        _template = template;
        ResetAdjustments();
        AppSettings.Current.TemplateName = _template?.Name;
        AppSettings.Current.Save();
        ShowTemplate();
        Refit(auto: true);
    }

    // ---- favourites and the template's own text boxes (0.9.0) ----

    /// <summary>None and the five favourites, as one choice; right-click a favourite to change its label.</summary>
    private void BuildFavourites(List<OverlayTemplate> favourites)
    {
        FavouritesPanel.Children.Clear();
        FavouritesPanel.Children.Add(FavouriteButton(null, "None", "Send the picture as it is"));
        foreach (var t in favourites)
            FavouritesPanel.Children.Add(FavouriteButton(t, TemplateArrangement.Label(AppSettings.Current, t),
                $"{t.Name}. Right-click to change its label; put your favorites in order with Template…"));
        AddQslButton();   // 0.9.0
    }

    private RadioButton FavouriteButton(OverlayTemplate? t, string label, string tip)
    {
        var button = new RadioButton { Content = label, GroupName = "TemplateFavourites", IsChecked = !_qsl && t?.Name == _template?.Name };
        ToolTip.SetTip(button, tip);
        button.IsCheckedChanged += (_, _) =>
        {
            // After this event: choosing rebuilds the row, this button included.
            if (button.IsChecked == true && (_qsl || t?.Name != _template?.Name))
                Avalonia.Threading.Dispatcher.UIThread.Post(() => UseTemplate(t is null ? null : TemplateStore.Find(t.Name)));
        };
        if (t is not null)
        {
            var rename = new MenuItem { Header = "Rename…" };
            rename.Click += async (_, _) =>
            {
                if (TopLevel.GetTopLevel(this) is not Window owner) return;
                string? label2 = await TextPromptWindow.Ask(owner, "Favorite's label",
                    $"The label on the button for \"{t.Name}\" (up to {TemplateArrangement.LabelLength} characters):",
                    TemplateArrangement.Label(AppSettings.Current, t), TemplateArrangement.LabelLength);
                if (label2 is null) return;
                try { TemplateArrangement.SetLabel(AppSettings.Current, t, label2); }
                catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException) { }
                AppSettings.Current.Save();
                ShowTemplate();
            };
            button.ContextMenu = new ContextMenu { Items = { rename } };
        }
        return button;
    }

    /// <summary>A box for each of the template's texts marked "Change on the Send tab", with ↺ to put its own back.</summary>
    private void BuildTexts()
    {
        TextsPanel.Children.Clear();
        if (_template is not { } t) return;
        foreach (var (index, item) in TemplateArrangement.SendTabItems(t))
        {
            var box = new TextBox { Width = 180, Text = TemplateArrangement.Text(AppSettings.Current, t, index) };
            box.TextChanged += (_, _) =>
            {
                if (_updating) return;
                TemplateArrangement.SetText(AppSettings.Current, t, index, box.Text ?? "");
                _fieldsTimer.Stop();
                _fieldsTimer.Start();   // saved, and the picture drawn again, when typing pauses
            };
            var reset = new Button { Content = "↺", Padding = new Thickness(6, 2) };
            ToolTip.SetTip(reset, $"Put the template's own text back (\"{item.Text}\")");
            reset.Click += (_, _) => box.Text = item.Text;
            TextsPanel.Children.Add(new StackPanel
            {
                Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6,
                Children = { new TextBlock { Text = string.IsNullOrWhiteSpace(item.SendTabName) ? "Text" : item.SendTabName, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center }, box, reset },
            });
        }
    }

    // The To, Name, RST or Listening on box changed (and typing has paused): keep it, and fit again.
    private void OnFieldsChanged()
    {
        AppSettings.Current.TemplateQsy = (QsyBox.Text ?? "").Trim();
        AppSettings.Current.TemplateFreq = (FreqBox.Text ?? "").Trim();
        AppSettings.Current.Save();
        // The contact (Dec 12, 2026): shared with Log QSO, which shows the change.
        RFpix.Logbook.Contact.Set(this, call: ToBox.Text, name: NameBox.Text, rstSent: RstBox.Text, rstReceived: RstReceivedBox.Text,
                                  grid: GridBox.Text, comment: CommentBox.Text, last: ReceivePage.Latest);
        ShowSuggestion();
        if (Layout is not null) Refit(auto: true);
    }

    // ---- the contact (Dec 12, 2026): shown here and in Log QSO, kept in step ----

    private readonly DispatcherTimer _qslClock = new() { Interval = TimeSpan.FromSeconds(10) };

    /// <summary>The contact changed elsewhere (Log QSO, a picture heard, Log clearing it): its boxes, and the card, again.</summary>
    private void ShowContact()
    {
        _updating = true;
        ToBox.Text = RFpix.Logbook.Contact.Call;
        NameBox.Text = RFpix.Logbook.Contact.Name;
        RstBox.Text = RFpix.Logbook.Contact.RstSent;
        RstReceivedBox.Text = RFpix.Logbook.Contact.RstReceived;
        GridBox.Text = RFpix.Logbook.Contact.Grid;
        CommentBox.Text = RFpix.Logbook.Contact.Comment;
        _updating = false;
        ShowSuggestion();
        if (Layout is not null) Refit(auto: true);
    }

    private void ShowQslTime() =>
        QslTimeText.Text = $"On the card: {DateTime.UtcNow:HHmm} UTC (when it goes out)";

    /// <summary>The suggested report (RST sent), from how the contact's last picture came through: put in the RST box if
    /// it's empty, else offered beside it.</summary>
    private string? Suggestion()
    {
        if (ReceivePage.Latest is not { Signal: { } signal } last) return null;
        string call = (ToBox.Text ?? "").Trim().ToUpperInvariant();
        if (call.Length == 0 || call != last.Call.Trim().ToUpperInvariant()) return null;   // only for the contact's own picture
        return RFpix.Logbook.Reports.Suggest(signal, AppSettings.Current.ReportStyle);
    }

    private void ShowSuggestion()
    {
        string? suggested = Suggestion();
        if (suggested is not null && (RstBox.Text ?? "").Trim().Length == 0 && RstField.IsVisible)
        {
            RstBox.Text = suggested;   // (its own change keeps it, and draws the picture again)
        }
        string now = (RstBox.Text ?? "").Trim();
        SuggestButton.IsVisible = suggested is not null && suggested != now;
        SuggestButton.Content = suggested is null ? "" : $"↺ {suggested}";
        ToolTip.SetTip(SuggestButton, suggested is null ? null :
            $"Suggested from how {ReceivePage.Latest!.Call}'s last picture came through: click to use it. RSV (Readability, Signal, Video), " +
            "P (the picture, P5 perfect) or both: Settings > Logging.");
    }

    private void OnSuggestClick(object? sender, RoutedEventArgs e)
    {
        if (Suggestion() is { } suggested) RstBox.Text = suggested;
    }

    // ---- format, size and quality ----

    private PictureFormat CurrentFormat =>
        JpegButton.IsChecked == true ? PictureFormat.Jpeg : AvifButton.IsChecked == true ? PictureFormat.Avif : PictureFormat.Jpeg2000;


    private void OnFormatChanged(object? sender, RoutedEventArgs e)
    {
        if (_updating || sender is RadioButton { IsChecked: not true }) return;   // only the one switched on
        AppSettings.Current.SendFormat = CurrentFormat;
        AppSettings.Current.Save();
        Refit(auto: true);
    }

    /// <summary>Size and quality can be moved once there's a picture.</summary>
    private void ShowManualControls()
    {
        bool picture = _original is not null;
        SizeSlider.IsEnabled = QualitySlider.IsEnabled = picture;
        foreach (var preset in PresetPanel.Children) preset.IsEnabled = picture;
    }

    private void OnManualSliderChanged(object? sender, Avalonia.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (SizeText is null || QualityText is null) return;   // still being built
        ShowSliderTexts();
        if (_updating || _original is null) return;
        _refitTimer.Stop();   // wait until the slider has stopped moving
        _refitTimer.Start();
    }

    private void ShowSliderTexts()
    {
        int side = (int)Math.Round(SizeSlider.Value);
        SizeText.Text = _original is null ? $"{side} px" : SizeLabel(side);
        QualityText.Text = $"{QualitySlider.Value:0}";
    }

    /// <summary>"640 × 480": the picture's size with this longer side.</summary>
    private string SizeLabel(int longSide)
    {
        if (_original is null) return "";
        var (w, h) = PictureScaler.FitLongSide(_original.Width, _original.Height, longSide);
        return $"{w} × {h}";
    }

    /// <summary>Size buttons for the sizes this picture can be made (never larger than it is).</summary>
    private void FillPresets()
    {
        PresetPanel.Children.Clear();
        if (_original is null) return;
        int longest = Math.Max(_original.Width, _original.Height);
        foreach (int side in PresetSides.Where(s => s < longest).Append(Math.Min(longest, MaxManualSide)).Distinct())
        {
            var button = new Button
            {
                Content = SizeLabel(side), FontSize = 12, Padding = new Thickness(6, 2), Margin = new Thickness(0, 0, 4, 4),
                Tag = side,
            };
            button.Click += (_, _) => SizeSlider.Value = side;
            PresetPanel.Children.Add(button);
        }
    }

    // ---- opening a picture ----

    private async void OnOpenClick(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        IStorageFolder? start = null;
        if (AppSettings.Current.LastPictureFolder is { } folder)
        {
            try { start = await top.StorageProvider.TryGetFolderFromPathAsync(folder); } catch { }
        }
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open a picture to send",
            AllowMultiple = false,
            SuggestedStartLocation = start,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Pictures")
                {
                    Patterns = new[] { "*.jpg", "*.jpeg", "*.png", "*.bmp", "*.gif", "*.tif", "*.tiff", "*.webp",
                                       "*.heic", "*.heif", "*.avif", "*.jp2", "*.j2k" },
                },
                FilePickerFileTypes.All,
            },
        });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path) await OpenAsync(path);
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        // Only files are this page's business: dragged text is left to the box under it.
        if (!e.Data.Contains(DataFormats.Files)) return;
        e.DragEffects = _sending is null ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        if (_sending is not null || !e.Data.Contains(DataFormats.Files)) return;
        e.Handled = true;
        var path = e.Data.GetFiles()?.Select(f => f.TryGetLocalPath()).FirstOrDefault(p => p is not null);
        if (path is not null) await OpenAsync(path);
    }

    private const string AlreadySending = "RFpix is already transmitting (a request or a fix for missing pieces). Wait for it to finish.";

    /// <summary>Opens a picture, ready to fit and send (the Gallery's "Send this picture").</summary>
    public Task OpenPictureAsync(string path) => OpenAsync(path);

    private async Task OpenAsync(string path)
    {
        ShowStatus($"Opening {Path.GetFileName(path)}…", problem: false);
        DecodedPicture picture, onScreen;
        try
        {
            // The full picture is kept for fitting; the Original box shows a copy no bigger than
            // the screen needs (a 4096-pixel photo is slow to redraw in a small box).
            (picture, onScreen) = await Task.Run(() =>
            {
                var full = Pictures.Load(path);
                var (w, h) = PictureScaler.FitLongSide(full.Width, full.Height, OnScreenSide);
                return (full, PictureScaler.Resize(full, w, h));
            });
        }
        catch (Exception ex) when (ex is PictureException or IOException or UnauthorizedAccessException)
        {
            ShowStatus(ex is PictureException ? $"{Path.GetFileName(path)}: {ex.Message}"
                                              : $"Couldn't open {Path.GetFileName(path)}: {ex.Message}", problem: true);
            return;
        }

        _original = picture;
        _baseName = PictureFitter.BaseName(path);
        ResetAdjustments();   // a new picture: the template's own layout again
        AppSettings.Current.LastPictureFolder = Path.GetDirectoryName(path);
        AppSettings.Current.Save();

        long bytes = 0;
        try { bytes = new FileInfo(path).Length; } catch (IOException) { }
        FileText.Text = $"{Path.GetFileName(path)}  ·  {picture.Width} × {picture.Height}  ·  {Kilobytes(bytes)}";
        DropHint.Text = "or drag another picture onto the page";
        var old = OriginalImage.Source as IDisposable;
        OriginalImage.Source = OriginalZoomImage.Source = Bitmaps.From(onScreen);
        old?.Dispose();

        _updating = true;
        SizeSlider.Minimum = Math.Min(PictureFitter.MinLongSide, Math.Max(picture.Width, picture.Height));
        SizeSlider.Maximum = Math.Min(Math.Max(picture.Width, picture.Height), MaxManualSide);
        FillPresets();
        _updating = false;
        ShowSliderTexts();
        ShowManualControls();
        ZoomBox.IsEnabled = !_analog;
        ShowStatus("", problem: false);
        Refit(auto: true);
    }

    private static string Kilobytes(long bytes) => bytes >= 1_000_000 ? $"{bytes / 1e6:0.0} MB" : $"{bytes / 1e3:0.0} kB";

    // ---- fitting ----

    /// <summary>Fits the picture again (in the background), and shows the result: automatically,
    /// or (<paramref name="auto"/> false) at the size and quality the sliders show.</summary>
    private async void Refit(bool auto)
    {
        _refitTimer.Stop();
        if (_analog) { ShowAnalog(); return; }
        if (Source is not { } original) { ShowNothingToSend(); return; }   // the picture opened, a QSL card, or a template on black
        _fitting?.Cancel();
        var cancel = new CancellationTokenSource();
        _fitting = cancel;
        int number = ++_fitNumber;

        var chosen = SendingSettings();
        // Fit to the chosen time, shortened if the whole transmission must stay inside a repeater's time-out.
        var profile = chosen with { TargetSeconds = chosen.FittingSeconds(ExtraTime) };
        var format = CurrentFormat;
        int side = (int)Math.Round(SizeSlider.Value), quality = (int)Math.Round(QualitySlider.Value);
        string name = PictureName;
        var decorate = Decorator();
        SendButton.IsEnabled = _sending is not null;   // Stop stays usable while sending
        SaveButton.IsEnabled = false;
        EstimateBorder.Background = WaitingBrush;
        EstimateText.ClearValue(TextBlock.ForegroundProperty);
        EstimateDetail.ClearValue(TextBlock.ForegroundProperty);
        EstimateText.Text = "Fitting…";
        EstimateDetail.Text = auto ? "Finding the best size and quality" : "Making the picture";
        EstimateDetail.IsVisible = true;   // (hidden for an analog picture with no repeater line)

        try
        {
            // A newer change (a slider moved again, say) cancels this fit part-way. That's
            // caught inside the background work and comes back as "nothing", so the
            // cancelling never leaves it as an error (the Visual Studio debugger stops on
            // one that does, even though it's expected).
            var result = await Task.Run(() =>
            {
                try
                {
                    var f = auto ? _fitter.Auto(original, name, format, profile, cancel.Token, decorate)
                                 : _fitter.Manual(original, name, format, profile, side, quality, decorate);
                    if (cancel.IsCancellationRequested) return null;
                    return ((FittedPicture, DecodedPicture)?)(f, Pictures.Decode(f.File));   // what the receiver will see
                }
                catch (OperationCanceledException)
                {
                    return null;
                }
            });
            // Cancelled, or something changed meanwhile: a newer fit is coming.
            if (result is not { } done || number != _fitNumber) return;
            ShowFitted(done.Item1, done.Item2);
        }
        catch (Exception ex)
        {
            if (number != _fitNumber) return;
            EstimateText.Text = "Couldn't fit";
            EstimateDetail.Text = ex is PictureException ? ex.Message : $"Something went wrong making the picture: {ex.Message}";
        }
        finally
        {
            if (_fitting == cancel) _fitting = null;
            cancel.Dispose();
        }
    }

    /// <summary>No picture and no template (a template on black was showing, say, and None was picked): As sent goes
    /// back to "Open a picture to send" and there's nothing to send.</summary>
    private void ShowNothingToSend()
    {
        _fitting?.Cancel();
        ++_fitNumber;   // a fit still running is no longer wanted
        _fitted = null;
        _analogPicture = null;
        var old = SentImage.Source as IDisposable;
        SentImage.Source = SentZoomImage.Source = null;
        old?.Dispose();
        NoPictureText.IsVisible = true;
        SentLabel.Text = "As sent";
        EstimateBorder.Background = WaitingBrush;   // the grey it starts with
        EstimateText.ClearValue(TextBlock.ForegroundProperty);
        EstimateText.Text = "–";
        EstimateDetail.Text = "";
        SendButton.IsEnabled = _sending is not null;
        SaveButton.IsEnabled = false;
        UpdateAdjustCanvas();
    }

    private void ShowFitted(FittedPicture fitted, DecodedPicture preview)
    {
        _fitted = fitted;
        var old = SentImage.Source as IDisposable;
        SentImage.Source = SentZoomImage.Source = Bitmaps.From(preview);
        old?.Dispose();
        NoPictureText.IsVisible = false;
        SentShown(preview.Width, preview.Height);
        SentLabel.Text = $"As sent: {fitted.Picture.Width} × {fitted.Picture.Height}  ·  {Kilobytes(fitted.File.Length)}  ·  {fitted.Format.DisplayName()}";
        ApplyZoom();

        if (fitted.Automatic)
        {
            // Show what Auto picked (and start Manual from there).
            _updating = true;
            SizeSlider.Value = Math.Clamp(Math.Max(fitted.Picture.Width, fitted.Picture.Height), SizeSlider.Minimum, SizeSlider.Maximum);
            QualitySlider.Value = fitted.Quality;
            _updating = false;
            ShowSliderTexts();
        }

        int seconds = (int)Math.Ceiling(fitted.Duration.TotalSeconds);
        string target = Clock(fitted.Profile.TargetSeconds);
        string sent = $"{Kilobytes(fitted.SendData.Length)} sent";
        EstimateText.Text = $"{Clock(seconds)} on the air";
        switch (fitted.Fit)
        {
            case TimeFit.Fits:
                EstimateBorder.Background = FitsBrush;
                EstimateText.Foreground = EstimateDetail.Foreground = Brushes.White;
                EstimateDetail.Text = $"{(fitted.Automatic ? "Fitted to" : "Fits")} the {target} target  ·  {sent}";
                break;
            case TimeFit.SlightlyOver:
                EstimateBorder.Background = SlightlyOverBrush;
                EstimateText.Foreground = EstimateDetail.Foreground = DarkText;
                EstimateDetail.Text = $"A few seconds over the {target} target  ·  {sent}";
                break;
            default:
                EstimateBorder.Background = OverBrush;
                EstimateText.Foreground = EstimateDetail.Foreground = Brushes.White;
                EstimateDetail.Text = $"Over the {target} target  ·  {sent}" +
                    (fitted.Automatic ? "  ·  even the smallest version is too long for these settings"
                                      : "  ·  make it smaller or lower the quality");
                break;
        }
        var extra = ExtraTime;
        if (extra > TimeSpan.Zero)
            EstimateDetail.Text += $"\nPlus {extra.TotalSeconds:0} s of " +
                (TextTime > TimeSpan.Zero && DigitalCw ? "waterfall text and the CW ID." : DigitalCw ? "the CW ID." : "waterfall text.");

        // A repeater's time-out: the whole transmission must stay inside it.
        var p = fitted.Profile;
        if (p.TimeoutSeconds > 0)
        {
            var onAir = OnAir(fitted);
            int chosen = TargetTimes[Math.Max(0, TargetBox.SelectedIndex)];
            if (!p.FitsTimeout(onAir))
            {
                EstimateBorder.Background = OverBrush;
                EstimateText.Foreground = EstimateDetail.Foreground = Brushes.White;
                EstimateDetail.Text += $"\nOver the repeater's {Clock(p.TimeoutSeconds)} time-out ({Clock((int)Math.Ceiling(onAir.TotalSeconds))} in all): " +
                                       "it would be cut off, so it won't be sent.";
            }
            else if (p.TargetSeconds < chosen)
                EstimateDetail.Text += $"\nFitted to {Clock(p.TargetSeconds)} so the whole transmission stays inside the {Clock(p.TimeoutSeconds)} time-out.";
        }
        SendButton.IsEnabled = true;
        SaveButton.IsEnabled = _sending is null;
    }

    // ---- level (shared with the Beta Testing page) ----

    private void ShowShared()
    {
        _updating = true;
        LevelSlider.Value = Math.Clamp(Math.Round(AppSettings.Current.TransmitLevelDb), LevelSlider.Minimum, 0);
        LevelText.Text = SendSupport.LevelLabel(LevelSlider.Value);
        _gain = SendSupport.Gain(LevelSlider.Value);
        _updating = false;
        ShowProfileLevel();
    }

    private void OnLevelChanged(object? sender, Avalonia.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (LevelText is null) return;   // still being built
        LevelText.Text = SendSupport.LevelLabel(LevelSlider.Value);
        Volatile.Write(ref _gain, SendSupport.Gain(LevelSlider.Value));   // a transmission in progress follows at once
        ShowProfileLevel();
        if (_updating) return;
        AppSettings.Current.TransmitLevelDb = LevelSlider.Value;
        AppSettings.Current.Save();
        AppSettings.RaiseTransmitLevelChanged();
    }

    // ---- sending ----

    private void OnSendClick(object? sender, RoutedEventArgs e)
    {
        if (_sending is not null)   // the button says Stop
        {
            _sending.Cancel();
            ShowStatus("Stopping…", problem: false);
            return;
        }
        if (!FrequencyReady()) return;   // a card showing the frequency needs one (0.9.0)
        if (_hybrid)
        {
            SendHybrid();
            return;
        }
        if (_analog)
        {
            SendAnalog();
            return;
        }
        if (_fitted is not { } fitted) return;
        var profile = fitted.Profile;
        if (!profile.FitsTimeout(OnAir(fitted)))
        {
            ShowStatus($"This would be on the air {Clock((int)Math.Ceiling(OnAir(fitted).TotalSeconds))}, longer than the repeater's " +
                       $"{Clock(profile.TimeoutSeconds)} time-out, so the repeater would cut it off. Make the picture smaller, " +
                       "pick a shorter transmit time, or shorten the waterfall text.", problem: true);
            return;
        }
        string call = SendSupport.Callsign;
        if (_sending is not null) return;
        if (SendSupport.Problem(_output, call) is { } problem) { ShowStatus(problem, problem: true); return; }
        if (SendSupport.IsSending) { ShowStatus(AlreadySending, problem: true); return; }
        // Kept so missing pieces can be sent again if a station asks (BSR), and saved for the Gallery.
        string? notSaved = SendSupport.RecordSent(fitted, call);
        bool cw = DigitalCw;
        Transmit(() => DigitalSound(fitted, call, cw), fitted.FileName,
                 $"Sent {fitted.FileName} as {call}." + (notSaved is null ? "" : $" ({notSaved})"),
                 TimeSpan.FromSeconds(profile.LeadInSeconds), hamDrm: true, after: AfterSending);
    }

    private void SendAnalog()
    {
        ShowAnalog();   // drawn again, so a template's date and time are the sending time's
        if (_analogPicture is not { } picture) return;
        var mode = AnalogMode;
        var profile = SendingSettings();
        if (!profile.FitsTimeout(AnalogOnAir(mode)))
        {
            ShowStatus($"{mode.Name} would be on the air {Clock((int)Math.Ceiling(AnalogOnAir(mode).TotalSeconds))}, longer than the repeater's " +
                       $"{Clock(profile.TimeoutSeconds)} time-out, so the repeater would cut it off. Pick a shorter mode.", problem: true);
            return;
        }
        string call = SendSupport.Callsign;
        if (SendSupport.Problem(_output, call) is { } problem) { ShowStatus(problem, problem: true); return; }
        if (SendSupport.IsSending) { ShowStatus(AlreadySending, problem: true); return; }
        string? notSaved = SendSupport.RecordSentAnalog(picture, $"{PictureName}.jpg", mode, call);
        Transmit(AnalogSound(picture, mode), $"{PictureName} in {mode.Name}",
                 $"Sent {PictureName} in {mode.Name}." + (notSaved is null ? "" : $" ({notSaved})"),
                 TimeSpan.FromSeconds(profile.LeadInSeconds), after: AfterSending);
    }

    // CW: the callsign in Morse code, 750 Hz at 15 words per minute.
    private void OnCwClick(object? sender, RoutedEventArgs e)
    {
        string call = SendSupport.Callsign;
        Transmit(() => MorseCode.Audio(call), "your callsign in CW", $"Sent {call} in CW.");
    }

    // Tune: a steady 750 Hz tone to tune an antenna, until clicked again (Dan, Dec 11, 2026). The radio's power is the
    // operator's to set, as with WSJT-X's Tune.
    private bool _tuning;

    private void OnTuneClick(object? sender, RoutedEventArgs e)
    {
        if (_tuning) { _sending?.Cancel(); return; }   // the button says Stop
        _tuning = true;
        Transmit(() => MorseCode.Tune(MorseCode.TuneLimit), "a tuning tone",
                 $"Tune stopped by itself after {MorseCode.TuneLimit.TotalSeconds:0} seconds.");
    }

    // ID: the callsign written on the waterfall.
    private void OnIdClick(object? sender, RoutedEventArgs e)
    {
        string call = SendSupport.Callsign;
        Transmit(() => WaterfallText.Audio(call), "your callsign on the waterfall", $"Sent {call} on the waterfall.");
    }

    // WF TXT: a text of your own on the waterfall (typed in a small window).
    private async void OnWfTextClick(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not Window owner) return;
        var text = await new WaterfallTextWindow().ShowDialog<string?>(owner);
        if (string.IsNullOrWhiteSpace(text)) return;
        Transmit(() => WaterfallText.Audio(text), "your text on the waterfall", $"Sent \"{text}\" on the waterfall.");
    }

    // WF PIC: a small picture on the waterfall (chosen and previewed in a small window).
    private async void OnWfPicClick(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not Window owner) return;
        var levels = await new WaterfallPictureWindow().ShowDialog<double[][]?>(owner);
        if (levels is null || levels.Length == 0) return;
        Transmit(() => WaterfallPicture.Audio(levels), "a picture on the waterfall", "Sent the picture on the waterfall.");
    }

    /// <summary>Sends a sound (a picture, CW or ID). Send becomes Stop meanwhile, and the
    /// buttons that would start another sending are off.</summary>
    /// <summary>How long a picture keeps the transmitter on: lead-in, waterfall text, picture and tail.</summary>
    private TimeSpan OnAir(FittedPicture fitted) => fitted.Duration + fitted.Profile.Overhead(ExtraTime);

    /// <summary>Digital: the callsign in CW after the picture is ticked (and there's a callsign to send).</summary>
    private bool DigitalCw => DigitalCwBox.IsChecked == true && SendSupport.Callsign.Length > 0;

    /// <summary>What a digital picture adds to its time on the air: the waterfall text and, if ticked, the CW ID.</summary>
    private TimeSpan ExtraTime => TextTime + (DigitalCw ? MorseCode.AfterPictureTime(SendSupport.Callsign) : TimeSpan.Zero);

    /// <summary>A digital picture's whole sound: the waterfall text around it, then the CW ID if <paramref name="cw"/>.</summary>
    private static float[] DigitalSound(FittedPicture fitted, string call, bool cw)
    {
        var sound = SendSupport.WithWaterfallText(fitted.Audio(call));
        return cw ? MorseCode.AfterPicture(sound, call) : sound;
    }

    /// <param name="after">Run once it has gone out (not if it was stopped): a QSL card offers Log QSO.</param>
    private async void Transmit(Func<float[]> makeSound, string what, string done, TimeSpan? leadIn = null, bool hamDrm = false,
                                Action? after = null)
    {
        if (_sending is not null) { _tuning = false; return; }
        if (SendSupport.Problem(_output, SendSupport.Callsign) is { } problem) { _tuning = false; ShowStatus(problem, problem: true); return; }
        if (SendSupport.IsSending) { _tuning = false; ShowStatus(AlreadySending, problem: true); return; }

        _sending = new CancellationTokenSource();
        var cancel = _sending.Token;
        SendButton.Content = "Stop";
        SendButton.IsEnabled = true;
        SaveButton.IsEnabled = OpenButton.IsEnabled = CwButton.IsEnabled = IdButton.IsEnabled = LevelCheckButton.IsEnabled = LevelAgainButton.IsEnabled = false;
        // Tune becomes Stop while it tunes; off while anything else is sent.
        TuneButton.Content = _tuning ? "Stop" : "Tune";
        TuneButton.IsEnabled = _tuning;
        AnalogButton.IsEnabled = DrmButton.IsEnabled = FmButton.IsEnabled = HybridButton.IsEnabled = false;   // not while sending
        WfTextButton.IsEnabled = WfPicButton.IsEnabled = false;
        Progress.Value = 0;
        Progress.IsVisible = true;
        try
        {
            await SendSupport.SendSoundAsync(makeSound, what, _output,
                () => Volatile.Read(ref _gain), m => ShowStatus(m, problem: false),
                new Progress<double>(f => Progress.Value = f), cancel, leadIn, hamDrm);
            ShowStatus(done, problem: false);
            after?.Invoke();
        }
        catch (OperationCanceledException)
        {
            ShowStatus(_tuning ? "Tune stopped. The transmitter is released." : "Stopped. The transmitter is released.", problem: false);
        }
        catch (Exception ex) when (ex is AudioException or RadioException)
        {
            ShowStatus(ex.Message, problem: true);
        }
        finally
        {
            _sending.Dispose();
            _sending = null;
            SendButton.Content = "Send";
            SendButton.IsEnabled = _analog ? _analogPicture is not null : _fitted is not null && _fitting is null;
            SaveButton.IsEnabled = SendButton.IsEnabled;
            OpenButton.IsEnabled = CwButton.IsEnabled = IdButton.IsEnabled = LevelCheckButton.IsEnabled = LevelAgainButton.IsEnabled = true;
            _tuning = false;
            TuneButton.Content = "Tune";
            TuneButton.IsEnabled = true;
            AnalogButton.IsEnabled = DrmButton.IsEnabled = FmButton.IsEnabled = HybridButton.IsEnabled = true;
            WfTextButton.IsEnabled = WfPicButton.IsEnabled = true;
            Progress.IsVisible = false;
        }
    }

    private async void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        if (!_analog && _fitted is null || _analog && _analogPicture is null) return;
        var fitted = _fitted;
        var analogPicture = _analogPicture;
        var analogMode = AnalogMode;
        bool analog = _analog;
        var hybridSound = _hybrid && analogPicture is not null ? HybridSound(analogPicture, HybridSpeed) : null;
        string call = SendSupport.Callsign;
        bool cw = DigitalCw;
        if (call.Length == 0) { ShowStatus("Set your callsign in Settings (Operator tab) first: it's sent with the transmission.", problem: true); return; }

        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save the transmission as a sound file",
            SuggestedFileName = $"{PictureName}.wav",
            DefaultExtension = "wav",
            FileTypeChoices = new[] { new FilePickerFileType("WAV sound file") { Patterns = new[] { "*.wav" } } },
        });
        if (file?.TryGetLocalPath() is not { } path) return;

        try
        {
            ShowStatus("Making the sound file…", problem: false);
            await SendSupport.SaveSoundAsync(hybridSound ?? (analog ? AnalogSound(analogPicture!, analogMode)
                                                    : () => DigitalSound(fitted!, call, cw)),
                                             path, SendSupport.Gain(LevelSlider.Value));
            ShowStatus($"Saved {Path.GetFileName(path)}.", problem: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowStatus($"Couldn't save the sound file: {ex.Message}", problem: true);
        }
    }

    private void ShowStatus(string message, bool problem) => StatusLine.Show(StatusText, message, problem, "Send");

    public void Dispose()
    {
        AppSettings.TransmitLevelChanged -= ShowShared;
        _refitTimer.Stop();
        _fieldsTimer.Stop();
        _fitting?.Cancel();
        _sending?.Cancel();   // closing RFpix mid-send: stop (Transmission un-keys)
        _output.Dispose();
    }
}
