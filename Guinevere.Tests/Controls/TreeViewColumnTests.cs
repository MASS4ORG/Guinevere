using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Controls;

/// <summary>
/// Covers the trailing tree columns: the node shape of a row with and without them, virtualization, where
/// the indent lives, and which clicks reach the row.
/// </summary>
public class TreeViewColumnTests
{
    const int Width = 400;
    const int Height = 400;
    /// <summary>The base sheet's tree row pitch (<c>$control-field-height</c>).</summary>
    const float Row = 28f;

    static readonly string[] CenterClass = ["center"];

    static readonly Action<Gui, TreeItem> Nop = static (_, _) => { };

    static IReadOnlyList<TreeViewColumn> Columns(Action<Gui, TreeItem>? onRender = null) =>
    [
        new TreeViewColumn("status", onRender ?? Nop) { Width = 40f, Classes = CenterClass },
        new TreeViewColumn("actions", Nop) { Width = 24f, Interactive = true }
    ];

    static List<TreeItem> Tree(int roots, int childrenPerRoot = 0)
    {
        var items = new List<TreeItem>();
        for (var r = 0; r < roots; r++)
        {
            items.Add(new TreeItem($"root{r}", $"Root {r}", 0, childrenPerRoot > 0));
            for (var c = 0; c < childrenPerRoot; c++)
            {
                items.Add(new TreeItem($"root{r}/child{c}", $"Child {c}", 1));
            }
        }

        return items;
    }

    static Gui RunFrames(IReadOnlyList<TreeItem> items, TreeViewState state, IReadOnlyList<TreeViewColumn>? columns,
        int frames = 1, ScriptedInputHandler? input = null, Gui? reuse = null,
        Action<TreeItem, string>? onRename = null)
    {
        using var surface = SKSurface.Create(new SKImageInfo(Width, Height));
        input ??= new ScriptedInputHandler();
        var gui = reuse ?? new TestableGui { Input = input };
        gui.Input = input;
        if (gui is TestableGui testable)
        {
            testable.SetScreenRect(Width, Height);
        }

        for (var frame = 0; frame < frames; frame++)
        {
            void Draw() => gui.TreeView(state, items, onRename: onRename, columns: columns);

            gui.Time.Update(0.016);
            gui.SetStage(Pass.Pass1Build);
            gui.BeginFrame(surface.Canvas);
            Draw();
            gui.CalculateLayout();
            gui.SetStage(Pass.Pass2Render);
            Draw();
            gui.Render();
            gui.EndFrame();
            input.NewFrame();
        }

        return gui;
    }

    static LayoutNode Node(Gui gui, string id) => gui.RootNode!.FindChildById(id)!;

    static List<string> Ids(Gui gui, string pattern)
    {
        var ids = new List<string>();
        Visit(gui.RootNode!);
        return ids;

        void Visit(LayoutNode node)
        {
            if (System.Text.RegularExpressions.Regex.IsMatch(node.Id, pattern))
            {
                ids.Add(node.Id);
            }

            foreach (var child in node.Children)
            {
                Visit(child);
            }
        }
    }

    static void ClickAt(Gui gui, IReadOnlyList<TreeItem> items, TreeViewState state,
        IReadOnlyList<TreeViewColumn>? columns, string nodeId)
    {
        var rect = Node(gui, nodeId).Rect;
        var input = new ScriptedInputHandler();
        input.MoveTo(rect.X + (rect.W / 2f), rect.Y + (rect.H / 2f));
        RunFrames(items, state, columns, input: input, reuse: gui);
        input.PressButton();
        RunFrames(items, state, columns, input: input, reuse: gui);
        input.ReleaseButton();
        RunFrames(items, state, columns, input: input, reuse: gui);
    }

    /// <summary>A tree without columns builds the node tree it always did.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoColumnsBuildNoNameOrCellNodes(bool emptyList)
    {
        var gui = RunFrames(Tree(3), new TreeViewState(), emptyList ? [] : null, frames: 2);

        Assert.Empty(Ids(gui, "/(name|status|actions)$"));
        Assert.Equal(3, Ids(gui, @"^treeview/row\d+$").Count);
        Assert.NotNull(Node(gui, "treeview/row0/expander"));
        Assert.Equal(Size.Pixels(8f), Node(gui, "treeview/row0").Style.PaddingLeft);
    }

    /// <summary>Each row holds its name cell first, then one cell per column with that column's width and classes.</summary>
    [Fact]
    public void RowsBuildANameCellThenOneCellPerColumn()
    {
        var gui = RunFrames(Tree(3), new TreeViewState(), Columns(), frames: 2);

        var row = Node(gui, "treeview/row1");
        Assert.Equal(["treeview/row1/name", "treeview/row1/status", "treeview/row1/actions"],
            row.Children.Select(static child => child.Id));

        Assert.Equal(40f, Node(gui, "treeview/row1/status").Rect.W, 1);
        Assert.Equal(24f, Node(gui, "treeview/row1/actions").Rect.W, 1);
        Assert.Equal(Row, Node(gui, "treeview/row1/status").Rect.H, 1);
        Assert.Equal(Width - 8f - 64f, Node(gui, "treeview/row1/name").Rect.W, 1);
        Assert.Equal(Size.Pixels(8f), Node(gui, "treeview/row1").Style.PaddingRight);
        Assert.True(Node(gui, "treeview/row1").Style.PaddingLeft.IsZero);
    }

    /// <summary>A column's classes reach its cells, so a sheet rule on the class styles them.</summary>
    [Fact]
    public void ColumnClassesStyleTheirCells()
    {
        var gui = new TestableGui { Input = new ScriptedInputHandler() };
        gui.StyleSheets.Add(StyleSheet.Parse("tree-cell.center { height = 17; }"));
        RunFrames(Tree(2), new TreeViewState(), Columns(), frames: 2, reuse: gui);

        Assert.Equal(17f, Node(gui, "treeview/row0/status").Rect.H, 1);
        Assert.Equal(Row, Node(gui, "treeview/row0/actions").Rect.H, 1);
    }

    /// <summary>Only the rows in the viewport build cells.</summary>
    [Fact]
    public void OnlyVisibleRowsBuildCells()
    {
        var gui = RunFrames(Tree(2000), new TreeViewState(), Columns(), frames: 3);

        var cells = Ids(gui, "/status$").Count;
        Assert.InRange(cells, 1, 40);
        Assert.Equal(cells, Ids(gui, "/actions$").Count);
    }

    /// <summary>The indent belongs to the name cell, which grows with depth.</summary>
    [Fact]
    public void TheIndentIsOnTheNameCell()
    {
        var state = new TreeViewState();
        state.ExpandAll();
        var gui = RunFrames(Tree(1, 1), state, Columns(), frames: 2);

        var root = Node(gui, "treeview/row0/name").Style.PaddingLeft;
        var child = Node(gui, "treeview/row1/name").Style.PaddingLeft;
        Assert.Equal(Size.Pixels(8f), root);
        Assert.Equal(Size.Pixels(8f + 16f), child);
    }

    /// <summary>A click on the name selects the row and a click on a plain cell does too.</summary>
    [Theory]
    [InlineData("treeview/row1/name")]
    [InlineData("treeview/row1/status")]
    public void ClickingTheNameOrAPlainCellSelectsTheRow(string nodeId)
    {
        var items = Tree(3);
        var state = new TreeViewState();
        var columns = Columns();
        var gui = RunFrames(items, state, columns, frames: 2);

        ClickAt(gui, items, state, columns, nodeId);

        Assert.Equal("root1", state.SelectedId);
    }

    /// <summary>A click on an interactive cell is the cell's own and never reaches the row.</summary>
    [Fact]
    public void ClickingAnInteractiveCellDoesNotSelectTheRow()
    {
        var items = Tree(3);
        var state = new TreeViewState();
        var columns = Columns();
        var gui = RunFrames(items, state, columns, frames: 2);

        ClickAt(gui, items, state, columns, "treeview/row1/actions");

        Assert.Null(state.SelectedId);
    }

    /// <summary>The cell's own renderer runs for each visible row with that row's item.</summary>
    [Fact]
    public void CellsRenderTheirRowItem()
    {
        var seen = new HashSet<string>();
        RunFrames(Tree(3), new TreeViewState(), Columns((_, item) => seen.Add(item.Id)), frames: 2);

        Assert.Equal(["root0", "root1", "root2"], seen.Order());
    }

    /// <summary>The rename box lives in the name cell.</summary>
    [Fact]
    public void RenameWorksInsideTheNameCell()
    {
        var state = new TreeViewState();
        state.BeginRename("root0", "Root 0");
        var gui = RunFrames(Tree(2), state, Columns(), frames: 2, onRename: static (_, _) => { });

        var rename = Node(gui, "treeview/row0/name").Children.Select(static child => child.Id);
        Assert.Contains("treeview/rename/root0", rename);
    }

    /// <summary>A steady tree reuses the cached ids, and a new columns list or count rebuilds them.</summary>
    [Fact]
    public void ColumnIdsAreCachedUntilTheColumnsChange()
    {
        var items = Tree(2);
        var state = new TreeViewState();
        var columns = Columns();
        var gui = RunFrames(items, state, columns, frames: 2);
        var name = state.RowIds(0).Name;
        var cellIds = state.RowIds(0).ColumnIds;

        RunFrames(items, state, columns, frames: 2, reuse: gui);
        Assert.Same(name, state.RowIds(0).Name);
        Assert.Same(cellIds, state.RowIds(0).ColumnIds);
        Assert.Same(cellIds[1], state.RowIds(0).ColumnIds[1]);

        RunFrames(items, state, Columns(), frames: 1, reuse: gui);
        Assert.NotSame(cellIds, state.RowIds(0).ColumnIds);
        Assert.Equal(cellIds, state.RowIds(0).ColumnIds);
    }

    /// <summary>A column needs an id, a renderer and a positive finite width.</summary>
    [Fact]
    public void ColumnsValidateTheirArguments()
    {
        Assert.Throws<ArgumentException>(static () => new TreeViewColumn("", Nop));
        Assert.Throws<ArgumentNullException>(static () => new TreeViewColumn("a", null!));
        Assert.Throws<ArgumentOutOfRangeException>(static () => new TreeViewColumn("a", Nop) { Width = 0f });
        Assert.Throws<ArgumentOutOfRangeException>(static () => new TreeViewColumn("a", Nop) { Width = float.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(static () =>
            new TreeViewColumn("a", Nop) { Width = float.PositiveInfinity });

        var column = new TreeViewColumn("a", Nop);
        Assert.Equal(24f, column.Width, 3);
        Assert.False(column.Interactive);
        Assert.Null(column.Classes);
    }
}
