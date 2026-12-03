namespace Guinevere;

/// <summary>
/// Placement math for overlays: centering in bounds, clamping inside them, anchoring below or above a rect and
/// putting a submenu beside its parent. Sizes come from the caller, so the math never depends on a visual style.
/// </summary>
public static class OverlayPlacement
{
    /// <summary>The gap an overlay keeps from the edge of its bounds when clamped.</summary>
    public const float EdgeInset = 2f;

    /// <summary>
    /// The top-left corner that centers an overlay of <paramref name="size"/> in <paramref name="bounds"/>.
    /// </summary>
    public static Vector2 Center(Rect bounds, Vector2 size) => new(
        bounds.X + (bounds.W - size.X) * 0.5f,
        bounds.Y + (bounds.H - size.Y) * 0.5f);

    /// <summary>
    /// Moves <paramref name="position"/> so an overlay of <paramref name="size"/> stays inside
    /// <paramref name="bounds"/>; an overlay larger than the bounds sticks to the top-left inset.
    /// </summary>
    public static Vector2 Clamp(Rect bounds, Vector2 position, Vector2 size, float inset = EdgeInset)
    {
        var left = bounds.X + inset;
        var top = bounds.Y + inset;
        var right = Math.Max(left, bounds.X + bounds.W - inset - size.X);
        var bottom = Math.Max(top, bounds.Y + bounds.H - inset - size.Y);
        return new Vector2(Math.Clamp(position.X, left, right), Math.Clamp(position.Y, top, bottom));
    }

    /// <summary>The corner that centers an overlay in <paramref name="bounds"/>, kept inside them.</summary>
    public static Vector2 CenterClamped(Rect bounds, Vector2 size) => Clamp(bounds, Center(bounds, size), size);

    /// <summary>
    /// Places an overlay below <paramref name="anchor"/>, flips it above when it does not fit below but fits above,
    /// and clamps the result inside <paramref name="bounds"/>.
    /// </summary>
    public static Vector2 Anchored(Rect bounds, Rect anchor, Vector2 size, float gap = 0f)
    {
        var below = anchor.Y + anchor.H + gap;
        var above = anchor.Y - gap - size.Y;
        var fitsBelow = below + size.Y <= bounds.Y + bounds.H - EdgeInset;
        var fitsAbove = above >= bounds.Y + EdgeInset;
        var y = !fitsBelow && fitsAbove ? above : below;
        return Clamp(bounds, new Vector2(anchor.X, y), size);
    }

    /// <summary>
    /// Places a submenu of <paramref name="width"/> to the right of <paramref name="parent"/> level with the row
    /// at <paramref name="rowOffset"/>, flipping to the left when the right side overflows and the left fits.
    /// </summary>
    public static Vector2 Beside(Rect bounds, Rect parent, float rowOffset, float width)
    {
        var right = parent.X + parent.W;
        var overflows = right + width > bounds.X + bounds.W;
        var x = overflows && parent.X - width >= bounds.X ? parent.X - width : right;
        return new Vector2(x, parent.Y + rowOffset);
    }
}
