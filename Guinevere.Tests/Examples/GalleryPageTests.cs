using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Examples;

/// <summary>Checks the example gallery's headless rendering and file tree data.</summary>
public class GalleryPageTests
{
    /// <summary>Draws a gallery page and checks that it produces visible content.</summary>
    [Theory]
    [InlineData("Styling")]
    [InlineData("Headless controls")]
    [InlineData("Motion")]
    [InlineData("Easings")]
    [InlineData("Events and cursors")]
    [InlineData("Alignment")]
    [InlineData("File tree")]
    [InlineData("Scrolling")]
    [InlineData("Buttons")]
    [InlineData("Drag and drop")]
    [InlineData("Feedback")]
    [InlineData("Menu")]
    [InlineData("Control gallery")]
    [InlineData("Tour shell")]
    [InlineData("Typography")]
    [InlineData("Text scrolling")]
    [InlineData("Navigation")]
    [InlineData("Selection")]
    [InlineData("File browsers")]
    public void GalleryPageRenders(string page)
    {
        using var harness = new FrameHarness(1200, 1200);
        harness.Gui.AddStyleSheet(Example01.Example01.Stylesheet);
        Controls01.Program.ApplyDefaultSheet(harness.Gui);
        var palette = Shared.ColorPalette.Dark;
        Action<Gui> draw = page switch
        {
            "Styling" => gui => Example01.Example01.Styling(gui, palette),
            "Headless controls" => gui => Example01.Example01.HeadlessControls(gui, palette),
            "Motion" => gui => Example01.Example01.Motion(gui, palette),
            "Easings" => gui => Example01.Example01.Easings(gui, palette),
            "Events and cursors" => gui => Example01.Example01.EventsAndCursors(gui, palette),
            "Alignment" => gui => Example01.Example01.Alignment(gui, palette),
            "File tree" => Controls01.Program.TreeViewBreadcrumb,
            "Scrolling" => Controls01.Program.ScrollingContent,
            "Buttons" => Controls01.Program.ButtonsContent,
            "Drag and drop" => gui => Example01.Example01.DragAndDrop(gui, palette),
            "Feedback" => Controls01.Program.FeedbackContent,
            "Menu" => Controls01.Program.MenuBarContent,
            "Control gallery" => Controls01.Program.Draw,
            "Tour shell" => gui => new Example01.Example01(gui).Draw(),
            "Typography" => gui => Example01.Example01.Typography(gui, palette),
            "Text scrolling" => gui => Example01.Example01.Scrolling(gui, palette),
            "Navigation" => Controls01.Program.NavigationContent,
            "Selection" => Controls01.Program.SelectionContent,
            "File browsers" => Controls01.Program.DialogContent,
            _ => throw new ArgumentOutOfRangeException(nameof(page)),
        };

        harness.Frame(draw);
        Assert.NotEmpty(harness.Gui.RootNode!.Children);
        Assert.True(harness.Gui.TextLayoutBuilds > 0);
        using var image = harness.Snapshot();
        using var bitmap = SkiaSharp.SKBitmap.FromImage(image);
        Assert.Contains(bitmap.Pixels, static pixel => pixel.Alpha > 0);
    }

    /// <summary>Checks the demo tree's rows and the shared icon delegates.</summary>
    [Fact]
    public void FileTreeKeepsItsRowsAndReusesIcons()
    {
        var rows = Controls01.Program.FileTree();

        Assert.Equal(18, rows.Count);
        Assert.Equal("proj", rows[0].Id);
        Assert.True(rows[0].HasChildren);
        Assert.Equal("assets/audio/bgm", rows[^1].Id);
        Assert.Same(rows[0].Icon, rows[1].Icon);
        Assert.Same(rows[3].Icon, rows[^1].Icon);
        Assert.NotSame(rows[0].Icon, rows[3].Icon);
    }

    /// <summary>Selecting a tree row updates the breadcrumb on the next frame.</summary>
    [Fact]
    public void FileTreeSelectionUpdatesBreadcrumb()
    {
        using var harness = new FrameHarness(800, 600);
        Controls01.Program.ApplyDefaultSheet(harness.Gui);
        harness.Frame(Controls01.Program.TreeViewBreadcrumb);
        var row = harness.Gui.RootNode!.FindChildById("treeview/row0");
        Assert.NotNull(row);
        harness.Click(Controls01.Program.TreeViewBreadcrumb, FrameHarness.Center(row));
        harness.Frame(Controls01.Program.TreeViewBreadcrumb);

        Assert.Equal("The trail now shows the path to Guinevere.", Controls01.Program._treeCrumbStatus);
    }

    /// <summary>Opens each navigation menu and builds its dropdown rows.</summary>
    [Theory]
    [InlineData(0, "File")]
    [InlineData(1, "Edit")]
    [InlineData(2, "View")]
    public void NavigationMenuOpens(int index, string name)
    {
        using var harness = new FrameHarness(800, 600);
        Controls01.Program.ApplyDefaultSheet(harness.Gui);
        static void Draw(Gui gui)
        {
            using var host = gui.Node().ExpandWidth().Enter();
            Controls01.Program.MenuBarContent(gui);
        }

        harness.Frame(Draw);
        var bar = harness.Gui.RootNode!.Children[0].Children[0];
        harness.Click(Draw, FrameHarness.Center(bar.Children[index]));
        harness.Frame(Draw);

        var menu = harness.Gui.RootNode!.FindChildById($"/menubar/{name}/v0");
        Assert.NotNull(menu);
        Assert.NotEmpty(menu.Children);
    }

    /// <summary>Reports tree clicks and updates the breadcrumb for a selected row.</summary>
    [Theory]
    [InlineData(MouseButton.Left, 1, "Selected Guinevere")]
    [InlineData(MouseButton.Left, 2, "Double-clicked Guinevere")]
    [InlineData(MouseButton.Right, 1, "Right-clicked Guinevere")]
    [InlineData(MouseButton.Middle, 1, "Middle-clicked Guinevere")]
    public void TreeClickReportsButtonAndCount(MouseButton button, int count, string expected)
    {
        var item = Controls01.Program.FileTree()[0];
        Controls01.Program.OnTreeClick(new TreeViewEvent(item, button, count));

        Assert.Equal(expected, Controls01.Program._treeStatus);
        if (button == MouseButton.Left)
        {
            Assert.Equal("The trail now shows the path to Guinevere.", Controls01.Program._treeCrumbStatus);
        }
    }

    /// <summary>The responsive demo stacks mobile content and places larger layouts side by side.</summary>
    [Theory]
    [InlineData(400, 2, true)]
    [InlineData(800, 2, false)]
    [InlineData(1100, 3, false)]
    public void ResponsiveLayoutMatchesStageWidth(int width, int blocks, bool stacked)
    {
        using var harness = new FrameHarness(width, 800);
        harness.Frame(static gui => Example01.Example01.Responsive(gui, Shared.ColorPalette.Dark));

        var content = harness.Gui.RootNode!.Children[0].Children[1].Children[1];
        Assert.Equal(blocks, content.Children.Count);
        var first = content.Children[0].Rect;
        var second = content.Children[1].Rect;
        if (stacked)
        {
            Assert.True(second.Y >= first.Y + first.H);
        }
        else
        {
            Assert.True(second.X >= first.X + first.W);
        }
    }

    /// <summary>The scrolling gallery switches panels and its jump buttons move the list.</summary>
    [Fact]
    public void ScrollingGallerySwitchesPanelsAndJumps()
    {
        using var harness = new FrameHarness(1000, 600);
        Controls01.Program.ApplyDefaultSheet(harness.Gui);
        var original = Controls01.Program._scrollDemo;
        try
        {
            Controls01.Program._scrollDemo = 1;
            harness.Frame(Controls01.Program.ScrollingContent);
            Assert.True(harness.Gui.TextLayoutBuilds > 0);

            Controls01.Program._scrollDemo = 2;
            harness.Frame(Controls01.Program.ScrollingContent);
            var menu = harness.Gui.RootNode!.Children[0].Children[0].Children[0];
            foreach (var (button, expected) in new[] { (9, 1f), (8, 0.5f), (7, 0f) })
            {
                harness.Click(Controls01.Program.ScrollingContent, FrameHarness.Center(menu.Children[button]));
                Assert.InRange(harness.Gui.GetScrollPercentage(Controls01.Program._scrollNodeId, Axis.Vertical),
                    expected - 0.01f, expected + 0.01f);
            }
        }
        finally
        {
            Controls01.Program._scrollDemo = original;
        }
    }

    /// <summary>Page keys move through the tour and wrap at either end.</summary>
    [Fact]
    public void TourPageKeysNavigateAndWrap()
    {
        using var harness = new FrameHarness(1200, 800);
        var tour = new Example01.Example01(harness.Gui);
        void Draw(Gui _) => tour.Draw();
        var original = Example01.Example01._demoIndex;
        try
        {
            Example01.Example01._demoIndex = 0;
            harness.Frame(Draw);
            harness.Input.PressKey(KeyboardKey.PageUp);
            harness.Frame(Draw);
            Assert.Equal(17, Example01.Example01._demoIndex);
            harness.Input.ReleaseKey(KeyboardKey.PageUp);
            harness.Frame(Draw);
            harness.Input.PressKey(KeyboardKey.PageDown);
            harness.Frame(Draw);
            Assert.Equal(0, Example01.Example01._demoIndex);
            harness.Input.ReleaseKey(KeyboardKey.PageDown);
            harness.Frame(Draw);
            harness.Input.PressKey(KeyboardKey.A);
            harness.Frame(Draw);
            Assert.Equal(0, Example01.Example01._demoIndex);
        }
        finally
        {
            Example01.Example01._demoIndex = original;
        }
    }
}
