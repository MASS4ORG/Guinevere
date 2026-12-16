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
        var row = items[0].Group!;
        var first = row.Items[0].Cell;
        var capped = items[1].Group!.Items[0].Cell;
        var floored = items[2].Group!.Items[0].Cell;

        Assert.Equal(140f, row.Style.LabelWidth);
        Assert.Equal((12f, 0.1f), (first.PaddingLeft, first.PaddingRight));
        Assert.Equal(FormCellStyle.Default, row.Items[1].Cell);
        Assert.Equal(300f, capped.MaxWidth);
        Assert.Equal((50f, 300f), (floored.Width, floored.MinWidth));
    }

    [Fact]
    public void HorizontalGroupLimitOptionsDefaultToUnset()
    {
        var group = Assert.Single(FormBuilder.Build(new HorizontalSettings()).Sections[0].Layout).Group!;

        Assert.Equal(0f, group.Style.LabelWidth);
        Assert.All(group.Items, static item => Assert.Equal(FormCellStyle.Default, item.Cell));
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

        var row = Find(harness.Gui, "padded/s0/group0/group")!.Rect;
        var cell = Find(harness.Gui, "padded/s0/group0/cell0")!.Rect;
        var first = Find(harness.Gui, "padded/s0/group0/f0")!.Rect;
        var second = Find(harness.Gui, "padded/s0/group0/f1")!.Rect;
        Assert.Equal(12f, first.X - cell.X, 0.5f);
        Assert.Equal(row.W * 0.1f, cell.X + cell.W - (first.X + first.W), 0.5f);
        Assert.Equal(first.X + first.W + row.W * 0.1f, second.X, 0.5f);
    }

    [Fact]
    public void HorizontalGroupMaxWidthCapsAGroupThatWouldFill()
    {
        using var harness = new FrameHarness(800, 1200);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new HorizontalLimits()), "capped",
            new FormRenderContext()));

        Assert.Equal(300f, Find(harness.Gui, "capped/s0/group2/cell0")!.Rect.W, 0.5f);
    }

    [Fact]
    public void HorizontalGroupMinWidthFloorsAGroupSizedSmallerThanIt()
    {
        using var harness = new FrameHarness(800, 1200);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new HorizontalLimits()), "floored",
            new FormRenderContext()));

        Assert.Equal(300f, Find(harness.Gui, "floored/s0/group3/cell0")!.Rect.W, 0.5f);
    }
}
