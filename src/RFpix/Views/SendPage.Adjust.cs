// SendPage.Adjust.cs - moving, resizing and hiding a template's items on the As sent picture, for the picture being sent
// only (0.9.0, decided with Dan, Dec 8, 2026): when a box covers an important part of the picture.
//
//   - Click an item on As sent to choose it; drag it to move it; drag any of its four corner squares to resize it.
//     Every item but borders (boxes, circles, text, logos, the received picture).
//   - Right-click an item: Hide for this picture (and Show the hidden items, once any are).
//   - The changes are kept in a copy of the template (_working), never in the template itself, and last for this
//     picture only: opening another picture or picking another template goes back to the template's own layout.
//     Sending the same picture again keeps them.
//   - While dragging, only the outline moves; the picture is drawn again when the mouse is let go.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;
using RFpix.Templates;

namespace RFpix.Views;

public partial class SendPage
{
    private OverlayTemplate? _working;            // the template as adjusted for this picture (null: as it is)
    private (int W, int H) _sentSize;             // the As sent picture's size, for placing items on it
    private int _adjustIndex = -1;                // the item chosen on As sent
    private (double X, double Y, double W, double H) _adjustStart, _adjustLive;
    private Point _adjustFrom;
    private bool _adjustMoving, _adjustResizing;
    private OverlayCorner _adjustCorner;
    private const double AdjustHandle = 10;

    /// <summary>The template as it's drawn on this picture: adjusted, or as it is.</summary>
    private OverlayTemplate? Layout => _working ?? _template;

    /// <summary>Back to the template's own layout (another picture, or another template).</summary>
    private void ResetAdjustments()
    {
        _working = null;
        _adjustIndex = -1;
        _adjustMoving = _adjustResizing = false;
        ShowAdjustSelection();
    }

    /// <summary>The As sent picture was drawn at this size.</summary>
    private void SentShown(int width, int height)
    {
        _sentSize = (width, height);
        UpdateAdjustCanvas();
    }

    /// <summary>Adjusting works when there's a template and a picture, and the picture isn't zoomed to full size.</summary>
    private void UpdateAdjustCanvas()
    {
        if (SentAdjustCanvas is null) return;   // still being built
        SentAdjustCanvas.IsVisible = Layout is not null && _sentSize.W > 0 && !NoPictureText.IsVisible && !SentScroll.IsVisible;
        ShowAdjustSelection();
    }

    /// <summary>Where the picture is drawn on As sent (it keeps its shape, centred).</summary>
    private Rect SentArea()
    {
        var box = SentAdjustCanvas.Bounds;
        if (_sentSize.W <= 0 || box.Width <= 0) return default;
        double scale = Math.Min(box.Width / _sentSize.W, box.Height / _sentSize.H);
        double w = _sentSize.W * scale, h = _sentSize.H * scale;
        return new Rect((box.Width - w) / 2, (box.Height - h) / 2, w, h);
    }

    private OverlayItem? AdjustItem => Layout is { } t && _adjustIndex >= 0 && _adjustIndex < t.Items.Count ? t.Items[_adjustIndex] : null;

    private static bool Adjustable(OverlayItem i) => i.Kind != OverlayKind.Border && !i.Hidden;

    private void ShowAdjustSelection()
    {
        if (SentAdjustCanvas is null) return;
        SentAdjustCanvas.Children.Clear();
        if (!SentAdjustCanvas.IsVisible || AdjustItem is not { } item || !Adjustable(item)) return;
        var area = SentArea();
        if (area.Width <= 0) return;
        var (ix, iy, iw, ih) = _adjustMoving || _adjustResizing ? _adjustLive : (item.X, item.Y, item.Width, item.Height);
        double x = area.X + ix * area.Width, y = area.Y + iy * area.Height, w = iw * area.Width, h = ih * area.Height;
        var outline = new Rectangle
        {
            Width = Math.Max(1, w), Height = Math.Max(1, h),
            Stroke = Brushes.DeepSkyBlue, StrokeThickness = 2, StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 4, 2 },
        };
        Canvas.SetLeft(outline, x);
        Canvas.SetTop(outline, y);
        SentAdjustCanvas.Children.Add(outline);
        foreach (var (cx, cy) in OverlayGeometry.Corners(x, y, w, h))
        {
            var square = new Rectangle { Width = AdjustHandle, Height = AdjustHandle, Fill = Brushes.DeepSkyBlue, Stroke = Brushes.White, StrokeThickness = 1 };
            Canvas.SetLeft(square, cx - AdjustHandle / 2);
            Canvas.SetTop(square, cy - AdjustHandle / 2);
            SentAdjustCanvas.Children.Add(square);
        }
    }

    /// <summary>The topmost adjustable item under the point (shares of the picture), or -1.</summary>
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
        if (area.Width <= 0 || Layout is null) return;
        var point = e.GetCurrentPoint(SentAdjustCanvas);
        var p = point.Position;
        double fx = (p.X - area.X) / area.Width, fy = (p.Y - area.Y) / area.Height;

        if (point.Properties.IsRightButtonPressed)
        {
            int hit = AdjustItemAt(fx, fy);
            if (hit >= 0) _adjustIndex = hit;
            ShowAdjustSelection();
            ShowAdjustMenu(hit);
            e.Handled = true;
            return;
        }
        if (!point.Properties.IsLeftButtonPressed) return;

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
        if (_adjustLive == _adjustStart || _template is null) { ShowAdjustSelection(); return; }
        _working ??= _template.Copy();
        var item = _working.Items[_adjustIndex];
        (item.X, item.Y, item.Width, item.Height) = _adjustLive;
        ShowAdjustSelection();
        Refit(auto: true);
    }

    private void ShowAdjustMenu(int hit)
    {
        var menu = new ContextMenu();
        if (hit >= 0)
        {
            var hide = new MenuItem { Header = "Hide for this picture" };
            hide.Click += (_, _) =>
            {
                if (_template is null) return;
                _working ??= _template.Copy();
                _working.Items[hit].Hidden = true;
                _adjustIndex = -1;
                ShowAdjustSelection();
                Refit(auto: true);
            };
            menu.Items.Add(hide);
        }
        int hidden = Layout?.Items.Count(i => i.Hidden) ?? 0;
        if (hidden > 0)
        {
            var show = new MenuItem { Header = hidden == 1 ? "Show the hidden item" : $"Show the {hidden} hidden items" };
            show.Click += (_, _) =>
            {
                if (_working is null) return;
                foreach (var i in _working.Items) i.Hidden = false;
                Refit(auto: true);
            };
            menu.Items.Add(show);
        }
        if (menu.Items.Count == 0) return;
        SentAdjustCanvas.ContextMenu = menu;
        menu.Open(SentAdjustCanvas);
    }
}
