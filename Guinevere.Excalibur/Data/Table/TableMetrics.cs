namespace Guinevere;

/// <summary>
/// The table's measurements from the stylesheet, shared by layout and rendering for one frame.
/// </summary>
readonly record struct TableMetrics(float RowHeight, float HeaderHeight, float CellPadding, float FontSize)
{
    /// <summary>The cell and header text size when the sheet sets none on the <c>table</c>.</summary>
    public const float DefaultFontSize = 12f;

    const float DefaultRowHeight = 24f;
    const float DefaultHeaderHeight = 28f;
    const float DefaultCellPadding = 8f;

    /// <summary>
    /// Reads the header height, horizontal cell inset and font size in the <c>table</c> scope.
    /// </summary>
    public static TableMetrics Read(Gui gui, float fontSize) =>
        new(DefaultRowHeight,
            StyleMetric.Read(gui.ResolvePart("table-header"), "height", DefaultHeaderHeight),
            StyleMetric.Read(gui.ResolvePart("table-cell"), "inset", DefaultCellPadding, true),
            StyleMetric.Valid(fontSize, DefaultFontSize));

    /// <summary>Resolves the uniform row height in the <c>table-body</c> scope.</summary>
    public TableMetrics WithRowHeight(Gui gui) =>
        this with { RowHeight = StyleMetric.Read(gui.ResolvePart("table-row"), "height", DefaultRowHeight) };
}

/// <summary>Reads pixel measurements for virtualized controls.</summary>
static class StyleMetric
{
    /// <summary>Reads a finite pixel length or returns the control's fallback.</summary>
    public static float Read(ResolvedStyle style, string property, float fallback, bool allowZero = false) =>
        StyleValue.TryLength(style.Get(property), out var value, out var percent) && !percent
            ? Valid(value, fallback, allowZero) : fallback;

    /// <summary>Uses the fallback when the resolved value cannot size the part.</summary>
    public static float Valid(float value, float fallback, bool allowZero = false) =>
        float.IsFinite(value) && (allowZero ? value >= 0f : value > 0f) ? value : fallback;
}
