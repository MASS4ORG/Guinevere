using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>Box label visibility and centering, unnamed groups, and horizontal width, margins and gap.</summary>
public class GroupPresentationTests
{
    [Fact]
    public void UnnamedBoxGroupsShareOneFrame()
    {
        var group = Assert.Single(FormBuilder.Build(new UnnamedBoxes()).Sections[0].Layout).Group!;

        Assert.Equal(FormGroupKind.Box, group.Kind);
        Assert.Equal(["Solo", "Other"], group.Items.Select(static item => item.Field!.Name));
    }

    [Fact]
    public void UnnamedHorizontalGroupStoresItsWidth()
    {
        var group = Assert.Single(FormBuilder.Build(new UnnamedRow()).Sections[0].Layout).Group!;

        Assert.Equal((FormGroupKind.Horizontal, string.Empty), (group.Kind, group.Name));
        Assert.InRange(Assert.Single(group.Items).Cell.Width, 0.499f, 0.501f);
    }

    [Fact]
    public void BoxGroupStyleCarriesLabelSettingsIntoTheLayout()
    {
        var layout = FormBuilder.Build(new LabelSettings()).Sections[0].Layout;
        var hidden = Assert.Single(layout, static item => item.Group?.Name == "Hidden").Group!;
        var centered = Assert.Single(layout, static item => item.Group?.Name == "Centered").Group!;

        Assert.False(hidden.Style.ShowLabel);
        Assert.True(centered.Style.CenterLabel);
        Assert.True(centered.Style.ShowLabel);
    }

    [Fact]
    public void HiddenBoxLabelDrawsNoHeadingButKeepsTheBorderAndMembers()
    {
        using var harness = new FrameHarness(800, 600);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new LabelSettings()), "labels",
            new FormRenderContext()));

        Assert.Null(Find(harness.Gui, "labels/s0/group0/head"));
        Assert.NotNull(Find(harness.Gui, "labels/s0/group0/group"));
        Assert.NotNull(Find(harness.Gui, "labels/s0/group0/f0"));
    }

    [Fact]
    public void CenteredBoxLabelSitsInTheMiddleOfItsHeading()
    {
        using var harness = new FrameHarness(800, 600);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new LabelSettings()), "labels",
            new FormRenderContext()));
        var heading = Find(harness.Gui, "labels/s0/group1/head")!.Rect;

        var (first, last) = InkColumns(harness, heading);

        Assert.InRange((first + last) / 2f - (heading.X + heading.W / 2f), -4f, 4f);
    }

    [Fact]
    public void LeftBoxLabelStartsAtTheHeadingEdge()
    {
        using var harness = new FrameHarness(800, 600);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new LabelSettings()), "labels",
            new FormRenderContext()));
        var heading = Find(harness.Gui, "labels/s0/group2/head")!.Rect;

        var (first, _) = InkColumns(harness, heading);

        Assert.InRange(first - heading.X, 0f, 40f);
    }

    [Fact]
    public void HorizontalPixelWidthSetsTheGroupWidth()
    {
        using var harness = new FrameHarness(800, 600);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new WidthSettings()), "widths",
            new FormRenderContext()));

        Assert.InRange(Find(harness.Gui, "widths/s0/group0/cell0")!.Rect.W, 199.5f, 200.5f);
    }

    [Fact]
    public void HorizontalFractionalWidthSharesTheParentWidth()
    {
        using var harness = new FrameHarness(800, 600);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new WidthSettings()), "widths",
            new FormRenderContext()));
        var half = Find(harness.Gui, "widths/s0/group1/cell0")!.Rect.W;
        var full = Find(harness.Gui, "widths/s0/group2/cell0")!.Rect.W;

        Assert.InRange(half, full * 0.5f - 0.5f, full * 0.5f + 0.5f);
    }

    [Fact]
    public void HorizontalMarginsInsetTheGroupFromTheParent()
    {
        using var harness = new FrameHarness(800, 600);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new WidthSettings()), "widths",
            new FormRenderContext()));
        var full = Find(harness.Gui, "widths/s0/group2/cell0")!.Rect;
        var shifted = Find(harness.Gui, "widths/s0/group3/cell0")!.Rect;

        Assert.InRange(shifted.X - full.X, 39.5f, 40.5f);
        Assert.InRange(full.W - shifted.W, 59.5f, 60.5f);
    }

    [Fact]
    public void HorizontalGapSpacesAdjacentMembers()
    {
        using var harness = new FrameHarness(800, 600);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new WidthSettings()), "widths",
            new FormRenderContext()));
        var first = Find(harness.Gui, "widths/s0/group4/f0")!.Rect;
        var second = Find(harness.Gui, "widths/s0/group4/f1")!.Rect;

        Assert.InRange(second.X - (first.X + first.W), 11.5f, 12.5f);
    }

    /// <summary>The leftmost and rightmost columns where a heading's ink differs from its background.</summary>
    static (float First, float Last) InkColumns(FrameHarness harness, Rect area)
    {
        using var image = harness.Snapshot();
        using var pixmap = image.PeekPixels();
        var pixels = pixmap.GetPixelSpan();
        var background = Pixel(pixels, pixmap.RowBytes, (int)area.X + 1, (int)area.Y + 1);
        var first = int.MaxValue;
        var last = int.MinValue;
        for (var y = (int)area.Y; y < (int)(area.Y + area.H); y++)
        {
            for (var x = (int)area.X; x < (int)(area.X + area.W); x++)
            {
                if (Distance(Pixel(pixels, pixmap.RowBytes, x, y), background) < 90)
                {
                    continue;
                }

                first = Math.Min(first, x);
                last = Math.Max(last, x);
            }
        }

        Assert.NotEqual(int.MaxValue, first);
        return (first, last);
    }

    static (int B, int G, int R) Pixel(ReadOnlySpan<byte> pixels, int rowBytes, int x, int y)
    {
        var offset = y * rowBytes + x * 4;
        return (pixels[offset], pixels[offset + 1], pixels[offset + 2]);
    }

    static int Distance((int B, int G, int R) left, (int B, int G, int R) right) =>
        Math.Abs(left.B - right.B) + Math.Abs(left.G - right.G) + Math.Abs(left.R - right.R);

    static LayoutNode? Find(Gui gui, string id) => Walk(gui.RootNode!).FirstOrDefault(node => node.Id == id);

    static IEnumerable<LayoutNode> Walk(LayoutNode node) => node.Children.SelectMany(Walk).Prepend(node);

    sealed class UnnamedBoxes
    {
        [BoxGroup(showLabel: false)] public int Solo { get; set; }
        [BoxGroup] public int Other { get; set; }
    }

    sealed class UnnamedRow
    {
        [HorizontalGroup(0.5f)] public int Half { get; set; }
    }

    sealed class LabelSettings
    {
        [BoxGroup("Hidden", showLabel: false)] public int Hidden { get; set; }
        [BoxGroup("Centered", centerLabel: true)] public int Centered { get; set; }
        [BoxGroup("Left")] public int Left { get; set; }
    }

    sealed class WidthSettings
    {
        [HorizontalGroup("Pixels", 200f)] public int Pixels { get; set; }
        [HorizontalGroup("Half", 0.5f)] public int Half { get; set; }
        [HorizontalGroup("Full")] public int Full { get; set; }
        [HorizontalGroup("Shifted", 0f, 40f, 20f)] public int Shifted { get; set; }
        [HorizontalGroup("Gap", Gap = 12f)] public int GapFirst { get; set; }
        [HorizontalGroup("Gap", Gap = 12f)] public int GapSecond { get; set; }
    }
}
