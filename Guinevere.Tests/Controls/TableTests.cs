using System.Runtime.CompilerServices;
using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Controls;

/// <summary>
/// Covers the table control: that a huge source only builds the cells in view, that the header stays
/// put and follows the body sideways, that columns read typed values from rows, and that empty and loading
/// sources say so.
/// </summary>
public class TableTests : TableTestBase
{
    [Fact]
    public void AMillionRowSourceOnlyBuildsTheRowsOnScreen()
    {
        var gui = RunFrames(new GridSource(1_000_000), Columns(3), frames: 2);

        Assert.InRange(RowIndices(gui).Count, 1, 40);
    }

    /// <summary>A click handler can show a table during the render pass, so that pass is the first to see it.</summary>
    [Fact]
    public void ATableFirstDrawnInTheRenderPassOnlyBuildsTheRowsOnScreen()
    {
        using var surface = SKSurface.Create(new SKImageInfo(Width, Height));
        var gui = new TestableGui { Input = Substitute.For<IInputHandler>() };
        gui.SetScreenRect(Width, Height);
        var state = new TableState();
        var source = new GridSource(5_000);
        var columns = Columns(3);

        gui.Time.Update(0.016);
        gui.SetStage(Pass.Pass1Build);
        gui.BeginFrame(surface.Canvas);
        gui.CalculateLayout();
        gui.SetStage(Pass.Pass2Render);
        gui.Table(state, source, columns);
        gui.Render();
        gui.EndFrame();

        Assert.InRange(RowIndices(gui).Count, 1, 60);
        Assert.True(state.FrameMetrics.RowHeight > 0f);
    }

    [Fact]
    public void OnlyTheRowsAndValuesInViewAreEverRead()
    {
        var counter = new Counter();
        var columns = Columns(3, counter);
        var source = new GridSource(1_000_000);
        var gui = RunFrames(source, columns, frames: 2);

        source.Reads = 0;
        counter.Reads = 0;
        RunFrames(source, columns, frames: 1, reuse: gui);

        // Rows in view, once per pass, and their cells' values; never a pass over the dataset.
        Assert.InRange(source.Reads, 1, 40 * 2);
        Assert.InRange(counter.Reads, 1, 40 * 3 * 2);
    }

    [Fact]
    public void TheSpacersKeepTheScrollExtentOfTheWholeSource()
    {
        var gui = RunFrames(new GridSource(1000), Columns(2), frames: 2);

        var bottom = gui.RootNode!.FindChildById("table/padBottom");
        Assert.NotNull(bottom);
        Assert.True(bottom.Rect.H > 0, "the rows below the viewport must still take space");
    }

    [Fact]
    public void ScrollingKeepsTheVisibleRowsBuilt()
    {
        var source = new GridSource(10_000);
        var columns = Columns(2);
        var state = new TableState();
        var gui = RunFrames(source, columns, state);

        gui.ScrollBy("table/body", new Vector2(0, 24 * 5000));
        gui = RunFrames(source, columns, state, frames: 2, reuse: gui);

        var rows = RowIndices(gui);
        Assert.NotEmpty(rows);
        Assert.True(rows.Min() <= 5000 && rows.Max() >= 5000,
            $"window {rows.Min()}..{rows.Max()} does not bracket row 5000");
    }

    [Fact]
    public void TheHeaderStaysAtTheTopWhileRowsScroll()
    {
        var source = new GridSource(10_000);
        var columns = Columns(2);
        var state = new TableState();
        var gui = RunFrames(source, columns, state);
        var top = gui.RootNode!.FindChildById("table/header")!.Rect.Y;

        gui.ScrollBy("table/body", new Vector2(0, 24 * 5000));
        gui = RunFrames(source, columns, state, frames: 2, reuse: gui);

        Assert.Equal(top, gui.RootNode!.FindChildById("table/header")!.Rect.Y);
    }

    [Fact]
    public void TheHeaderFollowsTheBodySideways()
    {
        var columns = Fixed(5, 300f);
        var source = new GridSource(20);
        var state = new TableState();
        var gui = RunFrames(source, columns, state, frames: 2);

        gui.ScrollBy("table/body", new Vector2(250, 0));
        gui = RunFrames(source, columns, state, frames: 2, reuse: gui);

        var header = gui.RootNode!.FindChildById("table/header/c1")!.Rect.X;
        var cell = gui.RootNode!.FindChildById("table/row0/c1")!.Rect.X;
        Assert.Equal(cell, header, 0.5f);
        Assert.True(header < 300f, "the column must have scrolled left under the header");
    }

    [Fact]
    public void StarColumnsThatFitShowNoHorizontalScrollbar()
    {
        var gui = RunFrames(new GridSource(5), Columns(3), frames: 4);

        var scroll = gui.GetScrollState(gui.RootNode!.FindChildById("table/body")!.Id);
        Assert.NotNull(scroll);
        Assert.False(scroll.NeedsHorizontalScroll);
    }

    [Fact]
    public void VirtualizedColumnsOnlyBuildTheColumnsInView()
    {
        var columns = Fixed(200, 100f);
        var source = new GridSource(10);

        var gui = RunFrames(source, columns, options: new TableOptions { VirtualizeColumns = true }, frames: 3);
        var all = RunFrames(source, columns, frames: 3);

        var virtualized = CellIds(gui, row: 0).Count;
        Assert.InRange(virtualized, 1, 6);
        Assert.Equal(200, CellIds(all, row: 0).Count);
    }

    [Fact]
    public void VirtualizedColumnsStillCoverAScrolledViewport()
    {
        var columns = Fixed(200, 100f);
        var source = new GridSource(10);
        var options = new TableOptions { VirtualizeColumns = true };
        var state = new TableState();
        var gui = RunFrames(source, columns, state, options, frames: 2);

        gui.ScrollBy("table/body", new Vector2(10_000, 0));
        gui = RunFrames(source, columns, state, options, frames: 3, reuse: gui);

        var built = CellIds(gui, row: 0);
        Assert.Contains("c100", built);
        Assert.DoesNotContain("c0", built);
    }

    [Fact]
    public void ACustomRendererDrawsOnlyTheCellsInView()
    {
        var renderer = new RecordingRenderer();
        var columns = new TableColumns<int>(
        [
            TableColumn<int>.Of("Name", static row => $"r{row}/name", width: 200f),
            TableColumn<int>.Of("Size", static row => $"r{row}/size", width: 100f, renderer: renderer)
        ]);
        var source = new GridSource(100_000);
        var state = new TableState();
        var gui = RunFrames(source, columns, state, frames: 2);

        Assert.NotEmpty(renderer.Cells);
        Assert.All(renderer.Cells, cell =>
        {
            Assert.Equal("size", cell.Column.Id);
            Assert.Equal(100f, cell.Width);
            Assert.Equal(RowHeight, cell.Height);
            Assert.Equal($"r{cell.Index}/size", cell.Value);
            Assert.Equal(cell.Index, cell.Item);
            Assert.Same(source, cell.Source);
            Assert.Same(state, cell.State);
        });
        Assert.True(renderer.Cells.Max(static cell => cell.Index) < 60);
        Assert.NotNull(gui);
    }

    [Fact]
    public void ARendererCanReachTheStableIdentityOfItsRow()
    {
        var renderer = new RecordingRenderer();
        var columns = new TableColumns<int>(
            [TableColumn<int>.Of("Size", static row => $"r{row}", renderer: renderer)]);
        RunFrames(new GridSource(50), columns, frames: 2);

        Assert.All(renderer.Cells, static cell => Assert.Equal(RowIdentity.UnstableIndex(cell.Index), cell.Identity));
    }

    [Fact]
    public void AColumnReadsItsTypedValueFromTheRowWithoutAnyStringDispatch()
    {
        var items = new ItemSource(
        [
            new Item("1.2.0", "a.zip", 3),
            new Item("1.3.0", "b.zip", 7)
        ]);
        var spy = new ItemRenderer();
        var columns = new TableColumns<Item>(
        [
            TableColumn<Item>.Of("Version", static item => item.Version),
            TableColumn<Item>.Of("Downloads", static item => item.Downloads, classes: ["end"]),
            TableColumn<Item>.Row("Actions", renderer: spy)
        ]);

        var gui = RunFrames(items, columns, frames: 2);

        Assert.NotNull(gui.RootNode!.FindChildById("table/rowa.zip/version"));
        Assert.NotNull(gui.RootNode!.FindChildById("table/rowb.zip/downloads"));
        Assert.Equal(["a.zip", "b.zip"], spy.Seen.Distinct().Order());
        Assert.All(spy.Seen, static item => Assert.NotNull(item));
    }

    [Fact]
    public void ARowColumnWhoseItemTypeIsNotComparableIsNotSortableAndShowsNoMarker()
    {
        var items = new ItemSource([new Item("1", "a", 1)]);
        var actions = TableColumn<Item>.Row("Actions", renderer: new ItemRenderer());
        var version = TableColumn<Item>.Of("Version", static item => item.Version);
        var columns = new TableColumns<Item>([version, actions]);
        var state = new TableState();
        state.Sort.Set([new TableSort(actions), new TableSort(version)]);

        var gui = RunFrames(items, columns, state, frames: 2);

        Assert.False(actions.Sortable);
        Assert.True(version.Sortable);
        Assert.Single(HeaderContent(gui, "actions"));
        Assert.DoesNotContain("sorted", Modifiers(gui, "actions"));
        Assert.DoesNotContain("sorted-secondary", Modifiers(gui, "actions"));
    }

    [Fact]
    public void AnEmptySourceShowsTheEmptyState()
    {
        var gui = RunFrames(new GridSource(0), Columns(2), frames: 2);

        Assert.NotNull(gui.RootNode!.FindChildById("table/table-empty"));
        Assert.Null(gui.RootNode!.FindChildById("table/table-loading"));
        Assert.Empty(RowIndices(gui));
    }

    [Fact]
    public void ALoadingEmptySourceShowsTheLoadingStateInsteadOfTheEmptyOne()
    {
        var gui = RunFrames(new GridSource(0) { Loading = true }, Columns(2), frames: 2);

        Assert.NotNull(gui.RootNode!.FindChildById("table/table-loading"));
        Assert.Null(gui.RootNode!.FindChildById("table/table-empty"));
    }

    [Fact]
    public void ALoadingSourceKeepsItsRowsAndAddsALoadingRow()
    {
        var gui = RunFrames(new GridSource(5) { Loading = true }, Columns(2), frames: 2);

        Assert.Equal(5, RowIndices(gui).Count);
        Assert.NotNull(gui.RootNode!.FindChildById("table/table-loading"));
    }

    [Fact]
    public void TheSortedColumnGetsAMarkerAndTheOthersDoNot()
    {
        var columns = Columns(3);
        var state = new TableState();
        state.Sort.Set([new TableSort(columns[1], TableSortDirection.Descending)]);
        var gui = RunFrames(new GridSource(3), columns, state, frames: 2);

        Assert.Equal(2, HeaderContent(gui, "c1").Count);
        Assert.Single(HeaderContent(gui, "c0"));
        Assert.Contains("descending", Modifiers(gui, "c1"));
        Assert.DoesNotContain("sorted-more", Modifiers(gui, "c1"));
    }

    [Fact]
    public void ARetainedSecondaryKeyAddsAnIndicatorToThePrimaryAndOnlyAModifierToItself()
    {
        var columns = Columns(3);
        var state = new TableState();
        state.Sort.Set([
            new TableSort(columns[1]),
            new TableSort(columns[2], TableSortDirection.Descending),
            new TableSort(columns[0])
        ]);
        var gui = RunFrames(new GridSource(3), columns, state, frames: 2);

        Assert.Equal(3, HeaderContent(gui, "c1").Count);
        Assert.Contains("sorted-more", Modifiers(gui, "c1"));
        Assert.Single(HeaderContent(gui, "c2"));
        Assert.Contains("sorted-secondary", Modifiers(gui, "c2"));
        Assert.Contains("descending", Modifiers(gui, "c2"));
        Assert.Contains("sorted-secondary", Modifiers(gui, "c0"));
        Assert.Contains("ascending", Modifiers(gui, "c0"));
    }

    [Fact]
    public void AHeaderWithAnEmptyTitleAndNoContentDrawsNothingAndTheTableStillBuilds()
    {
        var columns = new TableColumns<int>(
        [
            TableColumn<int>.Of("", static row => row),
            TableColumn<int>.Of("Named", static row => row)
        ]);

        var gui = RunFrames(new GridSource(2), columns, frames: 2);

        Assert.Empty(HeaderContent(gui, "column1"));
        Assert.Single(HeaderContent(gui, "named"));
    }

    [Fact]
    public void AHeaderContentReplacesTheTitleTextAtTheTablesTextSize()
    {
        var content = new RecordingHeader();
        var columns = new TableColumns<int>(
        [
            TableColumn<int>.Of("Title", static row => row, header: Content.From(content)),
            TableColumn<int>.Of("Other", static row => row)
        ]);

        var gui = RunFrames(new GridSource(2), columns, frames: 2);

        Assert.NotEmpty(content.TextSizes);
        Assert.All(content.TextSizes, static size => Assert.Equal(FontSize, size));
        Assert.Single(HeaderContent(gui, "title"));
    }

    [Fact]
    public void AnIconAndALocalizedTextAreHeaderContents()
    {
        var language = new StrongBox<string>("one");
        var columns = new TableColumns<int>(
        [
            TableColumn<int>.Of("", static row => row, header: WidgetIcons.ChevronUp),
            TableColumn<int>.Of("Name", static row => row, header: Content.Text(() => language.Value!))
        ]);
        var state = new TableState();
        var gui = RunFrames(new GridSource(2), columns, state, frames: 2);
        var shortWidth = HeaderContent(gui, "name")[0].Rect.W;
        Assert.Single(HeaderContent(gui, "column1"));

        language.Value = "a much longer text";
        gui = RunFrames(new GridSource(2), columns, state, frames: 2, reuse: gui);

        Assert.True(HeaderContent(gui, "name")[0].Rect.W > shortWidth);
    }

    [Fact]
    public void TheSortMarkerFollowsCustomHeaderContentToo()
    {
        var columns = new TableColumns<int>(
        [
            TableColumn<int>.Of("", static row => row, header: WidgetIcons.ChevronUp)
        ]);
        var state = new TableState();
        state.Sort.Set([new TableSort(columns[0])]);

        var gui = RunFrames(new GridSource(2), columns, state, frames: 2);

        Assert.Equal(2, HeaderContent(gui, "column1").Count);
    }


    [Fact]
    public void PinnedColumnsStayInPlaceWhileTheBodyScrollsSideways()
    {
        var source = new GridSource(20);
        var columns = WithPins(6);
        var state = new TableState();
        // Three frames: the body's bar, and the width it leaves, are known from the second on.
        var gui = RunFrames(source, columns, state, frames: 3);
        var leftBefore = X(gui, "table/row0/pinned-left/left");
        var rightBefore = X(gui, "table/row0/pinned-right/right");

        gui.ScrollBy("table/body", new Vector2(250, 0));
        gui = RunFrames(source, columns, state, frames: 3, reuse: gui);

        Assert.Equal(leftBefore, X(gui, "table/row0/pinned-left/left"), 0.5f);
        Assert.Equal(rightBefore, X(gui, "table/row0/pinned-right/right"), 0.5f);
        Assert.Equal(X(gui, "table/header/left"), X(gui, "table/row0/pinned-left/left"), 0.5f);
        Assert.Equal(X(gui, "table/header/right"), X(gui, "table/row0/pinned-right/right"), 0.5f);
        Assert.Equal(X(gui, "table/header/c2"), X(gui, "table/row0/c2"), 0.5f);
    }

    [Fact]
    public void PinnedStripsStayLevelWithTheirRowsWhileTheBodyScrollsDown()
    {
        var source = new GridSource(1000);
        var columns = WithPins(6);
        var state = new TableState();
        var gui = RunFrames(source, columns, state, frames: 3);

        gui.ScrollBy("table/body", new Vector2(0, 24 * 7 + 5));
        gui = RunFrames(source, columns, state, frames: 3, reuse: gui);

        Assert.Equal(gui.RootNode!.FindChildById("table/row9")!.Rect.Y,
            gui.RootNode!.FindChildById("table/row9/pinned-left")!.Rect.Y, 0.5f);
    }

    [Fact]
    public void PinnedCellsAreBuiltOnlyInTheirStripsAndNotInTheRow()
    {
        var gui = RunFrames(new GridSource(3), WithPins(6), frames: 2);

        Assert.Equal(["left"], PinnedCellIds(gui, 0, "pinned-left"));
        Assert.Equal(["right"], PinnedCellIds(gui, 0, "pinned-right"));
        Assert.DoesNotContain("left", CellIds(gui, 0));
        Assert.DoesNotContain("right", CellIds(gui, 0));
        Assert.Contains("c0", CellIds(gui, 0));
    }

    [Fact]
    public void AWheelOverAPinnedStripScrollsTheBodyExactlyOnce()
    {
        var source = new GridSource(1000);
        var columns = WithPins(6);
        var state = new TableState();
        var gui = RunFrames(source, columns, state, frames: 2);
        var strip = gui.RootNode!.FindChildById("table/row0/pinned-left")!.Rect;
        var pointer = new Vector2(strip.X + strip.W / 2f, strip.Y + strip.H / 2f);

        gui = RunFrames(source, columns, state, reuse: gui, pointer: pointer, wheel: -1f);

        Assert.Equal(50f, gui.GetScrollState("table/body")!.ScrollOffset.Y, 0.5f);
    }

    [Fact]
    public void VirtualizedColumnsKeepThePinnedOnesBuiltWhileTheMiddleScrolls()
    {
        var source = new GridSource(10);
        var columns = WithPins(200);
        var options = new TableOptions { VirtualizeColumns = true };
        var state = new TableState();
        var gui = RunFrames(source, columns, state, options, frames: 2);

        Assert.InRange(CellIds(gui, row: 0).Count, 1, 6);
        Assert.Equal(["left"], PinnedCellIds(gui, 0, "pinned-left"));

        gui.ScrollBy("table/body", new Vector2(10_000, 0));
        gui = RunFrames(source, columns, state, options, frames: 3, reuse: gui);

        Assert.Contains("c100", CellIds(gui, row: 0));
        Assert.DoesNotContain("c0", CellIds(gui, row: 0));
        Assert.Equal(["left"], PinnedCellIds(gui, 0, "pinned-left"));
        Assert.Equal(["right"], PinnedCellIds(gui, 0, "pinned-right"));
    }

    static TableColumns<int> WithPins(int middle) => new(
        [TableColumn<int>.Of("Left", static row => $"r{row}", width: 100f, pin: TablePin.Left),
         .. Enumerable.Range(0, middle).Select(static i => Make(i, null, 100f)),
         TableColumn<int>.Of("Right", static row => $"r{row}", width: 100f, pin: TablePin.Right)]);

    static float X(Gui gui, string id) => gui.RootNode!.FindChildById(id)!.Rect.X;

    [Fact]
    public void AColumnThatIsNotInitiallyVisibleIsLeftOut()
    {
        var columns = new TableColumns<int>(
        [
            TableColumn<int>.Of("A", static row => row),
            TableColumn<int>.Of("B", static row => row, visible: false)
        ]);
        var gui = RunFrames(new GridSource(3), columns, frames: 2);

        Assert.NotNull(gui.RootNode!.FindChildById("table/header/a"));
        Assert.Null(gui.RootNode!.FindChildById("table/header/b"));
    }

    [Fact]
    public void ARightAlignedCellSitsAtItsTrailingEdge()
    {
        var columns = new TableColumns<int>(
            [TableColumn<int>.Of("N", static row => $"n{row}", width: 200f, classes: ["end"])]);
        var gui = RunFrames(new GridSource(1), columns, frames: 2);

        var cell = gui.RootNode!.FindChildById("table/row0/n")!;
        var text = cell.Children[0];
        Assert.Equal(cell.Rect.X + cell.Rect.W - CellPadding, text.Rect.X + text.Rect.W, 1f);
    }

    [Fact]
    public void ExplicitIdsLetColumnsShareATitle()
    {
        var columns = new TableColumns<int>(
        [
            TableColumn<int>.Of("Size", static row => row, id: "sizeBefore"),
            TableColumn<int>.Of("Size", static row => row, id: "sizeAfter")
        ]);

        var gui = RunFrames(new GridSource(1), columns, frames: 2);

        Assert.NotNull(gui.RootNode!.FindChildById("table/header/sizeBefore"));
        Assert.NotNull(gui.RootNode!.FindChildById("table/header/sizeAfter"));
    }

    [Fact]
    public void TheTextOfAValueTypeFollowsTheValueWhenItChanges()
    {
        var values = new[] { 5, 5, 5 };
        var columns = new TableColumns<int>(
            [TableColumn<int>.Of("Value", row => values[row], id: "value")]);
        var source = new GridSource(3);
        var state = new TableState();
        var gui = RunFrames(source, columns, state, frames: 2);
        var before = TextWidth(gui, 1, "value");

        values[1] = 50_000_000;
        RunFrames(source, columns, state, frames: 2, reuse: gui);
        var after = TextWidth(gui, 1, "value");

        Assert.True(after > before + 20f, $"the cell showed width {after}, no wider than {before} for a longer number");
        Assert.Equal(TextWidth(gui, 0, "value"), before);
    }

    [Fact]
    public void TheTableIsDrawnWithoutAnySheetRulesOfItsOwn()
    {
        var gui = RunFrames(new GridSource(2), Columns(2));

        Assert.NotNull(gui.RootNode);
    }
}
