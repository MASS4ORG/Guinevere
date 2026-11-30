namespace Guinevere;

public static partial class ControlsExtensions
{
    /// <summary>
    /// Pads and spaces the row node. Without columns the row carries the indent itself; with them the indent moves
    /// into the name cell, the cells sit flush, and only the right edge keeps the content padding.
    /// </summary>
    static void SpaceRow(LayoutNode rowNode, TreeViewMetrics theme, TreeItem item,
        IReadOnlyList<TreeViewColumn>? columns)
    {
        if (columns is { Count: > 0 })
        {
            rowNode.Padding(0f, theme.ContentPadding, 0f, 0f).Gap(0f);
        }
        else
        {
            rowNode.Padding((item.Depth * theme.IndentWidth) + theme.ContentPadding, 0).Gap(4f);
        }
    }

    /// <summary>The row's name cell, which takes the width the columns leave, then one cell per column.</summary>
    static void RenderColumnRow(Gui gui, TreeViewState state, TreeViewMetrics theme, TreeItem item, TreeRowIds ids,
        IReadOnlyList<TreeViewColumn> columns, bool isEditing, bool isSelected, Action<TreeItem, string>? onRename)
    {
        ids.EnsureColumns(columns);

        var name = gui.StyledNode("tree-name", id: ids.Name)
            .Width(Size.Expand()).Height(theme.RowHeight).Direction(Axis.Horizontal).Gap(4f)
            .Padding(0f, 0f, 0f, (item.Depth * theme.IndentWidth) + theme.ContentPadding);
        using (name.Enter())
        {
            gui.ClipContent();
            RenderRowParts(gui, state, theme, item, ids, isEditing, isSelected, onRename);
        }

        for (var i = 0; i < columns.Count; i++)
        {
            RenderColumnCell(gui, theme, item, columns[i], ids.ColumnIds[i]);
        }
    }

    static void RenderColumnCell(Gui gui, TreeViewMetrics theme, TreeItem item, TreeViewColumn column, string id)
    {
        var cell = gui.StyledNode("tree-cell", column.Classes, id)
            .Width(column.Width).Direction(Axis.Horizontal).BlockInput(column.Interactive);
        SizeUnlessStyled(cell, null, Size.Pixels(theme.RowHeight));
        CenterVerticallyUnlessStyled(cell);
        using (cell.Enter())
        {
            gui.ClipContent();
            column.Render(gui, item);
        }
    }
}
