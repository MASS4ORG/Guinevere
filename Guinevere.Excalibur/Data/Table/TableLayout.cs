namespace Guinevere;

/// <summary>
/// The resolved column geometry of one frame: how wide each visible column is and where it starts.
/// Header and rows read the same instance, so their cells always line up.
/// </summary>
sealed class TableLayout
{
    TableLayout(TableColumn[] columns, TableLength[] lengths, ColumnBand band)
    {
        Columns = columns;
        Lengths = lengths;
        Band = band;
    }

    /// <summary>The visible columns in display order: left-pinned, then scrolling, then right-pinned.</summary>
    public TableColumn[] Columns { get; }

    /// <summary>How each column's width was decided, which a resize reads to know what kind of column it changes.</summary>
    public TableLength[] Lengths { get; }

    /// <summary>The resolved geometry the widths, offsets, pin groups and window come from.</summary>
    internal ColumnBand Band { get; }

    /// <summary>The width of each column.</summary>
    public float[] Widths => Band.Widths;

    /// <summary>The distance from the left edge to each column's start; the entry past the end holds the total.</summary>
    public float[] Offsets => Band.Offsets;

    /// <summary>The width of every column together.</summary>
    public float Total => Band.Total;

    /// <summary>How many leading columns are pinned left; they never scroll.</summary>
    public int LeftCount => Band.LeftCount;

    /// <summary>The index of the first right-pinned column; the columns from here to the end are pinned right.</summary>
    public int RightStart => Band.RightStart;

    /// <summary>The width of the left-pinned columns together.</summary>
    public float LeftWidth => Band.LeftWidth;

    /// <summary>The width of the right-pinned columns together.</summary>
    public float RightWidth => Band.RightWidth;

    /// <summary>
    /// Decides every column's width. Fixed and auto columns take their size within their limits, and star
    /// columns split what is left by weight; a share outside a column's limits pins it there and the
    /// rest is shared again. When nothing is left, star columns take their minimum and the table scrolls.
    /// </summary>
    /// <param name="columns">The visible columns in display order.</param>
    /// <param name="lengths">How each column's width is decided: its definition or what the user chose.</param>
    /// <param name="viewportWidth">The width the columns fill.</param>
    /// <param name="autoWidths">The header-sized width of each column, read for auto columns.</param>
    public static TableLayout Resolve(TableColumn[] columns, TableLength[] lengths, float viewportWidth,
        float[] autoWidths)
    {
        var specs = new ColumnSpec[columns.Length];
        for (var i = 0; i < columns.Length; i++)
        {
            var column = columns[i];
            specs[i] = new ColumnSpec(lengths[i], column.MinWidth, column.MaxWidth, column.Pin);
        }

        var band = new ColumnBand();
        band.Resolve(specs, viewportWidth, autoWidths);
        return new TableLayout(columns, lengths, band);
    }

    /// <summary>
    /// The scrolling columns whose cells touch the space the pinned columns leave in view, widened by
    /// <paramref name="overscan"/> on each side. Pinned columns are not in the window; they are always built.
    /// </summary>
    /// <param name="scrollX">How far the scrolling columns are scrolled sideways.</param>
    /// <param name="viewportWidth">The width the whole table shows, pinned columns included.</param>
    /// <param name="overscan">Columns kept built beyond each edge.</param>
    public (int First, int Last) Window(float scrollX, float viewportWidth, int overscan) =>
        Band.Window(scrollX, viewportWidth, overscan);
}
