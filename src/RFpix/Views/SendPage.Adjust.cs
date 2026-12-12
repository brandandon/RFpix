// SendPage.Adjust.cs - changing a template's items on the As sent picture, for the picture being sent only (0.9.0,
// decided with Dan, Dec 8, 2026: when a box covers an important part of the picture), and since Dec 12, 2026 (designed
// with Dan) changing its words and adding text there too, without the editor.
//
//   - Click an item on As sent to choose it; drag it to move it; drag any of its four corner squares to resize it.
//     Every item but borders (boxes, circles, text, logos, the received picture, a QSL card's log items).
//   - Double-click a text (or right-click it, Edit text…): a box opens on the picture with its own words, codes and all
//     ("UR %rst"), so the codes still fill in; Enter (or clicking away) puts them on the picture, Esc leaves them. A QSL
//     card's log item has its words before the value edited (its value comes from the contact). A text marked "Change on
//     the Send tab" changes its box there.
//   - Right-click an empty spot: Add text here (in the template's own text style; with no template, white with a black
//     outline). Right-click a text for its color; an added text can be removed, a template's item hidden.
//   - The changes are kept in a copy of the template (_working), never in the template itself, and last for this
//     picture only: opening another picture or picking another template goes back to the template's own layout.
//     Sending the same picture again keeps them. With no template, added text goes in a copy of nothing.
//   - Keeping one: right-click it, Save to template (just that item), or Save all changes to template (every change but
//     hiding); RFpix asks once first. RFpix's own templates, and text added with no template, go into a new template of
//     your own (Save as new template…). On a QSL card, they're saved to the card.
//   - While dragging, only the outline moves; the picture is drawn again when the mouse is let go.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using RFpix.Settings;
using RFpix.Templates;

namespace RFpix.Views;

public partial class SendPage
{
    private OverlayTemplate? _working;            // the template as changed for this picture (null: as it is)
    private List<int> _origin = new();            // for each of _working's items: its place in the template (-1: added here)
    private readonly HashSet<int> _changed = new();   // _working's items moved, resized, reworded or recolored here
    private (int W, int H) _sentSize;             // the As sent picture's size, for placing items on it
    private int _adjustIndex = -1;                // the item chosen on As sent
    private (double X, double Y, double W, double H) _adjustStart, _adjustLive;
    private Point _adjustFrom;
    private bool _adjustMoving, _adjustResizing;
    private OverlayCorner _adjustCorner;
    private TextBox? _editBox;                    // the words of a text being changed on the picture
    private int _editIndex = -1;
    private const double AdjustHandle = 10;

    /// <summary>The template as it's drawn on this picture: changed, or as it is.</summary>
    private OverlayTemplate? Layout => _working ?? _template;

    /// <summary>Back to the template's own layout (another picture, or another template).</summary>
    private void ResetAdjustments()
    {
        _working = null;
        _origin = new();
        _changed.Clear();
        _adjustIndex = -1;
        _adjustMoving = _adjustResizing = false;
        _editBox = null;
        _editIndex = -1;
        ShowAdjustSelection();
    }

    /// <summary>The copy changed for this picture, made at the first change (with no template, a copy of nothing).</summary>
    private OverlayTemplate Working()
    {
        if (_working is not null) return _working;
        _working = _template?.Copy() ?? new OverlayTemplate { Name = "" };
        _origin = Enumerable.Range(0, _working.Items.Count).ToList();
        return _working;
    }

    /// <summary>The As sent picture was drawn at this size.</summary>
    private void SentShown(int width, int height)
    {
        _sentSize = (width, height);
        UpdateAdjustCanvas();
    }

    /// <summary>Changing works when there's a picture shown (with a template or none), not zoomed to full size.</summary>
    private void UpdateAdjustCanvas()
    {
        if (SentAdjustCanvas is null) return;   // still being built
        SentAdjustCanvas.IsVisible = _sentSize.W > 0 && !NoPictureText.IsVisible && !SentScroll.IsVisible;
        ShowAdjustSelection();
    }

    /// <summary>Where the picture is drawn on As sent (it keeps its shape, centered).</summary>
    private Rect SentArea()
    {
        var box = SentAdjustCanvas.Bounds;
        if (_sentSize.W <= 0 || box.Width <= 0) return default;
        double scale = Math.Min(box.Width / _sentSize.W, box.Height / _sentSize.H);
        double w = _sentSize.W * scale, h = _sentSize.H * scale;
        return new Rect((box.Width - w) / 2, (box.Height - h) / 2, w, h);
    }

    private OverlayItem? AdjustItem => Layout is { } t && _adjustIndex >= 0 && _adjustIndex < t.Items.Count ? t.Items[_adjustIndex] : null;

    private static bool Adjustable(OverlayItem i) => i.Kind != OverlayKind.Border && !i.Hidden && !i.Off;

    private static bool IsText(OverlayItem i) => i.Kind == OverlayKind.Text;

    private void ShowAdjustSelection()
    {
        if (SentAdjustCanvas is null) return;
        // Everything but the words being typed (taking that box away would end the typing).
        foreach (var child in SentAdjustCanvas.Children.ToList())
            if (!ReferenceEquals(child, _editBox)) SentAdjustCanvas.Children.Remove(child);
        if (_editBox is not null && !SentAdjustCanvas.Children.Contains(_editBox)) SentAdjustCanvas.Children.Add(_editBox);
        if (!SentAdjustCanvas.IsVisible) return;
        var area = SentArea();
        if (area.Width <= 0) return;
        if (AdjustItem is { } item && Adjustable(item))
        {
            var (ix, iy, iw, ih) = _adjustMoving || _adjustResizing ? _adjustLive : (item.X, item.Y, item.Width, item.Height);
            double x = area.X + ix * area.Width, y = area.Y + iy * area.Height, w = iw * area.Width, h = ih * area.Height;
            var outline = new Rectangle
            {
                Width = Math.Max(1, w), Height = Math.Max(1, h),
                Stroke = Brushes.DeepSkyBlue, StrokeThickness = 2, StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 4, 2 },
            };
            Canvas.SetLeft(outline, x);
            Canvas.SetTop(outline, y);
            SentAdjustCanvas.Children.Insert(0, outline);   // under the words being typed
            foreach (var (cx, cy) in OverlayGeometry.Corners(x, y, w, h))
            {
                var square = new Rectangle { Width = AdjustHandle, Height = AdjustHandle, Fill = Brushes.DeepSkyBlue, Stroke = Brushes.White, StrokeThickness = 1 };
                Canvas.SetLeft(square, cx - AdjustHandle / 2);
                Canvas.SetTop(square, cy - AdjustHandle / 2);
                SentAdjustCanvas.Children.Insert(1, square);
            }
        }
    }

    /// <summary>The topmost item that can be changed under the point (shares of the picture), or -1.</summary>
    private int AdjustItemAt(double fx, double fy)
    {
        if (Layout is not { } t) return -1;
        for (int i = t.Items.Count - 1; i >= 0; i--)
        {
            var it = t.Items[i];
            if (Adjustable(it) && fx >= it.X && fx <= it.X + it.Width && fy >= it.Y && fy <= it.Y + it.Height) return i;
        }
        return -1;
    }

    private void OnAdjustPressed(object? sender, PointerPressedEventArgs e)
    {
        var area = SentArea();
        if (area.Width <= 0) return;
        if (_editBox is not null && e.Source is Visual v && (ReferenceEquals(v, _editBox) || _editBox.IsVisualAncestorOf(v))) return;
        var point = e.GetCurrentPoint(SentAdjustCanvas);
        var p = point.Position;
        double fx = (p.X - area.X) / area.Width, fy = (p.Y - area.Y) / area.Height;
        if (fx < 0 || fx > 1 || fy < 0 || fy > 1) return;   // beside the picture
        if (_editBox is not null) FinishEdit(keep: true);   // clicking away puts the words on the picture

        if (point.Properties.IsRightButtonPressed)
        {
            int hit = AdjustItemAt(fx, fy);
            _adjustIndex = hit;
            ShowAdjustSelection();
            ShowAdjustMenu(hit, fx, fy);
            e.Handled = true;
            return;
        }
        if (!point.Properties.IsLeftButtonPressed) return;

        // A double-click on a text: change its words.
        if (e.ClickCount >= 2 && AdjustItemAt(fx, fy) is int twice and >= 0 && IsText(Layout!.Items[twice]))
        {
            BeginEdit(twice);
            e.Handled = true;
            return;
        }
        // One of the chosen item's corner squares: resize from that corner.
        if (AdjustItem is { } chosen && Adjustable(chosen) &&
            OverlayGeometry.CornerAt(p.X, p.Y, area.X + chosen.X * area.Width, area.Y + chosen.Y * area.Height,
                                     chosen.Width * area.Width, chosen.Height * area.Height, AdjustHandle) is { } corner)
        {
            _adjustCorner = corner;
            BeginAdjust(resizing: true, p, chosen, e);
            return;
        }
        _adjustIndex = AdjustItemAt(fx, fy);
        if (AdjustItem is { } item) BeginAdjust(resizing: false, p, item, e);
        ShowAdjustSelection();
    }

    private void BeginAdjust(bool resizing, Point p, OverlayItem item, PointerPressedEventArgs e)
    {
        _adjustResizing = resizing;
        _adjustMoving = !resizing;
        _adjustFrom = p;
        _adjustStart = _adjustLive = (item.X, item.Y, item.Width, item.Height);
        e.Pointer.Capture(SentAdjustCanvas);
        e.Handled = true;
    }

    private void OnAdjustMoved(object? sender, PointerEventArgs e)
    {
        if (!_adjustMoving && !_adjustResizing) return;
        var area = SentArea();
        if (area.Width <= 0) return;
        var p = e.GetPosition(SentAdjustCanvas);
        double dx = (p.X - _adjustFrom.X) / area.Width, dy = (p.Y - _adjustFrom.Y) / area.Height;
        if (_adjustMoving)
        {
            var (x, y) = OverlayGeometry.Moved(_adjustStart, dx, dy);
            _adjustLive = (x, y, _adjustStart.W, _adjustStart.H);
        }
        else _adjustLive = OverlayGeometry.Resized(_adjustStart, _adjustCorner, dx, dy);
        ShowAdjustSelection();   // only the outline moves; the picture is drawn again when the mouse is let go
    }

    private void OnAdjustReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_adjustMoving && !_adjustResizing) return;
        _adjustMoving = _adjustResizing = false;
        e.Pointer.Capture(null);
        if (_adjustLive == _adjustStart || Layout is null) { ShowAdjustSelection(); return; }
        var item = Working().Items[_adjustIndex];
        (item.X, item.Y, item.Width, item.Height) = _adjustLive;
        _changed.Add(_adjustIndex);
        ShowAdjustSelection();
        Refit(auto: true);
    }

    // ---- changing a text's words on the picture (Dec 12, 2026) ----

    private void BeginEdit(int index)
    {
        if (Layout is not { } t || index < 0 || index >= t.Items.Count || !IsText(t.Items[index])) return;
        var area = SentArea();
        if (area.Width <= 0) return;
        _adjustIndex = index;
        _editIndex = index;
        var item = t.Items[index];
        // A text with a box on the Send tab shows what's typed there; a log item its words before the value.
        bool sendTab = item.OnSendTab && _template is not null && index < _template.Items.Count && OriginOf(index) is int o && o >= 0;
        string words = item.Field is not null ? item.Label
                     : sendTab ? TemplateArrangement.Text(AppSettings.Current, _template!, OriginOf(index))
                     : item.Text;
        var box = new TextBox
        {
            Text = words, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            Width = Math.Max(180, item.Width * area.Width), MinHeight = 28, FontSize = 14,
            Watermark = item.Field is not null ? "words before it, e.g. Confirming QSO with:" : "words (codes such as %to fill in)",
        };
        ToolTip.SetTip(box, item.Field is not null
            ? "The words before this log item's value (the value comes from the contact). Enter to keep them, Esc to leave them."
            : "Its words, codes and all: %to, %rst and the rest still fill in. Enter to keep them (Shift+Enter for a new line), Esc to leave them. For this picture only.");
        Canvas.SetLeft(box, Math.Clamp(area.X + item.X * area.Width, 0, Math.Max(0, SentAdjustCanvas.Bounds.Width - box.Width)));
        Canvas.SetTop(box, Math.Clamp(area.Y + item.Y * area.Height, 0, Math.Max(0, SentAdjustCanvas.Bounds.Height - 32)));
        box.AddHandler(KeyDownEvent, (_, k) =>
        {
            if (k.Key == Key.Escape) { FinishEdit(keep: false); k.Handled = true; }
            else if (k.Key == Key.Enter && (k.KeyModifiers & KeyModifiers.Shift) == 0) { FinishEdit(keep: true); k.Handled = true; }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        box.LostFocus += (_, _) => { if (ReferenceEquals(_editBox, box)) FinishEdit(keep: true); };
        _editBox = box;
        ShowAdjustSelection();
        box.Focus();
        box.SelectAll();
    }

    private void FinishEdit(bool keep)
    {
        var box = _editBox;
        int index = _editIndex;
        _editBox = null;
        _editIndex = -1;
        if (box is null) return;
        SentAdjustCanvas.Children.Remove(box);
        if (keep && Layout is { } t && index >= 0 && index < t.Items.Count)
        {
            string words = (box.Text ?? "").Replace("\r", "");
            var item = t.Items[index];
            bool sendTab = item.OnSendTab && _template is not null && OriginOf(index) is int o && o >= 0;
            if (sendTab)
            {
                // Its box on the Send tab changes (remembered there, as typing in it does).
                TemplateArrangement.SetText(AppSettings.Current, _template!, OriginOf(index), words);
                AppSettings.Current.Save();
                BuildTexts();
            }
            else if (words != (item.Field is not null ? item.Label : item.Text))
            {
                var changed = Working().Items[index];
                if (changed.Field is not null) changed.Label = words; else changed.Text = words;
                _changed.Add(index);
            }
            ShowAdjustSelection();
            ShowTemplate();   // a code typed in (%rst, say) shows its box
            Refit(auto: true);
            return;
        }
        ShowAdjustSelection();
    }

    /// <summary>The item's place in the template (-1: added here, or no template).</summary>
    private int OriginOf(int index) => _working is null ? (_template is null ? -1 : index) : index < _origin.Count ? _origin[index] : -1;

    /// <summary>A new text where the right-click was, in the template's own text style, and its words opened to type.</summary>
    private void AddTextAt(double fx, double fy)
    {
        var w = Working();
        var look = w.Items.FirstOrDefault(i => i.Kind == OverlayKind.Text && i.Field is null);
        var item = new OverlayItem
        {
            Kind = OverlayKind.Text, Text = "", Width = 0.5, Height = 0.1, Size = 0.07,
            Font = look?.Font ?? "Arial", Bold = look?.Bold ?? true, Italic = look?.Italic ?? false, Color = look?.Color ?? "#FFFFFF",
            OutlineColor = look is null ? "#000000" : look.OutlineColor, Outline = look?.Outline ?? 0.08, Shadow = look?.Shadow ?? false,
        };
        item.X = Math.Clamp(fx - 0.05, 0, 1 - item.Width);
        item.Y = Math.Clamp(fy - item.Height / 2, 0, 1 - item.Height);
        w.Items.Add(item);
        _origin.Add(-1);
        _changed.Add(w.Items.Count - 1);
        BeginEdit(w.Items.Count - 1);
    }

    // ---- the right-click menu ----

    private static readonly (string Name, string Hex)[] TextColors =
    {
        ("White", "#FFFFFF"), ("Black", "#000000"), ("Yellow", "#FFE14D"), ("Orange", "#FF9F1C"), ("Red", "#E03131"),
        ("Green", "#2FB344"), ("Blue", "#1E63D6"), ("Gray", "#9AA0A6"),
    };

    private void ShowAdjustMenu(int hit, double fx, double fy)
    {
        var menu = new ContextMenu();
        void Add(string header, Action act, bool enabled = true)
        {
            var mi = new MenuItem { Header = header, IsEnabled = enabled };
            mi.Click += (_, _) => act();
            menu.Items.Add(mi);
        }
        var item = hit >= 0 ? Layout?.Items[hit] : null;
        if (item is not null)
        {
            if (IsText(item)) Add(item.Field is not null ? "Edit its words…" : "Edit text…", () => BeginEdit(hit));
            if (IsText(item) || item.Kind == OverlayKind.Table)
            {
                var color = new MenuItem { Header = "Color" };
                foreach (var (name, hex) in TextColors)
                {
                    var c = new MenuItem { Header = (string.Equals(item.Color, hex, StringComparison.OrdinalIgnoreCase) ? "✓ " : "    ") + name };
                    c.Click += (_, _) =>
                    {
                        var changed = Working().Items[hit];
                        changed.Color = hex;
                        if (changed.Kind == OverlayKind.Table && changed.LineColor is not null) changed.LineColor = hex;
                        _changed.Add(hit);
                        Refit(auto: true);
                    };
                    color.Items.Add(c);
                }
                menu.Items.Add(color);
            }
            if (OriginOf(hit) < 0)
                Add("Remove", () =>
                {
                    var w = Working();
                    w.Items.RemoveAt(hit);
                    _origin.RemoveAt(hit);
                    var shifted = _changed.Where(i => i != hit).Select(i => i > hit ? i - 1 : i).ToList();
                    _changed.Clear();
                    foreach (int i in shifted) _changed.Add(i);
                    _adjustIndex = -1;
                    ShowAdjustSelection();
                    ShowTemplate();
                    Refit(auto: true);
                });
            else
                Add("Hide for this picture", () =>
                {
                    Working().Items[hit].Hidden = true;
                    _adjustIndex = -1;
                    ShowAdjustSelection();
                    Refit(auto: true);
                });
        }
        else Add("Add text here", () => AddTextAt(fx, fy));
        int hidden = Layout?.Items.Count(i => i.Hidden) ?? 0;
        if (hidden > 0)
            Add(hidden == 1 ? "Show the hidden item" : $"Show the {hidden} hidden items", () =>
            {
                if (_working is null) return;
                foreach (var i in _working.Items) i.Hidden = false;
                Refit(auto: true);
            });

        // Keeping changes (Dec 12, 2026).
        if (_changed.Count > 0)
        {
            menu.Items.Add(new Separator());
            bool own = _template is { BuiltIn: false };
            string where = _template is null ? "" : _template.Qsl ? "card" : "template";
            if (own)
            {
                if (item is not null && _changed.Contains(hit)) Add($"Save to {where}", () => _ = SaveChangesAsync(hit));
                Add($"Save all changes to {where}", () => _ = SaveChangesAsync(null));
            }
            else Add("Save as new template…", () => _ = SaveChangesAsync(null));
        }
        if (menu.Items.Count == 0) return;
        SentAdjustCanvas.ContextMenu = menu;
        menu.Open(SentAdjustCanvas);
    }

    // ---- keeping changes in the template (Dec 12, 2026) ----

    /// <summary>Saves one changed item (<paramref name="index"/>) or every change but hiding (null) into the template or
    /// QSL card, after asking; RFpix's own templates and text added with no template go into a new template of your own.</summary>
    private async Task SaveChangesAsync(int? index)
    {
        if (_working is null || TopLevel.GetTopLevel(this) is not Window owner) return;
        try
        {
            if (_template is null or { BuiltIn: true })
            {
                string suggested = _template is null ? "My template" : $"My {_template.Name}";
                string? name = await TextPromptWindow.Ask(owner, "Save as new template",
                    "A name for the new template (your changes, kept as a template of your own):", suggested, 40);
                if (string.IsNullOrWhiteSpace(name)) return;
                // The whole template as shown (RFpix's own, or nothing), with every change but hiding.
                var made = Merged(_template?.Copy(name.Trim()) ?? new OverlayTemplate { Name = name.Trim() }, index: null, everything: true);
                made.Path = null;
                TemplateStore.Save(made);
                UseTemplate(made);   // the new template, chosen
                ShowStatus($"Saved as the template \"{made.Name}\".", problem: false);
                return;
            }
            string kind = _template.Qsl ? "QSL card" : "template";
            string what = index is null ? "all your changes on this picture (moving, resizing, words, colors and added text; not hiding)"
                                        : "this item's change";
            if (!await TextPromptWindow.Confirm(owner, $"Save to {kind}", $"Save {what} to the {kind} \"{_template.Name}\"? It keeps them from now on.", "Save"))
                return;
            // Read again from its file (it may have been changed in the editor since).
            var fresh = (_template.Qsl ? QslCards.Find(_template.Name) : TemplateStore.Find(_template.Name)) ?? _template.Copy();
            fresh.Path ??= _template.Path;
            var saved = Merged(fresh, index, everything: index is null);
            if (saved.Qsl) QslCards.Save(saved); else TemplateStore.Save(saved);
            _template = saved;
            ShowStatus($"Saved to the {kind} \"{saved.Name}\".", problem: false);
            ShowTemplate();
            Refit(auto: true);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            ShowStatus($"Couldn't save it: {ex.Message}", problem: true);
        }
    }

    /// <summary>The template with this picture's changes put in: one item's (<paramref name="index"/>), or all of them
    /// (hidden items keep the template's own). Added items go at the end; what's saved is no longer a change.</summary>
    private OverlayTemplate Merged(OverlayTemplate target, int? index, bool everything)
    {
        var w = _working!;
        var take = everything ? Enumerable.Range(0, w.Items.Count).Where(i => _changed.Contains(i) || _origin[i] < 0).ToList()
                              : new List<int> { index!.Value };
        foreach (int i in take)
        {
            var copy = w.Items[i].Copy();
            if (copy.Hidden) continue;
            int at = _origin[i];
            if (at >= 0 && at < target.Items.Count) target.Items[at] = copy;
            else
            {
                target.Items.Add(copy);
                _origin[i] = target.Items.Count - 1;
            }
            _changed.Remove(i);
        }
        return target;
    }
}
