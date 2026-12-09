// OverlayGeometry.cs - moving and resizing a template item by dragging (0.9.0): the template editor and the
// Send tab's As sent picture both use it. An item can be resized from any of its four corners (Dan, Dec 8, 2026),
// so one against an edge (a received picture or circle starts at the top right) grows from the side with room.
// Everything is in shares of the picture (0 to 1), as the items are; nothing goes outside the picture.

namespace RFpix.Templates;

/// <summary>Which corner of an item is being dragged.</summary>
public enum OverlayCorner { TopLeft, TopRight, BottomLeft, BottomRight }

public static class OverlayGeometry
{
    /// <summary>The smallest an item can be made, as a share of the picture.</summary>
    public const double MinSize = 0.02;

    /// <summary>An item's place after dragging it by (dx, dy): moved, kept inside the picture.</summary>
    public static (double X, double Y) Moved((double X, double Y, double W, double H) start, double dx, double dy) =>
        (Math.Clamp(start.X + dx, 0, Math.Max(0, 1 - start.W)), Math.Clamp(start.Y + dy, 0, Math.Max(0, 1 - start.H)));

    /// <summary>An item's rectangle after dragging one corner by (dx, dy): the opposite corner stays put; the item
    /// keeps at least <see cref="MinSize"/> and stays inside the picture.</summary>
    public static (double X, double Y, double W, double H) Resized((double X, double Y, double W, double H) start,
                                                                     OverlayCorner corner, double dx, double dy)
    {
        double left = start.X, top = start.Y, right = start.X + start.W, bottom = start.Y + start.H;
        bool moveLeft = corner is OverlayCorner.TopLeft or OverlayCorner.BottomLeft;
        bool moveTop = corner is OverlayCorner.TopLeft or OverlayCorner.TopRight;
        if (moveLeft) left = Math.Clamp(left + dx, 0, right - MinSize);
        else right = Math.Clamp(right + dx, left + MinSize, 1);
        if (moveTop) top = Math.Clamp(top + dy, 0, bottom - MinSize);
        else bottom = Math.Clamp(bottom + dy, top + MinSize, 1);
        return (left, top, right - left, bottom - top);
    }

    /// <summary>The corner of the rectangle (in pixels on screen) within <paramref name="reach"/> of the point, if any.</summary>
    public static OverlayCorner? CornerAt(double px, double py, double x, double y, double w, double h, double reach)
    {
        foreach (var (corner, cx, cy) in new[]
                 {
                     (OverlayCorner.BottomRight, x + w, y + h), (OverlayCorner.TopRight, x + w, y),
                     (OverlayCorner.BottomLeft, x, y + h), (OverlayCorner.TopLeft, x, y),
                 })
            if (Math.Abs(px - cx) <= reach && Math.Abs(py - cy) <= reach) return corner;
        return null;
    }

    /// <summary>The four corners' points, for drawing their squares.</summary>
    public static IEnumerable<(double X, double Y)> Corners(double x, double y, double w, double h) =>
        new[] { (x, y), (x + w, y), (x, y + h), (x + w, y + h) };
}
