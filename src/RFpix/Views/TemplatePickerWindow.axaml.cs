// TemplatePickerWindow.axaml.cs - the code half of the template picker. It returns the name of
// the template picked ("" for None), or null if cancelled (ShowDialog<string?>). Each tile shows
// the template drawn on the picture (or on a sample, with no picture open yet); "Edit" under a
// tile opens the editor (TemplateEditorWindow), and the tiles are made again after it closes.
//
// Since 0.9.0 (designed with Dan, Dec 8, 2026): the tiles are in your order (TemplateArrangement),
// moved by dragging a tile onto another's place or with the ◀ ▶ arrows under it; the first five not
// hidden are marked ★ (the Send tab's favourites, with their short labels); Hide takes a tile out
// of the list (and the favourites), and Show hidden brings the hidden ones back to unhide. None is a
// button ("No template"), no longer a tile.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using RFpix.Imaging;
using RFpix.Settings;
using RFpix.Templates;

namespace RFpix.Views;

public partial class TemplatePickerWindow : Window
{
    private const int ThumbnailWidth = 240;
    private readonly DecodedPicture _sample;   // small, for the thumbnails
    private readonly DecodedPicture _full;     // for the editor
    private readonly string? _current;
    private readonly TemplateFields _fields;
    private int _generation;
    private const string DragFormat = "rfpix-template-name";
    private string? _pressedOn;                // the tile pressed, until the pointer moves far enough to drag it
    private Point _pressedAt;
    private bool _dragged;                     // a drag just ended: the press doesn't count as a click

    public TemplatePickerWindow() : this(null, null, TemplateFields.Sample(null, null)) { }

    /// <param name="picture">The picture to show the templates on (null: a sample).</param>
    /// <param name="current">The template in use (shown highlighted).</param>
    public TemplatePickerWindow(DecodedPicture? picture, string? current, TemplateFields fields)
    {
        InitializeComponent();
        _current = current;
        _fields = fields with { Preview = true };   // a received-picture box shows even with none chosen
        _full = picture ?? SamplePicture(1280, 960);
        _sample = SmallCopy(_full);
        Opened += (_, _) => Fill();
        ShowHiddenBox.IsCheckedChanged += (_, _) => Fill();
    }

    /// <summary>A sample to show templates on: a sky over a field.</summary>
    public static DecodedPicture SamplePicture(int w, int h)
    {
        var bgra = new byte[4 * w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = 4 * (y * w + x);
                double fy = (double)y / h, fx = (double)x / w;
                bool ground = fy > 0.62 + 0.05 * Math.Sin(fx * 6);
                bgra[i] = (byte)(ground ? 40 : 230 - 90 * fy);
                bgra[i + 1] = (byte)(ground ? 120 + 30 * fy : 190 - 60 * fy);
                bgra[i + 2] = (byte)(ground ? 50 : 120 - 60 * fy);
                bgra[i + 3] = 255;
            }
        return new DecodedPicture(w, h, bgra);
    }

    private static DecodedPicture SmallCopy(DecodedPicture p)
    {
        var (w, h) = PictureScaler.FitLongSide(p.Width, p.Height, ThumbnailWidth * 2);
        return PictureScaler.Resize(p, w, h);
    }

    private async void Fill()
    {
        int generation = ++_generation;
        TilesPanel.Children.Clear();
        var settings = AppSettings.Current;
        var ordered = TemplateArrangement.Ordered(settings);
        var favourites = TemplateArrangement.FavouritesOf(ordered, settings);
        bool showHidden = ShowHiddenBox.IsChecked == true;
        var shown = ordered.Where(t => showHidden || !TemplateArrangement.IsHidden(settings, t.Name)).ToList();
        var images = new List<(OverlayTemplate, Image)>();
        for (int n = 0; n < shown.Count; n++)
        {
            var t = shown[n];
            int favourite = favourites.IndexOf(t);
            var (tile, image) = Tile(t, t.Name == _current, favourite, n, shown.Count, TemplateArrangement.IsHidden(settings, t.Name));
            TilesPanel.Children.Add(tile);
            images.Add((t, image));
        }
        // The thumbnails, drawn in the background one by one.
        foreach (var (t, image) in images)
        {
            var drawn = await Task.Run(() => OverlayRenderer.Draw(_sample, t, _fields));
            if (generation != _generation) return;
            image.Source = Bitmaps.From(drawn);
        }
    }

    private (Control, Image) Tile(OverlayTemplate t, bool current, int favourite, int place, int count, bool hidden)
    {
        var settings = AppSettings.Current;
        var image = new Image { Width = ThumbnailWidth, Height = ThumbnailWidth * _sample.Height / (double)_sample.Width, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapInterpolationMode(image, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
        string caption = favourite >= 0 ? $"★ {t.Name}  ·  {TemplateArrangement.Label(settings, t)}" : t.Name;
        var button = new Button
        {
            Padding = new Thickness(6),
            Opacity = hidden ? 0.5 : 1,
            BorderThickness = new Thickness(current ? 2 : 1),
            BorderBrush = current ? (IBrush?)Application.Current?.FindResource("SystemControlHighlightAccentBrush") ?? Brushes.DodgerBlue : null,
            Content = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    image,
                    new TextBlock { Text = hidden ? caption + "  (hidden)" : caption, FontWeight = FontWeight.SemiBold,
                                    MaxWidth = ThumbnailWidth, TextTrimming = TextTrimming.CharacterEllipsis },
                },
            },
        };
        ToolTip.SetTip(button, $"Use \"{t.Name}\"" + (t.BuiltIn ? " (comes with RFpix)" : "")
                               + (favourite >= 0 ? $". Favourite {favourite + 1} on the Send tab, labelled \"{TemplateArrangement.Label(settings, t)}\"." : "")
                               + " Drag it to move it.");
        button.Click += (_, _) => { if (!_dragged) Close(t.Name); };

        // Dragging: a press on the tile, then a move of a few pixels, starts it.
        button.AddHandler(PointerPressedEvent, (_, e) =>
        {
            _dragged = false;
            if (!e.GetCurrentPoint(button).Properties.IsLeftButtonPressed) return;
            _pressedOn = t.Name;
            _pressedAt = e.GetPosition(this);
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
        button.AddHandler(PointerReleasedEvent, (_, _) => _pressedOn = null, RoutingStrategies.Tunnel, handledEventsToo: true);
        button.AddHandler(PointerMovedEvent, async (_, e) =>
        {
            if (_pressedOn != t.Name) return;
            var at = e.GetPosition(this);
            if (Math.Abs(at.X - _pressedAt.X) + Math.Abs(at.Y - _pressedAt.Y) < 8) return;
            _pressedOn = null;
            _dragged = true;
            var data = new DataObject();
            data.Set(DragFormat, t.Name);
            await DragDrop.DoDragDrop(e, data, DragDropEffects.Move);
        }, RoutingStrategies.Tunnel, handledEventsToo: true);

        var tile = new StackPanel { Spacing = 2, Margin = new Thickness(0, 0, 12, 12), Background = Brushes.Transparent };
        DragDrop.SetAllowDrop(tile, true);
        tile.AddHandler(DragDrop.DragOverEvent, (_, e) => e.DragEffects = e.Data.Contains(DragFormat) ? DragDropEffects.Move : DragDropEffects.None);
        tile.AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            if (e.Data.Get(DragFormat) is not string dragged || dragged == t.Name) return;
            MoveTo(dragged, t.Name);
        });
        tile.Children.Add(button);

        var left = SmallButton("◀", "Move it one place earlier", place > 0);
        left.Click += (_, _) => MoveBy(t.Name, -1);
        var right = SmallButton("▶", "Move it one place later", place < count - 1);
        right.Click += (_, _) => MoveBy(t.Name, +1);
        var edit = SmallButton(t.BuiltIn ? "Copy and edit…" : "Edit…", null, true);
        edit.Click += async (_, _) => await EditAsync(t);
        var hide = SmallButton(hidden ? "Show" : "Hide", hidden ? "Show it in the list again" : "Take it out of the list (and the favourites); Show hidden brings it back", true);
        hide.Click += (_, _) =>
        {
            TemplateArrangement.SetHidden(AppSettings.Current, t.Name, !hidden);
            AppSettings.Current.Save();
            Fill();
        };
        tile.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { left, right, edit, hide } });
        return (tile, image);
    }

    private static Button SmallButton(string text, string? tip, bool enabled)
    {
        var b = new Button { Content = text, Padding = new Thickness(8, 2), FontSize = 12, IsEnabled = enabled };
        if (tip is not null) ToolTip.SetTip(b, tip);
        return b;
    }

    // One place earlier or later, among all the templates (hidden ones keep their places).
    private void MoveBy(string name, int step)
    {
        var settings = AppSettings.Current;
        var ordered = TemplateArrangement.Ordered(settings);
        bool showHidden = ShowHiddenBox.IsChecked == true;
        var shown = ordered.Where(t => showHidden || !TemplateArrangement.IsHidden(settings, t.Name)).ToList();
        int i = shown.FindIndex(t => t.Name == name), j = i + step;
        if (i < 0 || j < 0 || j >= shown.Count) return;
        MoveTo(name, shown[j].Name);
    }

    // Puts a template where another is now (the others shift along).
    private void MoveTo(string name, string target)
    {
        var settings = AppSettings.Current;
        var ordered = TemplateArrangement.Ordered(settings);
        TemplateArrangement.Move(settings, ordered, name, ordered.FindIndex(t => t.Name == target));
        settings.Save();
        Fill();
    }

    private async Task EditAsync(OverlayTemplate? t)
    {
        var editor = new TemplateEditorWindow(t, _full, _fields);
        await editor.ShowDialog(this);
        Fill();
    }

    private async void OnNewClick(object? sender, RoutedEventArgs e) => await EditAsync(null);

    // QSL cards (0.9.0): their own window, with the template editor in its QSL mode.
    private async void OnQslClick(object? sender, RoutedEventArgs e) =>
        await new QslCardsWindow(_fields).ShowDialog(this);

    private async void OnOpenFolderClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(TemplateStore.DefaultFolder);
            await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(TemplateStore.DefaultFolder));
        }
        catch (Exception) { }
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(null);

    private void OnNoneClick(object? sender, RoutedEventArgs e) => Close("");
}
