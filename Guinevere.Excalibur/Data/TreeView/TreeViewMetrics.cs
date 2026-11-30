namespace Guinevere;

/// <summary>
/// The tree's measurements, read from the <c>tree-row</c>, <c>tree-expander</c> and <c>tree-icon</c> rules (and the
/// <c>treeview</c> font size) where virtualization needs them before the nodes exist; each falls back to a default.
/// </summary>
readonly record struct TreeViewMetrics(float RowHeight, float IndentWidth, float ContentPadding,
    float ExpanderWidth, float IconSize, float FontSize)
{
    /// <summary>The label font size when the sheet sets none on the <c>treeview</c>.</summary>
    public const float DefaultFontSize = 12f;

    const float DefaultRowHeight = 20f;
    const float DefaultIndentWidth = 14f;
    const float DefaultContentPadding = 6f;
    const float DefaultExpanderWidth = 10f;
    const float DefaultIconSize = 12f;

    /// <summary>
    /// Reads the metrics for the current <c>treeview</c> node: <c>tree-row</c> <c>height</c>, <c>indent</c> (per
    /// nesting level) and <c>inset</c> (left of the first level), <c>tree-expander</c> and <c>tree-icon</c>
    /// <c>width</c>.
    /// </summary>
    public static TreeViewMetrics Read(Gui gui, float fontSize)
    {
        var row = gui.ResolvePart("tree-row");
        return new TreeViewMetrics(
            StyleMetric.Read(row, "height", DefaultRowHeight),
            StyleMetric.Read(row, "indent", DefaultIndentWidth, true),
            StyleMetric.Read(row, "inset", DefaultContentPadding, true),
            StyleMetric.Read(gui.ResolvePart("tree-expander"), "width", DefaultExpanderWidth, true),
            StyleMetric.Read(gui.ResolvePart("tree-icon"), "width", DefaultIconSize, true),
            StyleMetric.Valid(fontSize, DefaultFontSize));
    }
}
