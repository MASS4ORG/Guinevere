namespace Guinevere;

/// <summary>
/// Everything one frame of a table builds from, gathered once so the parts of the table pass a single value
/// instead of a dozen arguments.
/// </summary>
/// <typeparam name="TRow">The type of a row.</typeparam>
readonly record struct TableBuild<TRow>(Gui Gui, TableState State, ITableViewSource<TRow> Source,
    TableColumn<TRow>[] Shown, TableOptions Options, TableOptions<TRow>? Typed, TableMetrics Metrics, TableLayout Layout,
    int FirstColumn, int LastColumn, ControlNode Node, bool Enabled);

public static partial class ControlsExtensions
{
    const int OddBit = 1;
    const int SelectedBit = 2;
    const int CurrentBit = 4;

    // Every combination of the row's states, so a row's modifiers are looked up and never built.
    static readonly string[][] RowModifierSets =
    [
        [], ["odd"], ["selected"], ["odd", "selected"],
        ["current"], ["odd", "current"], ["selected", "current"], ["odd", "selected", "current"]
    ];

    /// <summary>Centres a cell's content down the row unless the sheet placed it.</summary>
    static void CenterVerticallyUnlessStyled(LayoutNode node)
    {
        if (node.Style.AlignContentVertical.IsZero)
        {
            node.AlignContentY(0.5f);
        }
    }

    /// <summary>
    /// One body row: the built scrolling cells, with spacers for the ones skipped, then the pinned cells of the
    /// row over the body where the pinned columns sit, then the row's details when it is expanded.
    /// </summary>
    static void TableRow<TRow>(in TableBuild<TRow> b, int row)
    {
        var (gui, state, source, _, _, _, metrics, layout, firstColumn, lastColumn, _, _) = b;
        var (slot, stripe) = RowSlot(state.Cache, source, row);
        var key = TableCache.Key(slot, source);
        var item = source[row];
        var selection = state.Selection;
        var states = ((stripe & 1) == 1 ? OddBit : 0) | (selection.Contains(key) ? SelectedBit : 0)
                                                 | (selection.CurrentKey == key ? CurrentBit : 0);
        var modifiers = RowModifierSets[states];
        var rowNode = gui.StyledNode("table-row", id: TableCache.RowId(slot), modifiers: modifiers)
            .Width(layout.Total).Direction(Axis.Horizontal);
        VirtualRows.FixedPitch(rowNode, metrics.RowHeight);
        using (rowNode.Enter())
        {
            RowInteraction(b, row, key, item);
            PublishRowSemantics(b, slot, item, row, key);
            VirtualRows.SpacerX(gui, TableCache.PadLeftId(slot), layout.Offsets[firstColumn], metrics.RowHeight);
            for (var c = firstColumn; c < lastColumn; c++)
            {
                TableCell(b, slot, item, c);
            }

            VirtualRows.SpacerX(gui, TableCache.PadRightId(slot), layout.Total - layout.Offsets[lastColumn],
                metrics.RowHeight);

            PinnedRowStrips(b, slot, item, modifiers, row, key);
        }

        if (b.Typed?.RowDetails is { } details && state.Expansion.DetailHeight(key, row) is var height and > 0f)
        {
            RowDetails(b, details, slot, item, row, height);
        }
    }

    static (TableRowSlot Slot, long Stripe) RowSlot<TRow>(TableCache cache, ITableViewSource<TRow> source, int row)
    {
        if (source is not StreamingTableSource<TRow> stream)
        {
            return (cache.Slot(row), row);
        }

        var sequence = stream.GetSequence(row);
        return (cache.Slot(row, sequence, stream.HasSortedRows), stream.HasSortedRows ? row : sequence);
    }

    /// <summary>Builds absolute strips that stay beside the scrolling cells and follow the row vertically.</summary>
    static void PinnedRowStrips<TRow>(in TableBuild<TRow> b, TableRowSlot slot, TRow item,
        IReadOnlyList<string> modifiers, int row, string key)
    {
        var (gui, state, _, shown, _, _, _, layout, _, _, _, _) = b;
        if (layout.LeftCount == 0 && layout.RightStart == shown.Length)
        {
            return;
        }

        var scroll = BodyScroll(gui, state);
        if (layout.LeftCount > 0)
        {
            PinnedStrip(b, slot, item, TablePin.Left, 0, layout.LeftCount, new Vector2(0f, -scroll.Y),
                modifiers, row, key);
        }

        if (layout.RightStart < shown.Length)
        {
            PinnedStrip(b, slot, item, TablePin.Right, layout.RightStart, shown.Length,
                new Vector2(state.FrameViewportWidth - layout.RightWidth, -scroll.Y), modifiers, row, key);
        }
    }

    /// <summary>The content below an expanded row, in a node as wide as the columns and as tall as the provider said.</summary>
    static void RowDetails<TRow>(in TableBuild<TRow> b, ITableRowDetails<TRow> details, TableRowSlot slot, TRow item,
        int row, float height)
    {
        var gui = b.Gui;
        using (gui.StyledNode("table-details", id: TableCache.DetailsId(slot))
                   .Width(b.Layout.Total).Height(height).Direction(Axis.Vertical).Enter())
        {
            gui.ClipContent();
            details.Render(gui, new TableRowContext<TRow>(row, item, new RowIdentity(slot.Key!), b.State),
                b.Layout.Total, height);
        }
    }

    /// <summary>
    /// The pinned cells of one row, laid over the body where the scrolling cells pass beneath them. The strip
    /// is a child of its row, placed at <paramref name="at"/> from the row's own box. It is opaque and blocks the
    /// pointer, so a cell scrolled beneath it gets no hover or click of its own; the strip takes the row's click
    /// for it, and the wheel over it is handed to the body.
    /// </summary>
    static void PinnedStrip<TRow>(in TableBuild<TRow> b, TableRowSlot slot, TRow item, TablePin pin, int firstColumn,
        int lastColumn, Vector2 at, IReadOnlyList<string> modifiers, int row, string key)
    {
        var gui = b.Gui;
        var width = pin == TablePin.Left ? b.Layout.LeftWidth : b.Layout.RightWidth;
        var strip = gui.StyledNode("table-pinned", id: TableCache.PinnedId(slot, pin), modifiers: modifiers)
            .Absolute(at.X, at.Y).Width(width).Direction(Axis.Horizontal).BlockInput();
        SizeUnlessStyled(strip, null, Size.Pixels(b.Metrics.RowHeight));
        using (strip.Enter())
        {
            RowInteraction(b, row, key, item);
            for (var c = firstColumn; c < lastColumn; c++)
            {
                TableCell(b, slot, item, c);
            }

            if (gui.Pass == Pass.Pass2Render)
            {
                ForwardWheel(gui);
            }
        }
    }

    /// <summary>
    /// The body's scroll offset as this frame's layout reads it. The state is the one the body applies to its
    /// rows, so the header and the pinned strips line up with the cells in the same frame.
    /// </summary>
    static Vector2 BodyScroll(Gui gui, TableState state) =>
        gui.GetScrollState("table/body")?.ScrollOffset ?? new Vector2(state.FrameScrollX, state.FrameScrollY);

    /// <summary>
    /// Scrolls the body by the wheel while the pointer is over a pinned strip. The strip blocks the body's own
    /// wheel handling there, so the strip passes the wheel on, one step at a time, as the body would take it.
    /// </summary>
    static void ForwardWheel(Gui gui)
    {
        var wheel = gui.Input.MouseWheelDelta;
        if (Math.Abs(wheel) <= 0.01f || !gui.CurrentNode.GetInteractable().OnHover())
        {
            return;
        }

        var shift = gui.Input.IsKeyDown(KeyboardKey.LeftShift) || gui.Input.IsKeyDown(KeyboardKey.RightShift);
        gui.ScrollBy("table/body", shift ? new Vector2(-wheel * 50f, 0f) : new Vector2(0f, -wheel * 50f));
    }

    static void TableCell<TRow>(in TableBuild<TRow> b, TableRowSlot slot, TRow item, int index)
    {
        var gui = b.Gui;
        var column = b.Shown[index];
        var width = b.Layout.Widths[index];
        var cell = gui.StyledNode("table-cell", column.Classes, b.State.Cache.CellId(slot, index))
            .Width(width).Direction(Axis.Horizontal);
        SizeUnlessStyled(cell, null, Size.Pixels(b.Metrics.RowHeight));
        PadUnlessStyled(cell, b.Metrics.CellPadding, 0f);
        CenterVerticallyUnlessStyled(cell);
        using (cell.Enter())
        {
            gui.ClipContent();
            column.RenderCell(gui, item, new TableCellFrame<TRow>(slot.Row, index, slot, b.State.Cache, b.Source,
                b.State, b.Metrics.FontSize, width, b.Metrics.RowHeight));
            PublishCellSemantics(b, slot, item, index);
        }
    }
}
