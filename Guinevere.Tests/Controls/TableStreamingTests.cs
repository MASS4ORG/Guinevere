using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Controls;

public class TableStreamingTests : TableTestBase
{
    [Fact]
    public void RetentionKeepsTheVisibleRowAtTheSamePixelIncludingExpandedRows()
    {
        using var harness = new FrameHarness(Width, Height);
        var source = new StreamingTableSource<int>(100);
        source.AppendRange(Enumerable.Range(0, 100));
        var state = new TableState();
        var options = new TableOptions<int> { RowDetails = new Details(), Selection = TableSelectionMode.Single };
        var columns = Fixed(1, 100f);
        void Draw(Gui gui) => gui.Table(state, source, columns, options);
        harness.Frame(Draw);
        state.Expansion.SetExpanded(new RowIdentity("4"), true, 4);
        state.Expansion.SetExpanded(new RowIdentity("20"), true, 20);
        state.Selection.Add(new RowIdentity("4"));
        state.Selection.Add(new RowIdentity("20"));
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Gui.ScrollBy("table/body", new Vector2(0f, 500f));
        harness.Frame(Draw);
        var before = harness.Gui.RootNode!.FindChildById("table/row20")!.Rect.Y;

        source.AppendRange(Enumerable.Range(100, 10));
        harness.Frame(Draw);

        Assert.Equal(before, harness.Gui.RootNode!.FindChildById("table/row20")!.Rect.Y, 0.5f);
        Assert.False(state.Selection.IsSelected(new RowIdentity("4")));
        Assert.True(state.Selection.IsSelected(new RowIdentity("20")));
        Assert.False(state.Expansion.IsExpanded(new RowIdentity("4")));
        Assert.True(state.Expansion.IsExpanded(new RowIdentity("20")));
        Assert.NotNull(harness.Gui.RootNode.FindChildById("table/row20/details"));
    }

    [Fact]
    public void FollowTailStopsWhenScrolledAwayAndResumesAtTheEnd()
    {
        using var harness = new FrameHarness(Width, Height);
        var source = new StreamingTableSource<int>(200);
        source.AppendRange(Enumerable.Range(0, 100));
        var state = new TableState();
        var columns = Fixed(1, 100f);
        var options = new TableOptions { FollowTail = true, Selection = TableSelectionMode.Single };
        void Draw(Gui gui) => gui.Table(state, source, columns, options);
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Frame(Draw);
        Assert.NotNull(harness.Gui.RootNode!.FindChildById("table/row99"));

        harness.Gui.ScrollToTop("table/body");
        harness.Frame(Draw);
        source.AppendRange(Enumerable.Range(100, 200));
        harness.Frame(Draw);
        Assert.NotNull(harness.Gui.RootNode!.FindChildById("table/row100"));

        harness.Gui.ScrollToBottom("table/body");
        harness.Frame(Draw);
        source.Append(300);
        harness.Frame(Draw);
        Assert.NotNull(harness.Gui.RootNode!.FindChildById("table/row300"));
    }

    [Fact]
    public void WheelAwaySuspendsFollowingAndWheelBackResumesIt()
    {
        using var harness = new FrameHarness(Width, Height);
        var source = new StreamingTableSource<int>(500);
        source.AppendRange(Enumerable.Range(0, 100));
        var state = new TableState();
        var columns = Fixed(1, 100f);
        var options = new TableOptions { FollowTail = true, Selection = TableSelectionMode.Single };
        void Draw(Gui gui) => gui.Table(state, source, columns, options);
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Frame(Draw);
        var body = harness.Gui.RootNode!.FindChildById("table/body")!;
        harness.Input.MoveTo(FrameHarness.Center(body));
        harness.Input.Scroll(3f);
        source.Append(100);
        harness.Frame(Draw);
        var scroll = harness.Gui.GetScrollState("table/body")!;
        var away = scroll.ScrollOffset.Y;
        source.Append(101);
        harness.Frame(Draw);
        Assert.Equal(away, scroll.ScrollOffset.Y, 0.5f);
        Assert.True(scroll.ScrollOffset.Y < scroll.ContentSize.Y - scroll.ViewportSize.Y - 1f);

        harness.Input.Scroll(-20f);
        harness.Frame(Draw);
        source.Append(102);
        harness.Frame(Draw);
        Assert.Equal(scroll.ContentSize.Y - scroll.ViewportSize.Y, scroll.ScrollOffset.Y, 1f);
        var row = harness.Gui.RootNode!.FindChildById("table/row102")!;
        Assert.True(row.Rect.Y < body.Rect.Y + body.Rect.H);
    }

    [Fact]
    public void RetentionKeepsTheVisibleSortedRowInPlace()
    {
        using var harness = new FrameHarness(Width, Height);
        var source = new StreamingTableSource<int>(100);
        source.AppendRange(Enumerable.Range(0, 100));
        var state = new TableState();
        var column = TableColumn<int>.Of("Value", static value => value, width: 100f);
        var columns = new TableColumns<int>([column]);
        var options = new TableOptions { Selection = TableSelectionMode.Single };
        void Draw(Gui gui) => gui.Table(state, source, columns, options);
        harness.Frame(Draw);
        source.ApplySort([new TableSort(column, TableSortDirection.Descending)]);
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Gui.ScrollBy("table/body", new Vector2(0f, 480f));
        harness.Frame(Draw);
        var before = harness.Gui.RootNode!.FindChildById("table/row79")!.Rect.Y;
        source.AppendRange(Enumerable.Range(100, 10));
        harness.Frame(Draw);
        Assert.Equal(before, harness.Gui.RootNode!.FindChildById("table/row79")!.Rect.Y, 0.5f);
    }

    sealed class Details : ITableRowDetails<int>
    {
        public bool HasDetails(in TableRowContext<int> row) => true;
        public float GetHeight(in TableRowContext<int> row) => 50f;
        public void Render(Gui gui, in TableRowContext<int> row, float width, float height) { }
    }
}
