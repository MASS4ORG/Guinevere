using System.Runtime.CompilerServices;

namespace Guinevere;

public static partial class ControlsExtensions
{
    const string EmptyId = "table/table-empty";
    const string LoadingId = "table/table-loading";

    static readonly string[] OddRow = ["odd"];

    /// <summary>
    /// Draws a scrollable table over a counted, indexed data source. Only the rows in the viewport, and
    /// with <see cref="TableOptions.VirtualizeColumns"/> only the columns in it, become layout nodes, so a
    /// table of millions of rows costs the same as one that fills the screen. The header stays in view
    /// while the rows scroll and follows them sideways.
    /// </summary>
    /// <typeparam name="TRow">The type of a row, as the source's indexer returns it.</typeparam>
    /// <param name="gui">The GUI instance.</param>
    /// <param name="state">What the table keeps between frames, held by the caller.</param>
    /// <param name="source">The rows, read by index and only for rows in view.</param>
    /// <param name="columns">The columns, built once and shared between frames.</param>
    /// <param name="options">Behavior and wording. Defaults to <see cref="TableOptions.Default"/>.</param>
    /// <param name="enabled">When false the table matches <c>:disabled</c> and ignores pointer and keyboard input.</param>
    /// <param name="classes">Stylesheet classes for this control.</param>
    /// <param name="id">Stable control and stylesheet identity.</param>
    /// <param name="filePath">Call site, supplied by the compiler.</param>
    /// <param name="lineNumber">Call site, supplied by the compiler.</param>
    /// <returns>
    /// The table's node, <c>true</c> as a <c>bool</c> on the frame the selection or the sort changed, or a row was
    /// activated (<see cref="LayoutNode.Changed"/> and <see cref="LayoutNode.Clicked"/> after a chain).
    /// </returns>
    public static ControlNode Table<TRow>(this Gui gui, TableState state, ITableViewSource<TRow> source,
        TableColumns<TRow> columns, TableOptions? options = null, bool enabled = true,
        IReadOnlyList<string>? classes = null, string? id = null,
        [CallerFilePath] string filePath = "", [CallerLineNumber] int lineNumber = 0)
    {
        ArgumentNullException.ThrowIfNull(gui);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(columns);
        ExcaliburStyles.Ensure(gui);

        options ??= TableOptions.Default;

        state.BeginFrame(gui, source);
        state.Cache.SourceVersion = source is StreamingTableSource<TRow> ? 0 : state.FrameSourceVersion;
        if (state.Cache.Begin(columns.Set, state.Columns))
        {
            state.Sort.Rebind(columns.Set);
        }

        var typed = options as TableOptions<TRow>;
        state.Details = typed?.RowDetails;

        var node = gui.StyledControl("table", classes, id, disabled: !enabled, filePath: filePath,
            lineNumber: lineNumber);
        node.Expand().Direction(Axis.Vertical);
        UseFontSize(gui, node, TableMetrics.DefaultFontSize);
        using (node.Enter())
        {
            var metrics = gui.Pass == Pass.Pass1Build || state.MetricsFrame != gui.FrameNumber
                ? TableMetrics.Read(gui, node.Scope.Get<LayoutNodeScopeTextSize>().Value)
                : state.FrameMetrics;

            var layout = ResolveLayout(gui, state, metrics);
            var (first, last) = options.VirtualizeColumns
                ? layout.Window(state.FrameScrollX, state.FrameViewportWidth, options.ColumnOverscan)
                : (layout.LeftCount, layout.RightStart);
            var build = new TableBuild<TRow>(gui, state, source, state.Cache.View!.Typed<TRow>(), options, typed,
                metrics, layout, first, last, node, enabled);
            DrawTable(build);
        }

        return node;
    }

    /// <summary>Draws the table and publishes the actions that changed its state during this pass.</summary>
    static void DrawTable<TRow>(in TableBuild<TRow> build)
    {
        var gui = build.Gui;
        var state = build.State;
        var selectionVersion = state.Selection.Version;
        var sortVersion = state.Sort.Version;
        state.Accessibility = gui.Pass == Pass.Pass2Render && gui.Platform.TryGet<IAccessibilityTreeSink>(out var tree)
            ? tree
            : null;
        state.AccessibleId = gui.CurrentNode.Id;
        TableHeader(build);
        TableBody(build);
        RowContextMenu(build);
        PublishTableSemantics(build);
        if (gui.Pass == Pass.Pass2Render
            && (state.Selection.Version != selectionVersion || state.Sort.Version != sortVersion))
        {
            build.Node.Raise(NodeSignals.Changed);
        }
    }

    /// <summary>
    /// The column geometry for this frame, reused until the columns, the width they share or the text
    /// metrics change. Header-sized widths are measured once per column and metrics.
    /// </summary>
    static TableLayout ResolveLayout(Gui gui, TableState state, TableMetrics metrics)
    {
        var cache = state.Cache;
        var width = state.FrameViewportWidth;
        if (cache.TryLayout(width, metrics.FontSize, metrics.CellPadding, out var layout))
        {
            return layout;
        }

        var view = cache.View!;
        var shown = view.Shown;
        var autoWidths = new float[shown.Length];
        for (var i = 0; i < shown.Length; i++)
        {
            var column = shown[i];
            if (view.Lengths[i].Kind != TableLengthKind.Auto)
            {
                continue;
            }

            if (!cache.TryAutoWidth(column, metrics.FontSize, metrics.CellPadding, out autoWidths[i]))
            {
                autoWidths[i] = MeasureTextWidth(MeasuringFont(gui, metrics.FontSize), column.Title)
                                + (metrics.CellPadding * 2f);
                cache.StoreAutoWidth(column, metrics.FontSize, metrics.CellPadding, autoWidths[i]);
            }
        }

        layout = TableLayout.Resolve(shown, view.Lengths, width, autoWidths);
        cache.StoreLayout(layout, width, metrics.FontSize, metrics.CellPadding);
        return layout;
    }

    static void TableBody<TRow>(in TableBuild<TRow> b)
    {
        var (gui, state, _, _, options, _, metrics, _, _, _, _, enabled) = b;
        using (gui.StyledNode("table-body", id: BodyId).Expand().Direction(Axis.Vertical).Gap(0)
                   .Spacing(SpacingTypes.Start).Enter())
        {
            if (gui.Pass == Pass.Pass1Build || state.MetricsFrame != gui.FrameNumber)
            {
                metrics = metrics.WithRowHeight(gui);
                state.FrameMetrics = metrics;
                state.MetricsFrame = gui.FrameNumber;
            }

            var body = b with { Metrics = metrics };
            PrepareStream(body);
            gui.Scroll();
            if (gui.Pass == Pass.Pass2Render && enabled && options.Selection != TableSelectionMode.None)
            {
                gui.RegisterFocusable(claimsArrowKeys: true);
            }

            DrawTableRows(body);

            if (gui.Pass == Pass.Pass2Render)
            {
                if (!gui.Input.IsMouseButtonDown(MouseButton.Left))
                {
                    state.DragSelecting = false;
                }

                BodyKeys(body);
                Measure(gui, state, b.Source, options);
            }
        }
    }

    /// <summary>Draws only the rows in the frame's window while reserving the entire scroll extent.</summary>
    static void DrawTableRows<TRow>(in TableBuild<TRow> body)
    {
        var (gui, state, _, _, options, _, metrics, _, _, _, _, _) = body;
        var count = state.FrameRowCount;
        if (count == 0)
        {
            if (state.FrameLoading)
            {
                Placeholder(gui, "table-loading", LoadingId, metrics, options.LoadingText);
            }
            else
            {
                Placeholder(gui, "table-empty", EmptyId, metrics, options.EmptyText);
            }

            return;
        }

        var offsets = state.Geometry.Offsets;
        var scroll = state.FrameScrollY;
        var viewport = state.FrameViewportHeight;
        var window = offsets is null
            ? VirtualRows.Window(scroll, viewport, metrics.RowHeight, count, options.RowOverscan)
            : VirtualRows.Window(Math.Min(scroll, Math.Max(0f, offsets.Total - viewport)), viewport, offsets,
                options.RowOverscan);
        state.Cache.Reserve(window.Last - window.First);

        VirtualRows.Spacer(gui, "table/padTop", window.PadTop);
        for (var row = window.First; row < window.Last; row++)
        {
            TableRow(body, row);
        }

        VirtualRows.Spacer(gui, "table/padBottom", window.PadBottom);

        if (state.FrameLoading)
        {
            Placeholder(gui, "table-loading", LoadingId, metrics, options.LoadingText, metrics.RowHeight);
        }
    }

    /// <summary>Records the body's viewport and offset for the next frame, and the width columns share.</summary>
    static void Measure<TRow>(Gui gui, TableState state, ITableViewSource<TRow> source, TableOptions options)
    {
        var measure = VirtualRows.Measure(gui);
        if (measure.Height > 0)
        {
            state.FrameViewportHeight = measure.Height;
        }

        if (measure.Width > 0)
        {
            state.FrameViewportWidth = measure.Width;
        }

        if (source is StreamingTableSource<TRow> stream)
        {
            MeasureStream(gui, state, stream, options.FollowTail, measure);
        }

        state.FrameScrollX = measure.X;
        state.FrameScrollY = measure.Y;
    }

    static void MeasureStream<TRow>(Gui gui, TableState state, StreamingTableSource<TRow> stream, bool followTail,
        ScrollMeasure measure)
    {
        var offsets = state.Geometry.Offsets;
        var stride = state.FrameMetrics.RowHeight;
        if (followTail)
        {
            var end = StreamMax(offsets, state.FrameRowCount, stride, measure.Height, state.FrameLoading);
            if (Math.Abs(measure.Y - state.FrameScrollY) > 0.5f)
            {
                state.FollowingTail = measure.Y >= end - 1f;
            }

            if (state.FollowingTail && Math.Abs(measure.Y - end) > 0.5f)
            {
                gui.RequestFrame();
            }
        }

        if (stream.HasSortedRows)
        {
            var row = offsets?.RowAt(measure.Y) ?? Math.Clamp((int)(measure.Y / stride), 0, state.FrameRowCount - 1);
            state.StreamAnchorSequence = stream.GetSequence(row);
            state.StreamAnchorOffset = measure.Y - (offsets?.TopOf(row) ?? row * stride);
        }
    }

    static void PrepareStream<TRow>(in TableBuild<TRow> body)
    {
        var (gui, state, source, _, options, typed, metrics, _, _, _, _, _) = body;
        if (gui.Pass != Pass.Pass1Build || source is not StreamingTableSource<TRow> stream)
        {
            state.Geometry.Update(gui, state, source, typed?.RowDetails, metrics.RowHeight);
            return;
        }

        var same = ReferenceEquals(state.StreamSource, stream);
        var scrollState = gui.GetOrCreateScrollState(gui.CurrentNode.Id);
        var scroll = scrollState.ScrollOffset.Y;
        var movedScroll = Math.Abs(scroll - state.FrameScrollY) > 0.5f;
        var retention = same && CanAnchorStream(state, stream, movedScroll);
        var anchor = retention ? StreamAnchor(state, scroll) : default;
        UpdateFollowingTail(state, options.FollowTail, same, scroll, movedScroll);
        state.Geometry.Update(gui, state, source, typed?.RowDetails, metrics.RowHeight);

        scroll = StreamTarget(state, stream, options.FollowTail, metrics.RowHeight, scroll, retention, anchor);

        scrollState.ScrollOffset = new Vector2(scrollState.ScrollOffset.X, scroll);
        state.FrameScrollY = scroll;
        state.StreamSource = stream;
        state.StreamFirst = stream.FirstRetainedSequence;
        state.StreamCount = state.FrameRowCount;
        state.StreamStride = metrics.RowHeight;
        state.StreamSortVersion = stream.SortVersion;
        state.StreamHadSortedRows = stream.HasSortedRows;
        state.StreamFollowEnabled = options.FollowTail;
        state.StreamLoading = state.FrameLoading;
    }

    static float StreamTarget<TRow>(TableState state, StreamingTableSource<TRow> stream, bool followTail,
        float stride, float scroll, bool retention, (long Sequence, float Offset) anchor)
    {
        var offsets = state.Geometry.Offsets;
        var max = StreamMax(offsets, state.FrameRowCount, stride, state.FrameViewportHeight, state.FrameLoading);
        if (followTail && state.FollowingTail)
        {
            return max;
        }

        if (!retention)
        {
            return scroll;
        }

        var index = stream.IndexOfSequence(anchor.Sequence);
        scroll = index < 0 ? 0f : (offsets?.TopOf(index) ?? index * stride) + anchor.Offset;
        return Math.Clamp(scroll, 0f, max);
    }

    static bool CanAnchorStream<TRow>(TableState state, StreamingTableSource<TRow> stream, bool movedScroll) =>
        stream.FirstRetainedSequence != state.StreamFirst && stream.SortVersion == state.StreamSortVersion
        && (!state.StreamHadSortedRows || !movedScroll);

    static void UpdateFollowingTail(TableState state, bool followTail, bool same, float scroll, bool movedScroll)
    {
        if (!same || (followTail && !state.StreamFollowEnabled))
        {
            state.FollowingTail = true;
        }
        else if (followTail && movedScroll)
        {
            state.FollowingTail = scroll >= StreamMax(state.Geometry.Offsets, state.StreamCount, state.StreamStride,
                state.FrameViewportHeight, state.StreamLoading) - 1f;
        }
    }

    static (long Sequence, float Offset) StreamAnchor(TableState state, float scroll)
    {
        if (state.StreamHadSortedRows)
        {
            return (state.StreamAnchorSequence, state.StreamAnchorOffset);
        }

        if (state.StreamCount == 0)
        {
            return (state.StreamFirst, 0f);
        }
        var offsets = state.Geometry.Offsets;
        var row = offsets?.RowAt(scroll) ?? Math.Clamp((int)(scroll / state.StreamStride), 0, state.StreamCount - 1);
        return (state.StreamFirst + row, scroll - (offsets?.TopOf(row) ?? row * state.StreamStride));
    }

    static float StreamMax(RowOffsetIndex? offsets, int count, float stride, float viewport, bool loading) =>
        Math.Max(0f, (offsets?.Total ?? count * stride) + (loading && count > 0 ? stride : 0f) - viewport);

    static void Placeholder(Gui gui, string element, string id, TableMetrics metrics, string text, float? height = null)
    {
        using (gui.StyledNode(element, id: id).ExpandWidth().Height(height ?? metrics.RowHeight * 3f)
                   .AlignContentX(0.5f).AlignContentY(0.5f).Enter())
        {
            gui.DrawText(text, metrics.FontSize, centerInRect: false);
        }
    }
}
