namespace Autoformers;

/// <summary>Layout nodes of the unframed groups: horizontal rows and their cells, vertical stacks and titled regions.
/// </summary>
static partial class FormGroups
{
    /// <summary>The group's box, not yet entered. A framed group pads by its compartment inset; a vertical group pads
    /// its top and bottom; the other unframed groups add nothing around their members.</summary>
    static LayoutNode GroupNode(Gui gui, string id, FormStyle style, FormGroupKind kind, FormGroupStyle layout)
    {
        var node = gui.Node(-1, -1, $"{id}/group").Direction(Axis.Vertical).Gap(2f).Width(Size.Expand());
        switch (kind)
        {
            case FormGroupKind.Horizontal or FormGroupKind.Title:
                return node;
            case FormGroupKind.Vertical:
                return node.Padding(layout.PaddingTop, 0f, layout.PaddingBottom, 0f);
            default:
                var inset = style.CompartmentPadding;
                return node.Padding(inset, inset, inset, inset);
        }
    }

    /// <summary>The cell of one member in a horizontal row, not yet entered. It takes the member's width, bounds,
    /// margins and padding in Odin's units and shares the remaining space when it sets no width.</summary>
    internal static LayoutNode CellNode(Gui gui, string id, FormCellStyle cell) =>
        gui.Node(-1, -1, id).Direction(Axis.Vertical)
            .Width(cell.Width > 0f ? GroupSize(cell.Width) : Size.Expand())
            .MinWidth(GroupBound(cell.MinWidth)).MaxWidth(GroupBound(cell.MaxWidth))
            .Margin(0f, GroupSize(cell.MarginRight), 0f, GroupSize(cell.MarginLeft))
            .Padding(0f, GroupSize(cell.PaddingRight), 0f, GroupSize(cell.PaddingLeft));

    /// <summary>The spacer between two cells when the gap is a fraction of the row; null when the body gap applies.
    /// </summary>
    internal static LayoutNode? GapNode(Gui gui, string id, float gap) =>
        gap > 0f && gap <= 1f ? gui.Node(-1, -1, id).Width(Size.Percentage(gap)) : null;

    /// <summary>The body gap in pixels: a gap above 1 is pixels, a fractional gap is drawn by spacer nodes.</summary>
    static float PixelGap(float gap) => gap > 1f ? gap : 0f;

    /// <summary>Reads an Odin-style size: 0 is unset, 0 to 1 is a fraction of the parent, larger values are pixels.
    /// </summary>
    static Size GroupSize(float value) =>
        value <= 0f ? default : value <= 1f ? Size.Percentage(value) : Size.Pixels(value);

    /// <summary>Reads an optional bound: 0 sets none, otherwise the same units as <see cref="GroupSize"/>.</summary>
    static Size? GroupBound(float value) => value > 0f ? GroupSize(value) : null;

    /// <summary>A title group's heading: its title, subtitle and line. The subtitle may be a <c>$member</c> reference,
    /// read once per frame so both passes size the same text.</summary>
    static bool DrawTitleHeading(Gui gui, string title, string id, IReadOnlyList<FormField> fields,
        FormRenderContext context, FormGroupStyle layout)
    {
        var subtitle = layout.Subtitle is { } source && fields.Count > 0
            ? context.Presented($"{id}/subtitle", gui.Pass, () => PresentationMember.Text(fields[0], source))
            : layout.Subtitle;
        TitleDrawer.DrawHeading(gui, id, title, subtitle, layout.Alignment, layout.HorizontalLine, layout.BoldTitle);
        return true;
    }
}
