using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>Form labels of any length stay in their column at every panel width.</summary>
public class FormLabelsTests
{
    sealed class Inner
    {
        public int InnerSpacingBetweenAllVisibleItems { get; set; }
    }

    sealed class LongLabels
    {
        public string Name { get; set; } = "Popup";
        public bool CloseOnOutsidePress { get; set; }

        [InlineButton(nameof(Reset), "Reset To The Default Value")]
        public int MaximumDistanceFromCamera { get; set; }

        public Inner NestedPlacementSettings { get; set; } = new();
        public List<int> AlternativeDisplayNumbers { get; set; } = [1];
        [HorizontalGroup("Row")] public int MinimumWidthInPixels { get; set; }
        [HorizontalGroup("Row")] public int Max { get; set; }
        public void Reset() { }
    }

    sealed class ShortLabels
    {
        public int X { get; set; }
    }

    sealed class IconButtons
    {
        [InlineButton(nameof(Run), "Recalculate All Bounds", Icon = "✓", IconColor = "#ff0000")]
        public int First { get; set; }

        [InlineButton(nameof(Run), "Recalculate All Bounds", Icon = "✓", IconColor = "#ff0000",
            IconAlignment = IconAlignment.RightOfText)]
        public int Second { get; set; }

        public void Run() { }
    }

    readonly LongLabels _long = new();
    readonly FormRenderContext _context = new();

    void DrawLong(Gui gui) => gui.Form(FormBuilder.Build(_long), "form", _context);

    static IEnumerable<LayoutNode> Walk(LayoutNode node) => node.Children.SelectMany(Walk).Prepend(node);

    static LayoutNode Find(FrameHarness harness, string id) =>
        Walk(harness.Gui.RootNode!).Single(node => node.Id == id);

    static bool IsShortened(FrameHarness harness, string id) =>
        Walk(Find(harness, id)).Any(static node => node.IsTextShortened);

    [Theory]
    [InlineData(200)]
    [InlineData(300)]
    [InlineData(500)]
    public void LabelsNeverReachTheirFields(int width)
    {
        using var harness = new FrameHarness(width, 900);
        harness.Frame(DrawLong);

        var labels = Walk(harness.Gui.RootNode!)
            .Where(static node => node.Id.EndsWith("/label", StringComparison.Ordinal)).ToArray();
        Assert.True(labels.Length >= 8);
        Assert.All(labels, static label =>
        {
            var right = label.Rect.X + label.Rect.W;
            Assert.All(Walk(label), node => Assert.InRange(node.Rect.X + node.Rect.W, 0f, right + 0.6f));
        });

        var editors = new[] { "form/s0/f0", "form/s0/f1", "form/s0/f2" }
            .Select(id => Find(harness, $"{id}/editor").Rect).ToArray();
        Assert.All(editors, editor => Assert.Equal((editors[0].X, editors[0].W), (editor.X, editor.W)));
        Assert.InRange(editors[0].W, width * 0.5f, width);
    }

    [Fact]
    public void ColumnGrowsToTheWidestLabelWhenThereIsRoom()
    {
        using var harness = new FrameHarness(600, 900);
        harness.Frame(DrawLong);

        Assert.InRange(Find(harness, "form/s0/f0/label").Rect.W, FormLabelWidth.Default + 1f, 600f * 0.45f);
        Assert.False(IsShortened(harness, "form/s0/f2/label"));
        Assert.False(IsShortened(harness, "form/s0/f3/f0/label"));
    }

    [Fact]
    public void ShortLabelsKeepTheDefaultColumn()
    {
        using var harness = new FrameHarness(600, 300);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new ShortLabels()), "form", new FormRenderContext()));

        Assert.Equal(FormLabelWidth.Default, Find(harness, "form/s0/f0/label").Rect.W, 0.5f);
    }

    /// <summary>A heading with nothing beside it uses the whole row, so it is not cut to the label column.</summary>
    [Fact]
    public void NestedHeadingUsesTheRow()
    {
        using var harness = new FrameHarness(300, 900);
        harness.Frame(DrawLong);

        Assert.False(IsShortened(harness, "form/s0/f3/head/label"));
        Assert.True(IsShortened(harness, "form/s0/f4/head/label"));
    }

    [Fact]
    public void InlineButtonLeavesRoomForTheEditor()
    {
        using var harness = new FrameHarness(200, 900);
        harness.Frame(DrawLong);

        var editor = Find(harness, "form/s0/f2/editor").Rect;
        var button = Find(harness, "form/s0/f2/inline0").Rect;
        Assert.InRange(button.X - editor.X, 36f, editor.W);
        Assert.InRange(button.X + button.W, 0f, editor.X + editor.W + 0.6f);
    }

    [Theory]
    [InlineData(200, true)]
    [InlineData(600, false)]
    public void HoveringAShortenedLabelShowsAllOfIt(int width, bool shows)
    {
        using var harness = new FrameHarness(width, 900);
        harness.Frame(DrawLong);
        harness.Input.MoveTo(FrameHarness.Center(Find(harness, "form/s0/f1/label")));
        for (var i = 0; i < 60; i++)
        {
            harness.Frame(DrawLong);
        }

        var tooltips = Walk(Find(harness, "form/s0/f1/label")).Where(static node => node.Style.IsAbsolute).ToArray();
        Assert.Equal(shows ? 1 : 0, tooltips.Length);
        Assert.All(tooltips, static node =>
        {
            Assert.True(node.DrawList.Count > 0);
            Assert.DoesNotContain(Walk(node), static child => child.IsTextShortened);
        });
    }

    /// <summary>The label of a narrow button gives way, while its icon, on either side, stays whole.</summary>
    [Fact]
    public void ButtonIconStaysWholeBesideAShortenedLabel()
    {
        using var harness = new FrameHarness(200, 300);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new IconButtons()), "form", new FormRenderContext()));

        Assert.All(new[] { ("f0", true), ("f1", false) }, row =>
        {
            var icon = Find(harness, $"form/s0/{row.Item1}/inline0/icon");
            var text = Find(harness, $"form/s0/{row.Item1}/inline0/text");
            Assert.DoesNotContain(Walk(icon), static node => node.IsTextShortened);
            Assert.Contains(Walk(text), static node => node.IsTextShortened);
            Assert.Equal(row.Item2, icon.Rect.X < text.Rect.X);
        });
    }
}
