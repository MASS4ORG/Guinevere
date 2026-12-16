using Autoformers;
using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Autoformers;

public partial class FormGroupsTests
{
    [Fact]
    public void HorizontalGroupLaysOutItsMembersSideBySide()
    {
        using var harness = new FrameHarness(800, 1200);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new HorizontalSettings()), "horizontal",
            new FormRenderContext()));

        var first = Find(harness.Gui, "horizontal/s0/group0/f0")!.Rect;
        var second = Find(harness.Gui, "horizontal/s0/group0/f1")!.Rect;
        Assert.True(second.X >= first.X + first.W);
    }

    [Fact]
    public void UnnamedHorizontalMembersRenderSideBySideInOneRow()
    {
        using var harness = new FrameHarness(800, 1200);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new UnnamedGroups()), "unnamed", new FormRenderContext()));

        var first = Find(harness.Gui, "unnamed/s0/group2/f0")!.Rect;
        var second = Find(harness.Gui, "unnamed/s0/group2/f1")!.Rect;
        Assert.Null(Find(harness.Gui, "unnamed/s0/group3/group"));
        Assert.True(second.X >= first.X + first.W);
    }

    [Fact]
    public void HorizontalGroupIsUnframedWithoutHeadingOrDefaultGap()
    {
        using var harness = new FrameHarness(800, 1200);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new HorizontalSettings()), "row", new FormRenderContext()));

        var group = Find(harness.Gui, "row/s0/group0/group")!.Rect;
        var first = Find(harness.Gui, "row/s0/group0/f0")!.Rect;
        var second = Find(harness.Gui, "row/s0/group0/f1")!.Rect;
        Assert.Null(Find(harness.Gui, "row/s0/group0/head"));
        Assert.Equal(group.X, first.X, 0.5f);
        Assert.Equal(first.X + first.W, second.X, 0.5f);
    }

    [Fact]
    public void HorizontalGroupHasNoGapOrTitleByDefault()
    {
        var group = Assert.Single(FormBuilder.Build(new HorizontalSettings()).Sections[0].Layout).Group!;

        Assert.Equal(0f, group.Style.Gap);
        Assert.Null(group.Style.Title);
    }

    [Fact]
    public void HorizontalGroupTitleIsItsOnlyHeading()
    {
        using var harness = new FrameHarness(800, 1200);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new TitledRow()), "titled", new FormRenderContext()));

        Assert.NotNull(Find(harness.Gui, "titled/s0/group0/head"));
        Assert.NotNull(Find(harness.Gui, "titled/s0/group0/f0"));
    }

    [Fact]
    public void HorizontalGroupLimitOptionsReachItsLayoutStyle()
    {
        var items = FormBuilder.Build(new HorizontalLimits()).Sections[0].Layout;
        var row = items[0].Group!.Style;
        var capped = items[1].Group!.Style;
        var floored = items[2].Group!.Style;

        Assert.Equal((140f, 12f, 0.1f), (row.LabelWidth, row.PaddingLeft, row.PaddingRight));
        Assert.Equal(300f, capped.MaxWidth);
        Assert.Equal((50f, 300f), (floored.Width, floored.MinWidth));
    }

    [Fact]
    public void HorizontalGroupLimitOptionsDefaultToUnset()
    {
        var style = Assert.Single(FormBuilder.Build(new HorizontalSettings()).Sections[0].Layout).Group!.Style;

        Assert.Equal((0f, 0f, 0f, 0f, 0f), (style.LabelWidth, style.PaddingLeft, style.PaddingRight, style.MinWidth,
            style.MaxWidth));
    }

    [Fact]
    public void HorizontalGroupLabelWidthSetsTheLabelColumnOfEveryMember()
    {
        using var harness = new FrameHarness(800, 1200);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new HorizontalLimits()), "limits",
            new FormRenderContext()));

        Assert.Equal(140f, Find(harness.Gui, "limits/s0/group0/f0/label")!.Rect.W, 0.5f);
        Assert.Equal(140f, Find(harness.Gui, "limits/s0/group0/f1/label")!.Rect.W, 0.5f);
    }

    [Fact]
    public void HorizontalGroupWithoutLabelWidthKeepsTheFormDefaultLabelColumn()
    {
        using var harness = new FrameHarness(800, 1200);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new HorizontalSettings()), "defaults",
            new FormRenderContext()));

        Assert.Equal(FormLabelWidth.Default, Find(harness.Gui, "defaults/s0/group0/f0/label")!.Rect.W, 0.5f);
    }

    [Fact]
    public void HorizontalGroupPaddingInsetsItsMembersInPixelsAndFractions()
    {
        using var harness = new FrameHarness(800, 1200);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new HorizontalLimits()), "padded",
            new FormRenderContext()));

        var group = Find(harness.Gui, "padded/s0/group0/group")!.Rect;
        var first = Find(harness.Gui, "padded/s0/group0/f0")!.Rect;
        var second = Find(harness.Gui, "padded/s0/group0/f1")!.Rect;
        Assert.Equal(12f, first.X - group.X, 0.5f);
        Assert.Equal(group.W * 0.1f, group.X + group.W - (second.X + second.W), 0.5f);
    }

    [Fact]
    public void HorizontalGroupMaxWidthCapsAGroupThatWouldFill()
    {
        using var harness = new FrameHarness(800, 1200);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new HorizontalLimits()), "capped",
            new FormRenderContext()));

        Assert.Equal(300f, Find(harness.Gui, "capped/s0/group2/group")!.Rect.W, 0.5f);
    }

    [Fact]
    public void HorizontalGroupMinWidthFloorsAGroupSizedSmallerThanIt()
    {
        using var harness = new FrameHarness(800, 1200);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new HorizontalLimits()), "floored",
            new FormRenderContext()));

        Assert.Equal(300f, Find(harness.Gui, "floored/s0/group3/group")!.Rect.W, 0.5f);
    }
}
