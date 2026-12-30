namespace Guinevere;

/// <summary>
/// Keeps text inside its container: when children ask for more width than there is, the longest texts in them give way
/// first. Sizes the caller set, expanding sizes and absolute nodes are left alone.
/// </summary>
public partial class LayoutNode
{
    /// <summary>Pixels children may exceed their container by before any shrinks, so rounding never does it.</summary>
    internal const float ShrinkTolerance = 0.5f;

    /// <summary>Halvings that bring the width cap within a hundredth of a pixel.</summary>
    const int ShrinkSteps = 18;

    /// <summary>The natural width of the text this node was sized to, or zero when it may not be shortened.</summary>
    internal float TextWidth { get; private set; }

    /// <summary>The room this node's text keeps inside a container that shrinks: about two letters and the marker.</summary>
    float _shortestText;

    /// <summary>Whether this node scrolls sideways to reach content wider than itself.</summary>
    internal bool ScrollsHorizontally { get; set; }

    /// <summary>
    /// Whether content wider than this node is reached by scrolling it or a container around it, so nothing needs to
    /// shrink. Only asked once content is too wide.
    /// </summary>
    bool OverflowIsScrolled
    {
        get
        {
            var node = this;
            while (node is { ScrollsHorizontally: false, _parent: not null, Style.WidthIsFixed: false }
                   && !node.Style.IsAbsolute)
            {
                node = node._parent;
            }

            return node.ScrollsHorizontally;
        }
    }

    /// <summary>Whether this node still has the width of its text, not one the caller set afterwards.</summary>
    bool HasTextWidth => TextWidth > 0f && Style.WidthIsFixed && Style.FixedWidth.Equals(TextWidth);

    bool CanShrink => HasTextWidth || !Style.HasWidth
        || (Style is { WidthIsFixed: false, WidthExpandWeight: 0f } && Style.WidthValue.FitContentContribution != 0f);

    /// <summary>
    /// Whether layout left the text drawn as this node less than its natural width, so it is drawn shortened. Known
    /// once layout ran, for callers that then show the whole text another way, such as in a tooltip.
    /// </summary>
    public bool IsTextShortened => ShortenedTextWidth(TextWidth) > 0f;

    /// <summary>Whether layout gave a node sized by its text less than that text's width.</summary>
    internal bool IsTextCut => HasTextWidth && _rect.W < TextWidth - ShrinkTolerance;

    /// <summary>Lets layout give this node less than the natural width of the text it was sized to.</summary>
    internal void AllowShorterText(float width, float lineHeight)
    {
        TextWidth = width;
        _shortestText = lineHeight * 1.5f;
    }

    /// <summary>
    /// The width a text node of <paramref name="textWidth"/> must be shortened to, or zero while the text fits or the
    /// node kept its natural width.
    /// </summary>
    internal float ShortenedTextWidth(float textWidth)
    {
        if (TextWidth <= 0f || (HasTextWidth && !IsTextCut))
        {
            return 0f;
        }

        var room = InnerRect.W;
        return textWidth > room + ShrinkTolerance ? Math.Max(room, 1f) : 0f;
    }

    /// <summary>A child's width across the flow or alone on a line, reduced to the space there is when it can be.</summary>
    float ShrinkAcross(LayoutNode child, float width, float available)
    {
        if (width <= available + ShrinkTolerance || !child.CanShrink || OverflowIsScrolled)
        {
            return width;
        }

        return Math.Clamp(available, Math.Min(child.WidthWithTextUpTo(0f), width), width);
    }

    /// <summary>
    /// Fits the children of a row into its width. One cap is lowered over every text inside them until the row fits,
    /// so short texts stay whole while long ones are shortened, however the texts are nested. Centered content, such as
    /// a button's label, first uses half the padding; the result is how far it then starts before the content box.
    /// </summary>
    float ShrinkAlong(float available, Span<float> widths)
    {
        var used = 0f;
        var widest = 0f;
        for (var i = 0; i < widths.Length; i++)
        {
            used += widths[i] + FlowChildren[i].HorizontalMargin;
            widest = Math.Max(widest, widths[i]);
        }

        if (used <= available + ShrinkTolerance || OverflowIsScrolled)
        {
            return 0f;
        }

        var least = UsedWidth(widths, 0f);
        if (least >= used)
        {
            return 0f;
        }

        var centered = AlignedFlow(1f, horizontal: true).Leading is > 0f and < 1f;
        var spare = centered ? Math.Min(PaddingLeftPixels, PaddingRightPixels) / 2f : 0f;
        if (used <= available + 2f * spare)
        {
            return (used - available) / 2f;
        }

        available += 2f * spare;

        var fits = 0f;
        var tooWide = widest;
        for (var step = 0; step < ShrinkSteps && least < available; step++)
        {
            var cap = (fits + tooWide) / 2f;
            (fits, tooWide) = UsedWidth(widths, cap) > available ? (fits, cap) : (cap, tooWide);
        }

        for (var i = 0; i < widths.Length; i++)
        {
            widths[i] = CappedWidth(FlowChildren[i], widths[i], fits);
        }

        return spare;
    }

    float UsedWidth(ReadOnlySpan<float> widths, float cap)
    {
        var used = 0f;
        for (var i = 0; i < widths.Length; i++)
        {
            used += CappedWidth(FlowChildren[i], widths[i], cap) + FlowChildren[i].HorizontalMargin;
        }

        return used;
    }

    static float CappedWidth(LayoutNode child, float width, float cap) =>
        child.CanShrink ? Math.Min(width, child.WidthWithTextUpTo(cap)) : width;

    /// <summary>
    /// The width this node needs when no text inside it is wider than <paramref name="cap"/>. Texts of a container
    /// keep a few letters, so a button or tab without room stays readable and overflows instead of going blank.
    /// </summary>
    float WidthWithTextUpTo(float cap)
    {
        var width = HasTextWidth ? Math.Min(TextWidth, cap)
            : Style.WidthIsFixed ? Style.FixedWidth
            : ScrollsHorizontally || (FlowChildren.Count == 0 && ContentMeasure is not null)
                ? Math.Min(_intrinsicContentWidth, cap + HorizontalPadding)
            : FlowChildren.Count == 0 ? _intrinsicContentWidth
            : ContentWidthWithTextUpTo(cap) + HorizontalPadding;
        return Style is { HasWidthBounds: true, WidthBoundsArePixels: true }
            ? ClampPixels(width, Style.MinWidthPixels, Style.MaxWidthPixels)
            : width;
    }

    float ContentWidthWithTextUpTo(float cap)
    {
        var isRow = Style.Direction == Axis.Horizontal && !Style.Wrap;
        var total = isRow ? (FlowChildren.Count - 1) * Style.GapPixels : 0f;
        foreach (var child in FlowChildren)
        {
            var width = child.WidthWithTextUpTo(child.HasTextWidth ? Math.Max(cap, child._shortestText) : cap)
                        + child.HorizontalMargin;
            total = isRow ? total + width : Math.Max(total, width);
        }

        return total;
    }
}
