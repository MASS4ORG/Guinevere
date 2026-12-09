using System.Runtime.CompilerServices;

namespace Guinevere;

/// <summary>
/// Resolution of padding, margins, gaps and alignment from <see cref="Size"/> values, and the distribution of free
/// space along a flow between expanding gaps, expanding margins and <see cref="SpacingTypes"/>.
/// </summary>
public partial class LayoutNode
{
    /// <summary>The parent's content box size, which this node's padding and margins resolve against.</summary>
    Vector2 _spacingBasis;

    // Padding and margins resolved for the current basis; layout reads them many times per child.
    float _paddingTop, _paddingRight, _paddingBottom, _paddingLeft;
    float _marginTop, _marginRight, _marginBottom, _marginLeft;
    float _marginTopWeight, _marginRightWeight, _marginBottomWeight, _marginLeftWeight;

    /// <summary>The distance between consecutive flow children that the last flow pass placed.</summary>
    float _resolvedGap;

    /// <summary>Whether padding, margins and gap need no basis, so intrinsic sizes can be cached bottom-up.</summary>
    bool _spacingIsPixels = true;

    /// <summary>Resolved top padding in pixels.</summary>
    public float PaddingTopPixels => _paddingTop;

    /// <summary>Resolved right padding in pixels.</summary>
    public float PaddingRightPixels => _paddingRight;

    /// <summary>Resolved bottom padding in pixels.</summary>
    public float PaddingBottomPixels => _paddingBottom;

    /// <summary>Resolved left padding in pixels.</summary>
    public float PaddingLeftPixels => _paddingLeft;

    /// <summary>Resolved top margin in pixels; an expand weight adds free space when placed.</summary>
    public float MarginTopPixels => _marginTop;

    /// <summary>Resolved right margin in pixels; an expand weight adds free space when placed.</summary>
    public float MarginRightPixels => _marginRight;

    /// <summary>Resolved bottom margin in pixels; an expand weight adds free space when placed.</summary>
    public float MarginBottomPixels => _marginBottom;

    /// <summary>Resolved left margin in pixels; an expand weight adds free space when placed.</summary>
    public float MarginLeftPixels => _marginLeft;

    /// <summary>
    /// The gap in pixels between consecutive flow children as the last layout placed them, margins excluded; for a
    /// wrap it is the gap within a line. Zero without flow children.
    /// </summary>
    public float ResolvedGapPixels => _resolvedGap;

    float HorizontalPadding => _paddingLeft + _paddingRight;

    float VerticalPadding => _paddingTop + _paddingBottom;

    float HorizontalMargin => _marginLeft + _marginRight;

    float VerticalMargin => _marginTop + _marginBottom;

    /// <summary>Re-reads the spacing style; call after padding, margins or gap change.</summary>
    void RefreshSpacing()
    {
        ref readonly var style = ref Style;
        _spacingIsPixels = style.SpacingIsPixels;
        if (_spacingIsPixels)
        {
            var padding = style.PaddingPixels;
            var margin = style.MarginPixels;
            (_paddingTop, _paddingRight, _paddingBottom, _paddingLeft) = (padding.X, padding.Y, padding.Z, padding.W);
            (_marginTop, _marginRight, _marginBottom, _marginLeft) = (margin.X, margin.Y, margin.Z, margin.W);
            _marginTopWeight = _marginRightWeight = _marginBottomWeight = _marginLeftWeight = 0f;
            return;
        }

        RefreshRelativeSpacing();
    }

    /// <summary>Spacing that needs a basis; apart so the pixel-only path of <see cref="RefreshSpacing"/> stays small.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    void RefreshRelativeSpacing()
    {
        ref readonly var style = ref Style;
        _marginTopWeight = style.MarginTopWeight;
        _marginRightWeight = style.MarginRightWeight;
        _marginBottomWeight = style.MarginBottomWeight;
        _marginLeftWeight = style.MarginLeftWeight;
        ResolveSpacing();
    }

    /// <summary>Sets the content box padding and margins resolve against, re-resolving relative ones.</summary>
    void SetSpacingBasis(Vector2 basis)
    {
        _spacingBasis = basis;
        if (!_spacingIsPixels)
        {
            ResolveSpacing();
        }
    }

    void ResolveSpacing()
    {
        ref readonly var style = ref Style;
        _paddingTop = ResolveEdge(style.PaddingTop, horizontal: false);
        _paddingRight = ResolveEdge(style.PaddingRight, horizontal: true);
        _paddingBottom = ResolveEdge(style.PaddingBottom, horizontal: false);
        _paddingLeft = ResolveEdge(style.PaddingLeft, horizontal: true);
        _marginTop = ResolveEdge(style.MarginTop, horizontal: false);
        _marginRight = ResolveEdge(style.MarginRight, horizontal: true);
        _marginBottom = ResolveEdge(style.MarginBottom, horizontal: false);
        _marginLeft = ResolveEdge(style.MarginLeft, horizontal: true);
    }

    float ResolveEdge(in Size value, bool horizontal)
    {
        if (value.IsPixelsOnly)
        {
            return value.PixelsContribution;
        }

        var along = horizontal ? _spacingBasis.X : _spacingBasis.Y;
        var across = horizontal ? _spacingBasis.Y : _spacingBasis.X;
        return value.ResolveBasis(along, across) + ResolveReferences(value, horizontal);
    }

    /// <summary>The fixed part of one gap for a content box; its expand weight is shared during placement.</summary>
    /// <param name="along">Content size along the flow.</param>
    /// <param name="across">Content size across the flow.</param>
    float GapPixels(float along, float across) =>
        Style.GapIsPixels ? Style.GapPixels : RelativeGapPixels(along, across);

    [MethodImpl(MethodImplOptions.NoInlining)]
    float RelativeGapPixels(float along, float across) =>
        Style.Gap.ResolveBasis(along, across) + ResolveReferences(Style.Gap, Style.Direction == Axis.Horizontal);

    /// <summary>Gives every child the content box its padding and margins resolve against.</summary>
    void SetChildSpacingBasis(Vector2 contentSize)
    {
        foreach (var child in ChildNodes)
        {
            child.SetSpacingBasis(contentSize);
        }
    }

    /// <summary>An alignment offset: its percentage of the free space plus its pixel offset.</summary>
    float ResolveAlignment(in Size alignment, float free, bool horizontal) =>
        alignment.PixelsContribution + alignment.PercentageContribution * free
        + (alignment.References.IsEmpty ? 0f : ResolveReferences(alignment, horizontal));

    /// <summary>An alignment offset read from a style slot, without building the value unless it has references.</summary>
    float ResolveAlignment(in LayoutStyle style, int slot, float free, bool horizontal) => style.IsSimple(slot)
        ? style.PixelsAndPercentage(slot, free)
        : ResolveComplexAlignment(style, slot, free, horizontal);

    [MethodImpl(MethodImplOptions.NoInlining)]
    float ResolveComplexAlignment(in LayoutStyle style, int slot, float free, bool horizontal) =>
        ResolveAlignment(style.Read(slot), free, horizontal);

    /// <summary>How free space along a flow is placed before the first child, per gap and per expand weight.</summary>
    /// <param name="Leading">Offset of the first child.</param>
    /// <param name="Between">Space added to every gap.</param>
    /// <param name="PerWeight">Space each unit of margin expand weight receives.</param>
    readonly record struct FlowDistribution(float Leading, float Between, float PerWeight);

    /// <summary>
    /// Distributes free space along the flow. Expanding sizes take it first; otherwise expanding gaps, expanding
    /// margins and <see cref="SpacingTypes"/> share it; whatever remains is placed by the content alignment.
    /// </summary>
    FlowDistribution DistributeFlow(float free, bool horizontal, bool sizesExpand)
    {
        free = Math.Max(0f, free);
        var (leading, between, trailing) = SpacingWeights(Style.Spacing);
        between += Style.GapExpandWeight;
        var weights = AddMarginWeights(leading + trailing + between * (FlowChildren.Count - 1), horizontal);
        if (sizesExpand || weights <= 0f || free <= 0f)
        {
            return AlignedFlow(free, horizontal);
        }

        var perWeight = free / weights;
        return new FlowDistribution(leading * perWeight, between * perWeight, perWeight);
    }

    float AddMarginWeights(float weights, bool horizontal)
    {
        foreach (var child in FlowChildren)
        {
            weights += horizontal
                ? child._marginLeftWeight + child._marginRightWeight
                : child._marginTopWeight + child._marginBottomWeight;
        }
        return weights;
    }

    /// <summary>Places the whole free space by the spacing's leading share, or by the content alignment when it has none.</summary>
    FlowDistribution AlignedFlow(float free, bool horizontal)
    {
        var leadingShare = LeadingShare(Style.Spacing);
        var offset = leadingShare >= 0f
            ? leadingShare * free
            : ResolveAlignment(Style, horizontal ? LayoutStyle.AlignContentXSlot : LayoutStyle.AlignContentYSlot,
                free, horizontal);
        return new FlowDistribution(offset, 0f, 0f);
    }

    static float LeadingShare(SpacingTypes spacing) => spacing switch
    {
        SpacingTypes.Start => 0f,
        SpacingTypes.Center => 0.5f,
        SpacingTypes.End => 1f,
        _ => -1f,
    };

    static (float Leading, float Between, float Trailing) SpacingWeights(SpacingTypes spacing) => spacing switch
    {
        SpacingTypes.SpaceBetween => (0f, 1f, 0f),
        SpacingTypes.SpaceAround => (0.5f, 1f, 0.5f),
        SpacingTypes.SpaceEvenly => (1f, 1f, 1f),
        _ => (0f, 0f, 0f),
    };

    /// <summary>
    /// A child's offset in the free space across the flow: expanding margins split it, otherwise the child's own
    /// alignment or this node's content alignment places it.
    /// </summary>
    float CrossOffset(LayoutNode child, float free, bool horizontal)
    {
        free = Math.Max(0f, free);
        var leading = horizontal ? child._marginLeftWeight : child._marginTopWeight;
        var trailing = horizontal ? child._marginRightWeight : child._marginBottomWeight;
        if (leading + trailing > 0f)
        {
            return free * leading / (leading + trailing);
        }

        return child.Style.HasAlignSelf
            ? ResolveAlignment(child.Style, LayoutStyle.AlignSelfSlot, free, horizontal)
            : ResolveAlignment(Style, horizontal ? LayoutStyle.AlignContentXSlot : LayoutStyle.AlignContentYSlot,
                free, horizontal);
    }

    /// <summary>The leading expand weight of a child's margin along a flow.</summary>
    static float LeadingMarginWeight(LayoutNode child, bool horizontal) =>
        horizontal ? child._marginLeftWeight : child._marginTopWeight;

    /// <summary>The trailing expand weight of a child's margin along a flow.</summary>
    static float TrailingMarginWeight(LayoutNode child, bool horizontal) =>
        horizontal ? child._marginRightWeight : child._marginBottomWeight;
}
