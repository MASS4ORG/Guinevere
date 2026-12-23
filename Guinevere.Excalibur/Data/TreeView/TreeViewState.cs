namespace Guinevere;

/// <summary>
/// What a tree remembers between frames: which rows are collapsed, which is selected, and the
/// viewport the last frame measured.
/// </summary>
public sealed class TreeViewState
{
    /// <summary>Rows whose ids stay cached; a window of rows never spans more, so scrolling reuses the slots.</summary>
    const int RowIdSlots = 256;

    readonly HashSet<string> _collapsed = [];
    readonly HashSet<string> _expanded = [];
    readonly TreeRowIds?[] _rowIds = new TreeRowIds?[RowIdSlots];

    /// <summary>The selected row's id, or null.</summary>
    public string? SelectedId
    {
        get => _selectedId;
        set => SetSelection(value is null ? [] : [value], value);
    }

    string? _selectedId;
    string? _anchor;

    internal string? SelectionAnchor { get => _anchor; set => _anchor = value; }
    IReadOnlyList<string> _selectedIds = Array.Empty<string>();

    /// <summary>Enables modifier clicks, range selection and Select All.</summary>
    public bool MultiSelect { get; set; }

    /// <summary>The selected row ids in selection order.</summary>
    public IReadOnlyList<string> SelectedIds => _selectedIds;

    /// <summary>The rows the last flatten left visible; each pass refills the one buffer instead of building a list.</summary>
    internal List<TreeItem> VisibleItems { get; } = [];

    /// <summary>Rows participating in keyboard and pointer ranges this frame, built when an input needs them.</summary>
    internal IReadOnlyList<string> VisibleIds
    {
        get
        {
            var ids = new string[VisibleItems.Count];
            for (var i = 0; i < ids.Length; i++)
            {
                ids[i] = VisibleItems[i].Id;
            }

            return ids;
        }
    }

    /// <summary>The node ids of one row, kept so a frame does not format them again.</summary>
    internal TreeRowIds RowIds(int row)
    {
        var slot = row % RowIdSlots;
        var ids = _rowIds[slot];
        if (ids is null || ids.Row != row)
        {
            _rowIds[slot] = ids = new TreeRowIds(row);
        }

        return ids;
    }

    /// <summary>Replaces selected rows and the active row without changing expansion.</summary>
    public void SetSelection(IEnumerable<string> ids, string? active = null)
    {
        var next = ids.Distinct(StringComparer.Ordinal).ToArray();
        _selectedIds = Array.AsReadOnly(next);
        _selectedId = active is not null && next.Contains(active) ? active : next.LastOrDefault();
        if (_anchor is null || !next.Contains(_anchor))
        {
            _anchor = _selectedId;
        }
    }

    /// <summary>Selects one row, toggles it, or extends the range from the last unmodified selection.</summary>
    public void Select(string id, IReadOnlyList<string> visible, bool toggle = false, bool range = false)
    {
        if (!MultiSelect || (!toggle && !range))
        {
            SetSelection([id], id);
            _anchor = id;
            return;
        }
        if (range)
        {
            SelectRange(id, visible, toggle);
        }
        else if (_selectedIds.Contains(id))
        {
            SetSelection(_selectedIds.Where(item => item != id), _selectedId);
        }
        else
        {
            SetSelection(_selectedIds.Append(id), id);
            _anchor = id;
        }
    }

    void SelectRange(string id, IReadOnlyList<string> visible, bool toggle)
    {
        var order = visible.ToList();
        var start = order.IndexOf(_anchor ?? id);
        var end = order.IndexOf(id);
        if (end < 0)
        {
            return;
        }

        if (start < 0)
        {
            start = end;
        }

        var savedAnchor = _anchor;
        var span = order.Skip(Math.Min(start, end)).Take(Math.Abs(end - start) + 1);
        SetSelection(toggle ? _selectedIds.Concat(span) : span, id);
        _anchor = savedAnchor;
    }

    /// <summary>
    /// How deep the tree opens before the user touches it. Rows at or below this depth start open,
    /// deeper ones start closed; one means only the roots are open. The default, zero, starts every
    /// row collapsed, so only the top-level items are visible until expanded. Rows the user has
    /// folded or unfolded keep their own state regardless.
    /// </summary>
    public int DefaultExpandedDepth { get; set; }

    /// <summary>Whether a row is collapsed, taking <see cref="DefaultExpandedDepth"/> into account.</summary>
    /// <param name="id">The row id.</param>
    /// <param name="depth">The row's nesting level.</param>
    public bool IsCollapsed(string id, int depth)
    {
        if (_collapsed.Contains(id))
        {
            return true;
        }

        if (_expanded.Contains(id))
        {
            return false;
        }

        return depth >= DefaultExpandedDepth;
    }

    /// <summary>Whether a row was explicitly collapsed by the user.</summary>
    /// <param name="id">The row id.</param>
    public bool IsCollapsed(string id) => _collapsed.Contains(id);

    /// <summary>Collapses an expanded row, or expands a collapsed one.</summary>
    /// <param name="id">The row id.</param>
    /// <param name="depth">The row's nesting level, for the default state.</param>
    public void Toggle(string id, int depth) => SetExpanded(id, IsCollapsed(id, depth));

    /// <summary>Collapses an expanded row, or expands a collapsed one.</summary>
    /// <param name="id">The row id.</param>
    public void Toggle(string id) => Toggle(id, 0);

    /// <summary>Sets a row's expansion explicitly.</summary>
    /// <param name="id">The row id.</param>
    /// <param name="expanded">True to expand.</param>
    public void SetExpanded(string id, bool expanded)
    {
        _collapsed.Remove(id);
        _expanded.Remove(id);

        if (expanded)
        {
            _expanded.Add(id);
        }
        else
        {
            _collapsed.Add(id);
        }
    }

    /// <summary>The row being renamed in place, or null when nothing is being edited.</summary>
    public string? EditingId { get; private set; }

    /// <summary>The text in the rename box, kept here so the tree can rebuild its rows freely.</summary>
    public string EditingText { get; set; } = "";

    /// <summary>Starts an inline rename.</summary>
    /// <param name="id">The row to edit.</param>
    /// <param name="initialText">The value the box opens with, normally the row's label.</param>
    public void BeginRename(string id, string initialText)
    {
        EditingId = id;
        EditingText = initialText;
    }

    /// <summary>Ends an inline rename without committing it.</summary>
    public void CancelRename()
    {
        EditingId = null;
        EditingText = "";
    }

    /// <summary>
    /// Asks the next frame to scroll <see cref="SelectedId"/> into view. The caller is responsible for
    /// expanding the row's ancestors first; a row hidden under a collapsed parent cannot be scrolled to.
    /// </summary>
    public void Reveal() => WantsReveal = true;

    /// <summary>Expands every row, whatever its depth.</summary>
    public void ExpandAll()
    {
        _collapsed.Clear();
        _expanded.Clear();
        DefaultExpandedDepth = int.MaxValue;
    }

    /// <summary>Collapses every row, whatever its depth, leaving only the roots visible.</summary>
    public void CollapseAll()
    {
        _collapsed.Clear();
        _expanded.Clear();
        DefaultExpandedDepth = 0;
    }

    /// <summary>
    /// Scroll offset and viewport height, exampled once per frame. Both passes of a frame must agree on
    /// which rows are visible, and the live scroll state only settles during the render pass.
    /// </summary>
    internal float FrameScrollY { get; set; }

    /// <summary>Set when a row was clicked, so the tree claims focus in its own scope.</summary>
    internal bool WantsFocus { get; set; }

    /// <summary>Set by <see cref="Reveal"/>, cleared once the tree has scrolled the selection into view.</summary>
    internal bool WantsReveal { get; set; }

    /// <summary>The viewport height the virtualization used this frame.</summary>
    internal float FrameViewportHeight { get; set; } = 600f;

    /// <summary>Stylesheet metrics resolved during build and reused during render.</summary>
    internal TreeViewMetrics FrameMetrics { get; set; }

    /// <summary>
    /// The frame <see cref="FrameMetrics"/> were resolved in. A tree first drawn in a render pass (shown by a click
    /// handler) had no build pass, so it resolves its metrics there instead of reading stale or empty ones.
    /// </summary>
    internal long MetricsFrame { get; set; } = -1;
}

/// <summary>The layout node ids of a tree row and its parts.</summary>
sealed class TreeRowIds(int row)
{
    /// <summary>The row's index among the visible rows.</summary>
    public int Row { get; } = row;

    /// <summary>Id of the row node.</summary>
    public string Node { get; } = $"treeview/row{row}";

    /// <summary>Id of the row's icon node.</summary>
    public string Icon { get; } = $"treeview/row{row}/icon";

    /// <summary>Id of the node of the row's detail text.</summary>
    public string Detail { get; } = $"treeview/row{row}/detail";

    /// <summary>Id of the row's expander node.</summary>
    public string Expander { get; } = $"treeview/row{row}/expander";

    IReadOnlyList<TreeViewColumn>? _columns;
    int _columnCount;

    /// <summary>Id of the row's name cell, built with the first columns the row sees.</summary>
    public string Name { get; private set; } = "";

    /// <summary>Ids of the row's column cells, in column order.</summary>
    public string[] ColumnIds { get; private set; } = [];

    /// <summary>Formats the column cell ids again only when the columns list instance or its length changed.</summary>
    public void EnsureColumns(IReadOnlyList<TreeViewColumn> columns)
    {
        if (ReferenceEquals(_columns, columns) && _columnCount == columns.Count)
        {
            return;
        }

        _columns = columns;
        _columnCount = columns.Count;
        Name = $"treeview/row{Row}/name";
        var ids = new string[columns.Count];
        for (var i = 0; i < ids.Length; i++)
        {
            ids[i] = $"treeview/row{Row}/{columns[i].Id}";
        }

        ColumnIds = ids;
    }
}
