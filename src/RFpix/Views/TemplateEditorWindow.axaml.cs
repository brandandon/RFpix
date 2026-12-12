// TemplateEditorWindow.axaml.cs - the code half of the template editor.
//
// What happens here:
//   1. The template is drawn on a picture (yours, or a sample) at an analog or a digital
//      picture's size, exactly as it would go out (OverlayRenderer), and shown on the left.
//   2. Clicking the picture chooses the topmost item there; dragging moves it; dragging the
//      square at any of its four corners resizes it (0.9.0: all four, so an item against an edge
//      grows from the side with room). Positions are kept as shares of the picture, so the
//      template fits any size.
//   3. The chosen item's settings are made on the right, for its kind: text, box, logo, border,
//      received picture.
//      Every change draws the preview again.
//   4. Save keeps it in Documents\RFpix\Templates. RFpix's own templates can't be changed:
//      they open as a copy ("Copy of ...") to save under a name of your own.
//   5. A QSL card (0.9.0) opens in a QSL mode: shown on its own background at 1280 x 992 (QslCards), with a
//      dashed line marking the safe area, the background's picture, colour and zoom on the right, and
//      "Move the background" to drag the picture into place. Saved in Templates\QSL cards (up to four).

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using RFpix.Imaging;
using RFpix.Templates;

namespace RFpix.Views;

public partial class TemplateEditorWindow : Window
{
    private static readonly string[] Fonts =
        { "Arial", "Arial Black", "Segoe UI", "Verdana", "Tahoma", "Trebuchet MS", "Impact", "Georgia", "Times New Roman", "Courier New", "Comic Sans MS" };
    private static readonly (string Name, string Hex)[] Swatches =
    {
        ("White", "#FFFFFF"), ("Black", "#000000"), ("Yellow", "#FFE14D"), ("Orange", "#FF8C1A"),
        ("Red", "#E53935"), ("Green", "#43A047"), ("Cyan", "#26C6DA"), ("Blue", "#1E63D6"),
    };

    private readonly OverlayTemplate _template;   // the one being edited (a copy for RFpix's own)
    private DecodedPicture _source;               // the picture it's shown on (a QSL card: its own background)
    private readonly bool _qsl;                   // a QSL card (0.9.0)
    private ToggleButton? _moveBackground;        // QSL: dragging moves the background picture instead of the items
    private readonly TemplateFields _fields;
    private DecodedPicture? _background;          // _source at the preview size
    private OverlayItem? _selected;
    private bool _dirty, _closeArmed, _building;

    public TemplateEditorWindow() : this(null, TemplatePickerWindow.SamplePicture(640, 480),
                                         TemplateFields.Sample(null, null)) { }

    /// <param name="template">The template to change (RFpix's own: a copy is made), or null for a new one.</param>
    public TemplateEditorWindow(OverlayTemplate? template, DecodedPicture picture, TemplateFields fields)
    {
        InitializeComponent();
        _template = template is null ? new OverlayTemplate { Name = "My template" }
                  : template.BuiltIn ? template.Copy($"Copy of {template.Name}")
                  : template;
        _qsl = _template.Qsl;
        _source = _qsl ? QslCards.Background(_template) : picture;
        _fields = fields with { Preview = true };   // a received-picture box shows even with none chosen
        NameBox.Text = _template.Name;
        NameBox.TextChanged += (_, _) => _dirty = true;
        LabelBox.Text = _template.ShortLabel;
        LabelBox.TextChanged += (_, _) =>
        {
            string label = (LabelBox.Text ?? "").Trim();
            _template.ShortLabel = label.Length == 0 ? null : label;
            _dirty = true;
        };
        DeleteButton.IsEnabled = _template.Path is not null;
        if (_qsl)
        {
            Title = "QSL card editor";
            LabelText.IsVisible = LabelBox.IsVisible = false;   // a card has no favourite button
            DigitalSizeButton.Content = $"Card ({QslCards.Width} × {QslCards.Height})";
            AnalogSizeButton.Content = "As a 320 × 256 analog frame";
            DigitalSizeButton.IsChecked = true;
            QslPanel.IsVisible = true;
            BuildQslPanel();
        }
        else AnalogSizeButton.IsChecked = true;
        AnalogSizeButton.IsCheckedChanged += (_, _) => { _background = null; Redraw(); };
        ItemsList.SelectionChanged += (_, _) =>
        {
            if (_building) return;
            int i = ItemsList.SelectedIndex;
            Select(i >= 0 && i < _template.Items.Count ? _template.Items[i] : null);
        };
        PreviewHost.PointerPressed += OnPreviewPressed;
        PreviewHost.PointerMoved += OnPreviewMoved;
        PreviewHost.PointerReleased += OnPreviewReleased;
        PreviewHost.SizeChanged += (_, _) => ShowSelection();
        if (template?.BuiltIn == true) Status($"\"{template.Name}\" comes with RFpix, so this is a copy: give it a name of your own and Save.");
        FillList();
        Select(_template.Items.LastOrDefault(i => i.Kind != OverlayKind.Border));
        Redraw();
    }

    // ---- the preview ----

    private (int W, int H) PreviewSize => AnalogSizeButton.IsChecked == true ? (320, 256)
                                        : _qsl ? (QslCards.Width, QslCards.Height) : (1280, 960);

    private void Redraw()
    {
        var (w, h) = PreviewSize;
        if (_background is null || _background.Width != w)
        {
            // The picture filling the preview frame (as analog SSTV fits it), so the template is seen at that shape.
            _background = RFpix.Analog.SstvEncoder.Fit(_source, w, h);
        }
        var drawn = OverlayRenderer.Draw(_background, _template, _fields);
        var old = PreviewImage.Source as IDisposable;
        PreviewImage.Source = Bitmaps.From(drawn);
        old?.Dispose();
        ShowSelection();
    }

    /// <summary>Where the picture is drawn in the preview box (it keeps its shape, centred).</summary>
    private Rect PictureArea()
    {
        var (w, h) = PreviewSize;
        var box = PreviewHost.Bounds;
        double scale = Math.Min(box.Width / w, box.Height / h);
        double pw = w * scale, ph = h * scale;
        return new Rect((box.Width - pw) / 2, (box.Height - ph) / 2, pw, ph);
    }

    private const double HandleSize = 12;

    private void ShowSelection()
    {
        SelectionCanvas.Children.Clear();
        var area = PictureArea();
        if (area.Width <= 0) return;
        if (_qsl)
        {
            // The safe area: text inside it shows in every mode (each trims at most about 3% of the card).
            double m = QslCards.SafeMargin;
            var safe = new Rectangle
            {
                Width = area.Width * (1 - 2 * m), Height = area.Height * (1 - 2 * m),
                Stroke = Brushes.Orange, StrokeThickness = 1, StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 6, 4 },
            };
            Canvas.SetLeft(safe, area.X + area.Width * m);
            Canvas.SetTop(safe, area.Y + area.Height * m);
            SelectionCanvas.Children.Add(safe);
        }
        if (_selected is not { } item || item.Kind == OverlayKind.Border) return;
        double x = area.X + item.X * area.Width, y = area.Y + item.Y * area.Height;
        double w = item.Width * area.Width, h = item.Height * area.Height;
        var outline = new Rectangle
        {
            Width = Math.Max(1, w), Height = Math.Max(1, h),
            Stroke = Brushes.DeepSkyBlue, StrokeThickness = 2, StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 4, 2 },
        };
        Canvas.SetLeft(outline, x);
        Canvas.SetTop(outline, y);
        SelectionCanvas.Children.Add(outline);
        foreach (var (cx, cy) in OverlayGeometry.Corners(x, y, w, h))
        {
            var handle = new Rectangle { Width = HandleSize, Height = HandleSize, Fill = Brushes.DeepSkyBlue, Stroke = Brushes.White, StrokeThickness = 1 };
            Canvas.SetLeft(handle, cx - HandleSize / 2);
            Canvas.SetTop(handle, cy - HandleSize / 2);
            SelectionCanvas.Children.Add(handle);
        }
    }

    // ---- choosing, moving and resizing with the mouse ----

    private enum DragKind { None, Move, Resize, Pan }
    private DragKind _drag;
    private OverlayCorner _corner;   // the corner being dragged, when resizing
    private Point _dragFrom;
    private (double X, double Y, double W, double H) _dragStart;

    private void OnPreviewPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(PreviewHost).Properties.IsLeftButtonPressed) return;
        var area = PictureArea();
        var p = e.GetPosition(PreviewHost);
        double fx = (p.X - area.X) / area.Width, fy = (p.Y - area.Y) / area.Height;

        // QSL card, Move the background on: dragging places the background picture.
        if (_qsl && _moveBackground?.IsChecked == true)
        {
            _drag = DragKind.Pan;
            _dragFrom = p;
            e.Pointer.Capture(PreviewHost);
            e.Handled = true;
            return;
        }
        // One of the selected item's corner squares: resize from that corner.
        if (_selected is { Kind: not OverlayKind.Border } s &&
            OverlayGeometry.CornerAt(p.X, p.Y, area.X + s.X * area.Width, area.Y + s.Y * area.Height,
                                     s.Width * area.Width, s.Height * area.Height, HandleSize) is { } corner)
        {
            _corner = corner;
            Begin(DragKind.Resize, p, s, e);
            return;
        }
        // Otherwise the topmost item under the pointer: choose it, and move it.
        var hit = _template.Items.LastOrDefault(i => i.Kind != OverlayKind.Border && !i.Off &&
                                                    fx >= i.X && fx <= i.X + i.Width && fy >= i.Y && fy <= i.Y + i.Height);
        Select(hit);
        if (hit is not null) Begin(DragKind.Move, p, hit, e);
    }

    private void Begin(DragKind kind, Point p, OverlayItem item, PointerPressedEventArgs e)
    {
        _drag = kind;
        _dragFrom = p;
        _dragStart = (item.X, item.Y, item.Width, item.Height);
        e.Pointer.Capture(PreviewHost);
        e.Handled = true;
    }

    private void OnPreviewMoved(object? sender, PointerEventArgs e)
    {
        if (_drag == DragKind.Pan)
        {
            var a = PictureArea();
            var q = e.GetPosition(PreviewHost);
            if (a.Width <= 0) return;
            QslCards.Pan(_template, (q.X - _dragFrom.X) / a.Width, (q.Y - _dragFrom.Y) / a.Height);
            _dragFrom = q;
            _dirty = true;
            RefreshBackground();
            return;
        }
        if (_drag == DragKind.None || _selected is not { } item) return;
        var area = PictureArea();
        var p = e.GetPosition(PreviewHost);
        double dx = (p.X - _dragFrom.X) / area.Width, dy = (p.Y - _dragFrom.Y) / area.Height;
        if (_drag == DragKind.Move) (item.X, item.Y) = OverlayGeometry.Moved(_dragStart, dx, dy);
        else (item.X, item.Y, item.Width, item.Height) = OverlayGeometry.Resized(_dragStart, _corner, dx, dy);
        _dirty = true;
        Redraw();
    }

    private void OnPreviewReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_drag == DragKind.None) return;
        _drag = DragKind.None;
        e.Pointer.Capture(null);
    }

    // ---- the items ----

    private void FillList()
    {
        _building = true;
        ItemsList.ItemsSource = _template.Items.Select(i => i.Describe()).ToList();
        ItemsList.SelectedIndex = _selected is null ? -1 : _template.Items.IndexOf(_selected);
        _building = false;
    }

    private void Select(OverlayItem? item)
    {
        _selected = item;
        _building = true;
        ItemsList.SelectedIndex = item is null ? -1 : _template.Items.IndexOf(item);
        _building = false;
        // A QSL card's log items (Dec 12, 2026) can't be copied or removed: switch them off instead.
        CopyItemButton.IsEnabled = RemoveItemButton.IsEnabled = item is { Locked: false };
        ToolTip.SetTip(RemoveItemButton, item is { Locked: true } ? "A log item can't be removed: untick Show it on the card instead." : null);
        BuildProperties();
        ShowSelection();
    }

    private void Add(OverlayItem item)
    {
        _template.Items.Add(item);
        _dirty = true;
        FillList();
        Select(item);
        Redraw();
    }

    private void OnAddTextClick(object? sender, RoutedEventArgs e) =>
        Add(new OverlayItem { Kind = OverlayKind.Text, X = 0.05, Y = 0.4, Width = 0.9, Height = 0.18, Text = "de %me", Size = 0.12, Shadow = true });

    private void OnAddBoxClick(object? sender, RoutedEventArgs e) =>
        Add(new OverlayItem { Kind = OverlayKind.Box, X = 0, Y = 0.85, Width = 1, Height = 0.15, Fill = "#000000", Opacity = 0.55 });

    private void OnAddCircleClick(object? sender, RoutedEventArgs e) =>
        Add(new OverlayItem { Kind = OverlayKind.Circle, X = 0.7, Y = 0.05, Width = 0.25, Height = 0.33, Fill = "#000000", Opacity = 0.55,
                              RingColor = "#FFFFFF", Thickness = 0.008 });

    private void OnAddBorderClick(object? sender, RoutedEventArgs e) =>
        Add(new OverlayItem { Kind = OverlayKind.Border, X = 0, Y = 0, Width = 1, Height = 1, Fill = "#FFFFFF", Opacity = 1, Thickness = 0.02 });

    private void OnAddReceivedClick(object? sender, RoutedEventArgs e) =>
        Add(new OverlayItem { Kind = OverlayKind.Received, X = 0.58, Y = 0.04, Width = 0.38, Height = 0.38, Opacity = 1,
                              Frame = true, Fill = "#FFFFFF", Thickness = 0.006 });

    private async void OnAddLogoClick(object? sender, RoutedEventArgs e)
    {
        var data = await ChooseLogoAsync();
        if (data is null) return;
        Add(new OverlayItem { Kind = OverlayKind.Image, X = 0.72, Y = 0.04, Width = 0.24, Height = 0.24, ImageData = data, Opacity = 1 });
    }

    /// <summary>A picture file for a logo (PNG keeps a see-through background), as kept in the template; or null.</summary>
    private async Task<string?> ChooseLogoAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Choose a logo (a PNG with a see-through background works best)",
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("Pictures") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.gif", "*.webp" } } },
        });
        if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path) return null;
        try
        {
            var bytes = await File.ReadAllBytesAsync(path);
            if (bytes.Length > 2_000_000) { Status("That logo is over 2 MB: make it smaller first (a few hundred pixels across is plenty)."); return null; }
            using var check = SkiaSharp.SKBitmap.Decode(bytes);
            if (check is null) { Status($"{System.IO.Path.GetFileName(path)} isn't a picture RFpix can use as a logo."); return null; }
            return Convert.ToBase64String(bytes);
        }
        catch (IOException ex) { Status($"Couldn't read it: {ex.Message}"); return null; }
        catch (ArgumentException) { Status($"{System.IO.Path.GetFileName(path)} isn't a picture RFpix can use as a logo."); return null; }   // SkiaSharp throws for a file it can't read
    }

    private void Move(int by)
    {
        if (_selected is not { } item) return;
        int i = _template.Items.IndexOf(item), j = Math.Clamp(i + by, 0, _template.Items.Count - 1);
        if (i == j) return;
        _template.Items.RemoveAt(i);
        _template.Items.Insert(j, item);
        _dirty = true;
        FillList();
        Redraw();
    }

    private void OnUpClick(object? sender, RoutedEventArgs e) => Move(+1);
    private void OnDownClick(object? sender, RoutedEventArgs e) => Move(-1);

    private void OnCopyItemClick(object? sender, RoutedEventArgs e)
    {
        if (_selected is not { Locked: false } item) return;
        var copy = item.Copy();
        copy.X = Math.Min(copy.X + 0.03, Math.Max(0, 1 - copy.Width));
        copy.Y = Math.Min(copy.Y + 0.03, Math.Max(0, 1 - copy.Height));
        Add(copy);
    }

    private void OnRemoveItemClick(object? sender, RoutedEventArgs e)
    {
        if (_selected is not { Locked: false } item) return;
        _template.Items.Remove(item);
        _dirty = true;
        _selected = null;
        FillList();
        Select(null);
        Redraw();
    }

    // ---- the chosen item's settings ----

    private void Changed(bool relist = false)
    {
        _dirty = true;
        if (relist) FillList();
        Redraw();
    }

    private void BuildProperties()
    {
        var panel = PropertiesPanel.Children;
        panel.Clear();
        if (_selected is not { } item)
        {
            panel.Add(Hint("Choose an item (in the list, or click it on the picture), or add one."));
            return;
        }
        if (item.Locked)
        {
            // A QSL card's log item (Dec 12, 2026): filled from the contact; placed, styled and switched on or off here.
            panel.Add(Hint(item.Kind == OverlayKind.Table
                ? "The QSO table: a heading over each value, filled in from the contact (the Send tab's QSL details and Log QSO). Pick its columns and headings below."
                : $"{OverlayItem.DescribeField(item.Field!.Value)}: filled in from the contact (the Send tab's QSL details and Log QSO), after the words you give it."));
            panel.Add(Check("Show it on the card", !item.Off, v => { item.Off = !v; Changed(relist: true); }));
        }
        switch (item.Kind)
        {
            case OverlayKind.Table:
                panel.Add(Label("Columns (tick to show; the heading over each)"));
                item.Columns ??= QsoColumn.Defaults();
                foreach (var column in item.Columns)
                {
                    var heading = new TextBox { Text = column.Heading, Width = 110, MaxLength = 12 };
                    heading.TextChanged += (_, _) => { column.Heading = heading.Text ?? ""; Changed(); };
                    var on = new CheckBox { Content = QsoColumn.Describe(column.Kind), IsChecked = column.On, MinWidth = 190 };
                    on.IsCheckedChanged += (_, _) => { column.On = on.IsChecked == true; Changed(); };
                    panel.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { on, heading } });
                }
                panel.Add(Label("Font"));
                var tableFont = new ComboBox { ItemsSource = Fonts, SelectedItem = Fonts.Contains(item.Font) ? item.Font : null, HorizontalAlignment = HorizontalAlignment.Stretch };
                tableFont.SelectionChanged += (_, _) => { if (tableFont.SelectedItem is string f) { item.Font = f; Changed(); } };
                panel.Add(tableFont);
                panel.Add(Hint("The letters are as big as the table's boxes allow: make the table bigger for bigger letters (keep them large enough for a 320 × 256 analog frame)."));
                panel.Add(Row(Check("Bold", item.Bold, v => item.Bold = v), Check("Italic", item.Italic, v => item.Italic = v),
                              Check("Shadow", item.Shadow, v => item.Shadow = v)));
                panel.Add(ColorRow("Letters", item.Color, v => item.Color = v));
                panel.Add(Check("Outline round the letters", item.OutlineColor is not null,
                                v => { item.OutlineColor = v ? item.OutlineColor ?? "#000000" : null; BuildProperties(); }));
                if (item.OutlineColor is not null) panel.Add(ColorRow("Outline color", item.OutlineColor, v => item.OutlineColor = v));
                panel.Add(Check("Lines round the boxes", item.LineColor is not null,
                                v => { item.LineColor = v ? item.LineColor ?? item.Color : null; BuildProperties(); }));
                if (item.LineColor is not null)
                {
                    panel.Add(ColorRow("Line color", item.LineColor, v => item.LineColor = v));
                    panel.Add(SliderRow("Line thickness", item.Thickness, 0.001, 0.02, v => item.Thickness = v, v => $"{v * 100:0.0}% of the height"));
                }
                panel.Add(ColorRow("Behind it", item.Fill, v => item.Fill = v));
                panel.Add(SliderRow("Solid", item.Opacity, 0, 1, v => item.Opacity = v, v => $"{v * 100:0}%"));
                break;

            case OverlayKind.Text:
                if (item.Field is not null)
                {
                    panel.Add(Label("Words before it"));
                    var words = new TextBox { Text = item.Label, MaxLength = 40, Watermark = "e.g. Confirming QSO with:" };
                    words.TextChanged += (_, _) => { item.Label = words.Text ?? ""; Changed(); };
                    panel.Add(words);
                }
                else
                {
                    panel.Add(Label("Text"));
                    var text = new TextBox { Text = item.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 60 };
                    text.TextChanged += (_, _) => { item.Text = text.Text ?? ""; Changed(relist: true); };
                    panel.Add(text);
                    panel.Add(Hint("Codes: %me your callsign, %to their callsign, %name their name, %rst the report, %date, %time, %utc, %qth your grid square, %qsy the frequency you're listening on, %freq the frequency (MHz), %band its band, %mode the mode it goes out in."));
                }
                panel.Add(Label("Font"));
                var font = new ComboBox { ItemsSource = Fonts, SelectedItem = Fonts.Contains(item.Font) ? item.Font : null, HorizontalAlignment = HorizontalAlignment.Stretch };
                font.SelectionChanged += (_, _) => { if (font.SelectedItem is string f) { item.Font = f; Changed(); } };
                panel.Add(font);
                panel.Add(SliderRow("Size", item.Size, 0.02, 0.35, v => item.Size = v, v => $"{v * 100:0}% of the height"));
                panel.Add(Row(Check("Bold", item.Bold, v => item.Bold = v), Check("Italic", item.Italic, v => item.Italic = v),
                              Check("Shadow", item.Shadow, v => item.Shadow = v)));
                panel.Add(Label("Line up"));
                var align = new ComboBox { ItemsSource = new[] { "Left", "Center", "Right" }, SelectedIndex = (int)item.Align };
                align.SelectionChanged += (_, _) => { item.Align = (OverlayAlign)Math.Max(0, align.SelectedIndex); Changed(); };
                panel.Add(align);
                panel.Add(ColorRow("Color", item.Color, v => item.Color = v));
                panel.Add(Check("Outline round the letters", item.OutlineColor is not null,
                                v => { item.OutlineColor = v ? item.OutlineColor ?? "#000000" : null; BuildProperties(); }));
                if (item.OutlineColor is not null)
                {
                    panel.Add(ColorRow("Outline color", item.OutlineColor, v => item.OutlineColor = v));
                    panel.Add(SliderRow("Outline thickness", item.Outline, 0.02, 0.25, v => item.Outline = v, v => $"{v * 100:0}%"));
                }
                panel.Add(Check("Make it smaller if it's too long to fit", item.ShrinkToFit, v => item.ShrinkToFit = v));
                if (item.Field is not null) break;
                // 0.9.0: its words can be changed on the Send tab before sending (remembered there; this stays as it is).
                var onSendTab = Check("Change on the Send tab", item.OnSendTab, v => { item.OnSendTab = v; BuildProperties(); });
                ToolTip.SetTip(onSendTab, "Shows this text in a box on the Send tab, to change it before sending. What you type there is remembered; the template keeps this text.");
                panel.Add(onSendTab);
                if (item.OnSendTab)
                {
                    panel.Add(Label("Its box's name on the Send tab"));
                    var boxName = new TextBox { Text = item.SendTabName, MaxLength = 16, Watermark = "e.g. Message" };
                    boxName.TextChanged += (_, _) => { item.SendTabName = string.IsNullOrWhiteSpace(boxName.Text) ? null : boxName.Text.Trim(); Changed(); };
                    panel.Add(boxName);
                }
                break;

            case OverlayKind.Box:
                panel.Add(ColorRow("Color", item.Fill, v => item.Fill = v));
                panel.Add(Check("Fade to a second color (left to right)", item.FillTo is not null,
                                v => { item.FillTo = v ? item.FillTo ?? "#1E63D6" : null; BuildProperties(); }));
                if (item.FillTo is not null) panel.Add(ColorRow("Fade to", item.FillTo, v => item.FillTo = v));
                panel.Add(SliderRow("Solid", item.Opacity, 0, 1, v => item.Opacity = v, v => $"{v * 100:0}%"));
                panel.Add(SliderRow("Rounded corners", item.Corner, 0, 0.1, v => item.Corner = v, v => v == 0 ? "square" : $"{v * 100:0.0}%"));
                break;

            case OverlayKind.Circle:
                panel.Add(Hint("A round box. For text in it, add a text item on top (Up puts it over the circle)."));
                panel.Add(ColorRow("Color", item.Fill, v => item.Fill = v));
                panel.Add(Check("Fade to a second color (left to right)", item.FillTo is not null,
                                v => { item.FillTo = v ? item.FillTo ?? "#1E63D6" : null; BuildProperties(); }));
                if (item.FillTo is not null) panel.Add(ColorRow("Fade to", item.FillTo, v => item.FillTo = v));
                panel.Add(SliderRow("Solid", item.Opacity, 0, 1, v => item.Opacity = v, v => $"{v * 100:0}%"));
                panel.Add(Check("Ring round it", item.RingColor is not null,
                                v => { item.RingColor = v ? item.RingColor ?? "#FFFFFF" : null; BuildProperties(); }));
                if (item.RingColor is not null)
                {
                    panel.Add(ColorRow("Ring color", item.RingColor, v => item.RingColor = v));
                    panel.Add(SliderRow("Ring thickness", item.Thickness, 0.002, 0.04, v => item.Thickness = v, v => $"{v * 100:0.0}% of the height"));
                }
                panel.Add(Check("Keep it round", item.KeepShape, v => item.KeepShape = v));
                break;

            case OverlayKind.Border:
                panel.Add(Hint("A frame round the whole picture."));
                panel.Add(ColorRow("Color", item.Fill, v => item.Fill = v));
                panel.Add(SliderRow("Thickness", item.Thickness, 0.005, 0.08, v => item.Thickness = v, v => $"{v * 100:0.0}% of the height"));
                panel.Add(SliderRow("Solid", item.Opacity, 0, 1, v => item.Opacity = v, v => $"{v * 100:0}%"));
                panel.Add(SliderRow("Rounded corners", item.Corner, 0, 0.1, v => item.Corner = v, v => v == 0 ? "square" : $"{v * 100:0.0}%"));
                break;

            case OverlayKind.Received:
                panel.Add(Hint("Shows a picture you received, so you can send it back with your report. Pick which one on the Send tab " +
                               "(the newest is picked for you); its sender's callsign fills in the To box."));
                panel.Add(Check("Round (cut to a circle)", item.Round, v => { item.Round = v; Changed(relist: true); BuildProperties(); }));
                panel.Add(Check(item.Round ? "Keep it round" : "Keep its shape", item.KeepShape, v => item.KeepShape = v));
                panel.Add(Check(item.Round ? "Ring round it" : "Frame round it", item.Frame, v => { item.Frame = v; BuildProperties(); }));
                if (item.Frame)
                {
                    panel.Add(ColorRow(item.Round ? "Ring color" : "Frame color", item.Fill, v => item.Fill = v));
                    panel.Add(SliderRow(item.Round ? "Ring thickness" : "Frame thickness", item.Thickness, 0.002, 0.03, v => item.Thickness = v, v => $"{v * 100:0.0}% of the height"));
                }
                panel.Add(SliderRow("Solid", item.Opacity, 0, 1, v => item.Opacity = v, v => $"{v * 100:0}%"));
                break;

            case OverlayKind.Image:
                var choose = new Button { Content = "Choose another logo…" };
                choose.Click += async (_, _) =>
                {
                    if (await ChooseLogoAsync() is { } data) { item.ImageData = data; Changed(); }
                };
                panel.Add(choose);
                panel.Add(Check("Keep its shape", item.KeepShape, v => item.KeepShape = v));
                panel.Add(SliderRow("Solid", item.Opacity, 0, 1, v => item.Opacity = v, v => $"{v * 100:0}%"));
                panel.Add(Hint("The logo is kept inside the template, so it goes wherever the template goes."));
                break;
        }
    }

    private static TextBlock Label(string text) => new() { Text = text, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 4, 0, 0) };
    private static TextBlock Hint(string text) => new() { Text = text, Classes = { "Hint" }, FontSize = 12, TextWrapping = TextWrapping.Wrap };
    private static WrapPanel Row(params Control[] controls)
    {
        var row = new WrapPanel();
        foreach (var c in controls) { c.Margin = new Thickness(0, 0, 14, 4); row.Children.Add(c); }
        return row;
    }

    private CheckBox Check(string text, bool value, Action<bool> set)
    {
        var box = new CheckBox { Content = text, IsChecked = value };
        box.IsCheckedChanged += (_, _) => { set(box.IsChecked == true); Changed(); };
        return box;
    }

    private Control SliderRow(string label, double value, double min, double max, Action<double> set, Func<double, string> show)
    {
        var text = new TextBlock { Text = show(value), VerticalAlignment = VerticalAlignment.Center };
        var slider = new Slider { Minimum = min, Maximum = max, Value = Math.Clamp(value, min, max) };
        slider.ValueChanged += (_, _) => { set(slider.Value); text.Text = show(slider.Value); Changed(); };
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        top.Children.Add(new TextBlock { Text = label, FontWeight = FontWeight.SemiBold });
        Grid.SetColumn(text, 1);
        top.Children.Add(text);
        return new StackPanel { Spacing = 0, Children = { top, slider } };
    }

    // A colour: a box to type it in (#RRGGBB) and a row of ready-made ones.
    private Control ColorRow(string label, string value, Action<string> set)
    {
        var swatch = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(3), BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) };
        var box = new TextBox { Text = value, Width = 100 };
        void Show(string hex) { if (Color.TryParse(hex, out var c)) swatch.Background = new SolidColorBrush(c); }
        Show(value);
        box.TextChanged += (_, _) =>
        {
            string hex = (box.Text ?? "").Trim();
            if (!Color.TryParse(hex, out _)) return;
            set(hex);
            Show(hex);
            Changed();
        };
        var swatches = new WrapPanel();
        foreach (var (name, hex) in Swatches)
        {
            var b = new Button { Width = 24, Height = 24, Padding = new Thickness(0), Margin = new Thickness(0, 0, 4, 4),
                                 Background = new SolidColorBrush(Color.Parse(hex)), BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) };
            ToolTip.SetTip(b, name);
            b.Click += (_, _) => box.Text = hex;
            swatches.Children.Add(b);
        }
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { swatch, box } };
        return new StackPanel { Spacing = 4, Children = { Label(label), line, swatches } };
    }

    // ---- a QSL card's background (0.9.0) ----

    /// <summary>The background as now set, drawn again (after its picture, colour, zoom or place changes).</summary>
    private void RefreshBackground()
    {
        _source = QslCards.Background(_template);
        _background = null;
        Redraw();
    }

    private void UseBackground() => _source = QslCards.Background(_template);

    private void BuildQslPanel()
    {
        var panel = QslPanel.Children;
        panel.Clear();
        panel.Add(new TextBlock { Text = "Card background", FontWeight = FontWeight.SemiBold });
        var choose = new Button { Content = _template.BackgroundData is null ? "Background picture…" : "Another picture…" };
        choose.Click += async (_, _) =>
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Choose the QSL card's background picture",
                AllowMultiple = false,
                FileTypeFilter = new[] { new FilePickerFileType("Pictures") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.gif", "*.webp" } } },
            });
            if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path) return;
            try
            {
                var bytes = await File.ReadAllBytesAsync(path);
                var data = await Task.Run(() => QslCards.ImportBackground(bytes));
                if (data is null) { Status($"{System.IO.Path.GetFileName(path)} isn't a picture RFpix can use."); return; }
                _template.BackgroundData = data;
                (_template.BackgroundZoom, _template.BackgroundX, _template.BackgroundY) = (1, 0.5, 0.5);
                _dirty = true;
                BuildQslPanel();
                RefreshBackground();
                Status("Drag the picture into place with Move the background, and zoom in if you like. Keep text inside the dashed line.");
            }
            catch (IOException ex) { Status($"Couldn't read it: {ex.Message}"); }
        };
        var row = new WrapPanel();
        choose.Margin = new Thickness(0, 0, 8, 4);
        row.Children.Add(choose);
        if (_template.BackgroundData is not null)
        {
            var plain = new Button { Content = "Plain color", Margin = new Thickness(0, 0, 8, 4) };
            ToolTip.SetTip(plain, "Take the picture away and use a plain color.");
            plain.Click += (_, _) =>
            {
                _template.BackgroundData = null;
                _dirty = true;
                if (_moveBackground is not null) _moveBackground.IsChecked = false;
                BuildQslPanel();
                RefreshBackground();
            };
            row.Children.Add(plain);
            _moveBackground = new ToggleButton { Content = "Move the background", Margin = new Thickness(0, 0, 8, 4) };
            ToolTip.SetTip(_moveBackground, "While this is on, dragging the card moves its background picture instead of the items.");
            row.Children.Add(_moveBackground);
        }
        else _moveBackground = null;
        panel.Add(row);
        if (_template.BackgroundData is not null)
            panel.Add(SliderRow("Zoom", _template.BackgroundZoom, 1, QslCards.MaxZoom,
                                v => { _template.BackgroundZoom = v; UseBackground(); _background = null; }, v => $"{v:0.0}×"));
        else
            panel.Add(ColorRow("Color", _template.BackgroundColor, v => { _template.BackgroundColor = v; UseBackground(); _background = null; }));
        panel.Add(Hint($"The card is {QslCards.Width} × {QslCards.Height}. Each mode trims at most about 3% of it, so keep text inside the " +
                       "dashed line. Codes for the contact: %to %name %rst %date %utc %freq %band %mode (and %me, %qth)."));
    }

    // ---- saving ----

    private void OnSaveClick(object? sender, RoutedEventArgs e) => Save(asNew: false);
    private void OnSaveAsClick(object? sender, RoutedEventArgs e) => Save(asNew: true);

    private void Save(bool asNew)
    {
        var toSave = asNew ? _template.Copy((NameBox.Text ?? "").Trim()) : _template;
        string before = _template.Name;
        bool saved = _template.Path is not null;
        toSave.Name = (NameBox.Text ?? "").Trim();
        try
        {
            if (_qsl)
            {
                QslCards.Save(toSave);
                var settings = Settings.AppSettings.Current;
                if (!asNew && saved && before != toSave.Name && settings.QslCard == before) settings.QslCard = toSave.Name;
                settings.QslCard ??= toSave.Name;   // the first card saved is the one the Send tab's QSL sends
                settings.Save();
            }
            else TemplateStore.Save(toSave);
            if (!_qsl && !asNew && saved && before != toSave.Name)
            {
                // Renamed: it keeps its place in your order, its hiding and its Send tab texts (0.9.0).
                TemplateArrangement.Renamed(Settings.AppSettings.Current, before, toSave.Name);
                Settings.AppSettings.Current.Save();
            }
            if (asNew) Status($"Saved a copy as \"{toSave.Name}\". (You're still changing \"{_template.Name}\".)");
            else
            {
                _dirty = false;
                DeleteButton.IsEnabled = true;
                Status($"Saved \"{toSave.Name}\".");
            }
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            Status(ex.Message, problem: true);
        }
    }

    private bool _deleteArmed;

    private void OnDeleteClick(object? sender, RoutedEventArgs e)
    {
        if (_template.Path is null) return;
        if (!_deleteArmed) { _deleteArmed = true; DeleteButton.Content = "Click again to delete"; return; }
        try
        {
            if (_qsl) QslCards.Delete(_template);
            else TemplateStore.Delete(_template);
            _dirty = false;
            Close();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status($"Couldn't delete it: {ex.Message}", problem: true);
        }
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e)
    {
        if (_dirty && !_closeArmed)
        {
            _closeArmed = true;
            Status("Not saved yet. Click Save, or Close again to leave without saving.", problem: true);
            return;
        }
        Close();
    }

    private void Status(string message, bool problem = false) => StatusLine.Show(StatusText, message, problem, "Template");
}
