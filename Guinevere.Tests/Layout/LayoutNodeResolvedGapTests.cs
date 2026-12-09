using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Layout;

/// <summary>Checks <see cref="LayoutNode.ResolvedGapPixels"/> against the distances children are placed at.</summary>
public class LayoutNodeResolvedGapTests : LayoutNodeTestBase
{
    /// <summary>A container at the root's top-left holding fixed-size children.</summary>
    (LayoutNode Root, LayoutNode Container, LayoutNode[] Children) Flow(Axis axis, float width, float height,
        Action<LayoutNode> configure, params (float W, float H)[] children)
    {
        var gui = CreateTestGui();
        var root = LayoutNode.CreateRoot(gui, 800f, 600f);
        var container = CreateTestLayoutNode(gui, root, width, height).Direction(axis);
        configure(container);
        root.AddChild(container);
        var nodes = new LayoutNode[children.Length];
        for (var i = 0; i < children.Length; i++)
        {
            nodes[i] = container.AddChild(CreateTestLayoutNode(gui, container, children[i].W, children[i].H));
        }

        return (root, container, nodes);
    }

    /// <summary>The distance between two consecutive children's rects, excluding their margins.</summary>
    static float MeasuredGap(LayoutNode first, LayoutNode second, bool horizontal) => horizontal
        ? second.Rect.X - second.MarginLeftPixels - (first.Rect.X + first.Rect.W + first.MarginRightPixels)
        : second.Rect.Y - second.MarginTopPixels - (first.Rect.Y + first.Rect.H + first.MarginBottomPixels);

    [Fact]
    public void PixelGapInARowMatchesTheMeasuredDistance()
    {
        var (root, container, children) = Flow(Axis.Horizontal, 400f, 50f,
            static c => c.Gap(10f), (50f, 50f), (50f, 50f), (50f, 50f));

        root.CalculateLayout();

        Assert.Equal(10f, container.ResolvedGapPixels, 2);
        Assert.Equal(10f, MeasuredGap(children[0], children[1], horizontal: true), 2);
        Assert.Equal(10f, MeasuredGap(children[1], children[2], horizontal: true), 2);
    }

    [Fact]
    public void PercentageGapInARowResolvesAgainstTheContentWidthAndExcludesMargins()
    {
        var (root, container, children) = Flow(Axis.Horizontal, 300f, 50f,
            static c => c.Gap(Size.Percentage(0.1f) + 5f), (50f, 50f), (50f, 50f));
        children[0].MarginRight(4f).MarginLeft(6f);
        children[1].MarginLeft(3f);

        root.CalculateLayout();

        // 10% of the 300 px content width plus 5 px: 35 px, the margins are not part of it.
        Assert.Equal(35f, container.ResolvedGapPixels, 2);
        Assert.Equal(35f, MeasuredGap(children[0], children[1], horizontal: true), 2);
    }

    [Fact]
    public void PercentageGapInAColumnResolvesAgainstTheContentHeight()
    {
        var (root, container, children) = Flow(Axis.Vertical, 100f, 300f,
            static c => c.Gap(Size.Percentage(0.1f)), (50f, 50f), (50f, 50f), (50f, 50f));
        children[1].MarginTop(7f).MarginBottom(2f);

        root.CalculateLayout();

        // 10% of the 300 px content height: 30 px.
        Assert.Equal(30f, container.ResolvedGapPixels, 2);
        Assert.Equal(30f, MeasuredGap(children[0], children[1], horizontal: false), 2);
        Assert.Equal(30f, MeasuredGap(children[1], children[2], horizontal: false), 2);
    }

    [Fact]
    public void ZeroGapReportsZeroAndMeasuresZero()
    {
        var (root, container, children) = Flow(Axis.Horizontal, 400f, 50f,
            static _ => { }, (50f, 50f), (50f, 50f));

        root.CalculateLayout();

        Assert.Equal(0f, container.ResolvedGapPixels);
        Assert.Equal(0f, MeasuredGap(children[0], children[1], horizontal: true), 2);
    }

    [Fact]
    public void NodeWithoutFlowChildrenReportsZero()
    {
        var (root, container, _) = Flow(Axis.Vertical, 100f, 100f, static c => c.Gap(10f));

        root.CalculateLayout();

        Assert.Equal(0f, container.ResolvedGapPixels);
    }

    [Fact]
    public void PercentageGapResolvesAgainstTheContentWidthAfterPadding()
    {
        var (root, container, children) = Flow(Axis.Horizontal, 300f, 100f,
            static c => c.Gap(Size.Percentage(0.1f)).Padding(20f), (50f, 50f), (50f, 50f));

        root.CalculateLayout();

        // 300 px minus 2 x 20 px padding leaves 260 px; 10% of that is 26 px.
        Assert.Equal(26f, container.ResolvedGapPixels, 2);
        Assert.Equal(26f, MeasuredGap(children[0], children[1], horizontal: true), 2);
    }

    [Fact]
    public void SpaceBetweenRowReportsTheDistanceItPlacesChildrenAt()
    {
        var (root, container, children) = Flow(Axis.Horizontal, 400f, 50f,
            static c => c.Spacing(SpacingTypes.SpaceBetween), (50f, 50f), (50f, 50f), (50f, 50f));

        root.CalculateLayout();

        // 400 - 3 x 50 = 250 free, shared by two gaps: 125 px each.
        Assert.Equal(125f, container.ResolvedGapPixels, 2);
        Assert.Equal(125f, MeasuredGap(children[0], children[1], horizontal: true), 2);
        Assert.Equal(125f, MeasuredGap(children[1], children[2], horizontal: true), 2);
    }

    [Fact]
    public void WrappedRowReportsTheGapWithinALine()
    {
        var (root, container, children) = Flow(Axis.Horizontal, 220f, 200f,
            static c => c.Wrap(0).Gap(Size.Percentage(0.1f)), (60f, 50f), (60f, 50f), (60f, 50f));

        root.CalculateLayout();

        // 10% of the 220 px line width is 22 px; the third child wraps onto its own line.
        Assert.Equal(22f, container.ResolvedGapPixels, 2);
        Assert.Equal(22f, MeasuredGap(children[0], children[1], horizontal: true), 2);
        Assert.True(children[2].Rect.Y > children[0].Rect.Y);
    }

    [Fact]
    public void AbsoluteChildDoesNotChangeTheFlowGap()
    {
        var gui = CreateTestGui();
        var root = LayoutNode.CreateRoot(gui, 800f, 600f);
        var container = CreateTestLayoutNode(gui, root, 400f, 50f).Direction(Axis.Horizontal).Gap(10f);
        root.AddChild(container);
        var first = container.AddChild(CreateTestLayoutNode(gui, container, 50f, 50f));
        var second = container.AddChild(CreateTestLayoutNode(gui, container, 50f, 50f));
        container.AddChild(CreateTestLayoutNode(gui, container, 30f, 30f)).Absolute(5f, 7f);

        root.CalculateLayout();

        Assert.Equal(10f, container.ResolvedGapPixels, 2);
        Assert.Equal(10f, MeasuredGap(first, second, horizontal: true), 2);
    }

    [Fact]
    public void PercentOfGapReadsTheLastLayoutAfterTheNextFrameBegins()
    {
        using var frame = new FrameHarness();
        LayoutNode? row = null;
        frame.Frame(g =>
        {
            var source = g.Node(200, 40, "source");
            row = g.Node(300, 50, "row").Direction(Axis.Horizontal).Gap(Size.PercentOf(source, 0.1f));
            using (row.Enter())
            {
                g.Node(50, 50, "a");
                g.Node(50, 50, "b");
            }
        });

        Assert.Equal(20f, row!.ResolvedGapPixels, 2);

        // The source is not rebuilt, so a reference read would throw; the stored gap must still answer.
        frame.Frame(static _ => { });

        Assert.Equal(20f, row!.ResolvedGapPixels, 2);
    }
}
