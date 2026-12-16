using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>Merged group settings, per-member row cells, group visibility, and the vertical and title groups.</summary>
public class GroupModelTests
{
    [Fact]
    public void EachRowMemberKeepsItsOwnCellWidth()
    {
        var group = Assert.Single(FormBuilder.Build(new MixedWidths()).Sections[0].Layout).Group!;

        Assert.Equal([0.25f, 150f, 0f], group.Items.Select(static item => item.Cell.Width));
    }

    [Fact]
    public void RowCellsAreSizedByTheirOwnMember()
    {
        using var harness = new FrameHarness(800, 600);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new MixedWidths()), "w", new FormRenderContext()));
        var row = Find(harness.Gui, "w/s0/group0/group")!.Rect.W;

        Assert.Equal(row * 0.25f, Find(harness.Gui, "w/s0/group0/cell0")!.Rect.W, 0.5f);
        Assert.Equal(150f, Find(harness.Gui, "w/s0/group0/cell1")!.Rect.W, 0.5f);
        Assert.Equal(row - row * 0.25f - 150f, Find(harness.Gui, "w/s0/group0/cell2")!.Rect.W, 0.5f);
    }

    [Fact]
    public void ANestedColumnTakesTheWidthOfItsFirstMember()
    {
        var split = Assert.Single(FormBuilder.Build(new Columns()).Sections[0].Layout).Group!;

        Assert.Equal([0.5f, 0f], split.Items.Select(static item => item.Cell.Width));
        Assert.Equal([FormGroupKind.Vertical, FormGroupKind.Vertical], split.Items.Select(static item => item.Group!.Kind));

        using var harness = new FrameHarness(800, 600);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new Columns()), "c", new FormRenderContext()));
        var row = Find(harness.Gui, "c/s0/group0/group")!.Rect.W;
        Assert.Equal(row * 0.5f, Find(harness.Gui, "c/s0/group0/cell0")!.Rect.W, 0.5f);
    }

    [Fact]
    public void VerticalGroupHasNoHeadingAndPadsTopAndBottom()
    {
        using var harness = new FrameHarness(800, 600);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new Stacked()), "v", new FormRenderContext()));

        var group = Find(harness.Gui, "v/s0/group0/group")!.Rect;
        var first = Find(harness.Gui, "v/s0/group0/f0")!.Rect;
        var last = Find(harness.Gui, "v/s0/group0/f1")!.Rect;
        Assert.Null(Find(harness.Gui, "v/s0/group0/head"));
        Assert.Equal(10f, first.Y - group.Y, 0.5f);
        Assert.Equal(6f, group.Y + group.H - (last.Y + last.H), 0.5f);
    }

    [Fact]
    public void UnnamedVerticalMembersShareOneGroup()
    {
        var layout = FormBuilder.Build(new UnnamedStack()).Sections[0].Layout;

        var group = Assert.Single(layout).Group!;
        Assert.Equal((FormGroupKind.Vertical, string.Empty), (group.Kind, group.Name));
        Assert.Equal(2, group.Items.Count);
    }

    [Fact]
    public void OrderConstructorArgumentsMapToOrder()
    {
        Assert.Equal(3f, new BoxGroupAttribute("b", order: 3f).Order);
        Assert.Equal(4f, new HorizontalGroupAttribute("h", order: 4f).Order);
        Assert.Equal(5f, new HorizontalGroupAttribute(0.5f, order: 5f).Order);
        Assert.Equal(6f, new VerticalGroupAttribute(6f).Order);
        Assert.Equal(7f, new VerticalGroupAttribute("v", 7f).Order);
        Assert.Equal(8f, new TitleGroupAttribute("t", order: 8f).Order);
        Assert.True(float.IsNaN(new VerticalGroupAttribute().Order));
    }

    [Fact]
    public void GroupIdIsThePathAndGroupNameItsLastSegment()
    {
        var group = new BoxGroupAttribute("Outer/Inner");

        Assert.Equal(("Outer/Inner", "Inner"), (group.GroupID, group.GroupName));
        Assert.Equal(string.Empty, new VerticalGroupAttribute().GroupID);
    }

    [Fact]
    public void SettingsMergeAcrossDeclarationsOfOneGroup()
    {
        var boxes = Assert.Single(FormBuilder.Build(new MergedSettings()).Sections[0].Layout,
            static item => item.Group?.Kind == FormGroupKind.Box).Group!;
        var row = Assert.Single(FormBuilder.Build(new MergedSettings()).Sections[0].Layout,
            static item => item.Group?.Kind == FormGroupKind.Horizontal).Group!;

        Assert.False(boxes.Style.ShowLabel);
        Assert.True(boxes.Style.CenterLabel);
        Assert.Equal(("Late", 12f), (row.Style.Title, row.Style.Gap));
    }

    [Fact]
    public void AGroupSettingOnALaterMemberReachesTheRenderedRow()
    {
        using var harness = new FrameHarness(800, 600);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new MergedSettings()), "m", new FormRenderContext()));
        var first = Find(harness.Gui, "m/s0/group2/f0")!.Rect;
        var second = Find(harness.Gui, "m/s0/group2/f1")!.Rect;

        Assert.Equal(12f, second.X - (first.X + first.W), 0.5f);
    }

    [Fact]
    public void AFractionalGapIsAFractionOfTheRow()
    {
        using var harness = new FrameHarness(800, 600);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new FractionGap()), "g", new FormRenderContext()));
        var row = Find(harness.Gui, "g/s0/group0/group")!.Rect.W;
        var first = Find(harness.Gui, "g/s0/group0/cell0")!.Rect;
        var second = Find(harness.Gui, "g/s0/group0/cell1")!.Rect;

        Assert.Equal(row * 0.1f, second.X - (first.X + first.W), 0.5f);
    }

    [Fact]
    public void AHiddenRowMemberLeavesNoCell()
    {
        using var harness = new FrameHarness(800, 600);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new HiddenCell()), "h", new FormRenderContext()));

        Assert.Null(Find(harness.Gui, "h/s0/group0/cell0"));
        Assert.NotNull(Find(harness.Gui, "h/s0/group0/cell1"));
    }

    [Fact]
    public void VisibleIfHidesTheWholeGroupWhileFalse()
    {
        var model = new Gated();
        using var harness = new FrameHarness(800, 600);
        harness.Frame(gui => gui.Form(FormBuilder.Build(model), "g", new FormRenderContext()));
        Assert.Null(Find(harness.Gui, "g/s0/group0/group"));

        model.Show = true;
        harness.Frame(gui => gui.Form(FormBuilder.Build(model), "g", new FormRenderContext()));
        Assert.NotNull(Find(harness.Gui, "g/s0/group0/group"));
    }

    [Fact]
    public void AnUnreadableVisibleIfHidesTheGroupAndIsReported()
    {
        var failures = new List<FormFailure>();
        var form = FormBuilder.Build(new BadGate(), new FormOptions { FailureReporter = failures.Add });
        using var harness = new FrameHarness(800, 600);
        harness.Frame(gui => gui.Form(form, "b", new FormRenderContext()));

        Assert.Null(Find(harness.Gui, "b/s0/group0/group"));
        Assert.Contains(failures, static failure => failure.Exception.Message.Contains("Missing"));
    }

    [Fact]
    public void AGroupWithOnlyHiddenMembersIsHiddenUnlessAskedToStay()
    {
        using var harness = new FrameHarness(800, 600);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new EmptyGroups()), "e", new FormRenderContext()));

        Assert.Null(Find(harness.Gui, "e/s0/group0/group"));
        Assert.NotNull(Find(harness.Gui, "e/s0/group1/group"));
        Assert.NotNull(Find(harness.Gui, "e/s0/group1/head"));
    }

    [Fact]
    public void TitleGroupCarriesItsOdinSettings()
    {
        var group = Assert.Single(FormBuilder.Build(new Titled()).Sections[0].Layout).Group!;

        Assert.Equal(("Sub", TitleAlignments.Centered, false, false, true),
            (group.Style.Subtitle, group.Style.Alignment, group.Style.HorizontalLine, group.Style.BoldTitle,
                group.Style.Indent));
    }

    [Fact]
    public void TitleGroupDrawsTitleSubtitleAndLineWithoutAFrameAndIndentsItsMembers()
    {
        using var harness = new FrameHarness(800, 600);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new DynamicTitled()), "t", new FormRenderContext()));

        var group = Find(harness.Gui, "t/s0/group0/group")!.Rect;
        var member = Find(harness.Gui, "t/s0/group0/f0")!.Rect;
        Assert.NotNull(Find(harness.Gui, "t/s0/group0/title/text"));
        Assert.NotNull(Find(harness.Gui, "t/s0/group0/title/subtitle"));
        Assert.NotNull(Find(harness.Gui, "t/s0/group0/title/line"));
        Assert.Equal(group.X + 12f, member.X, 0.5f);
    }

    [Fact]
    public void TitleGroupWithoutALineOrSubtitleDrawsOnlyTheTitle()
    {
        using var harness = new FrameHarness(800, 600);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new Titled()), "p", new FormRenderContext()));

        Assert.NotNull(Find(harness.Gui, "p/s0/group0/title/text"));
        Assert.Null(Find(harness.Gui, "p/s0/group0/title/line"));
    }

    static LayoutNode? Find(Gui gui, string id) => Walk(gui.RootNode!).FirstOrDefault(node => node.Id == id);

    static IEnumerable<LayoutNode> Walk(LayoutNode node) => node.Children.SelectMany(Walk).Prepend(node);

    sealed class MixedWidths
    {
        [HorizontalGroup("Split", 0.25f)] public int Left { get; set; }
        [HorizontalGroup("Split", 150f)] public int Middle { get; set; }
        [HorizontalGroup("Split")] public int Right { get; set; }
    }

    sealed class Columns
    {
        [HorizontalGroup("Split", 0.5f), VerticalGroup("Split/Left")] public int A { get; set; }
        [HorizontalGroup("Split"), VerticalGroup("Split/Right")] public int B { get; set; }
    }

    sealed class Stacked
    {
        [VerticalGroup("Stack", PaddingTop = 10f)] public int First { get; set; }
        [VerticalGroup("Stack", PaddingBottom = 6f)] public int Second { get; set; }
    }

    sealed class UnnamedStack
    {
        [VerticalGroup] public int A { get; set; }
        [VerticalGroup] public int B { get; set; }
    }

    sealed class MergedSettings
    {
        [BoxGroup("Box")] public int A { get; set; }
        [BoxGroup("Box", showLabel: false, centerLabel: true)] public int B { get; set; }
        [HorizontalGroup("Row")] public int C { get; set; }
        [HorizontalGroup("Row", Gap = 12f, Title = "Late")] public int D { get; set; }
    }

    sealed class FractionGap
    {
        [HorizontalGroup("Row", 0.3f, Gap = 0.1f)] public int A { get; set; }
        [HorizontalGroup("Row", 0.3f)] public int B { get; set; }
    }

    sealed class HiddenCell
    {
        [Hide] public bool Off => false;

        [HorizontalGroup("Row"), ShowIf(nameof(Off))] public int A { get; set; }
        [HorizontalGroup("Row")] public int B { get; set; }
    }

    sealed class Gated
    {
        [Hide] public bool Show { get; set; }
        [BoxGroup("Gate", VisibleIf = nameof(Show))] public int Value { get; set; }
    }

    sealed class BadGate
    {
        [BoxGroup("Gate", VisibleIf = "$Missing")] public int Value { get; set; }
    }

    sealed class EmptyGroups
    {
        [Hide] public bool Off => false;

        [BoxGroup("Hides"), ShowIf(nameof(Off))] public int A { get; set; }
        [BoxGroup("Stays", HideWhenChildrenAreInvisible = false), ShowIf(nameof(Off))] public int B { get; set; }
    }

    sealed class Titled
    {
        [TitleGroup("Title", "Sub", TitleAlignments.Centered, false, false, true)] public int A { get; set; }
    }

    sealed class DynamicTitled
    {
        public string Caption => "Live";
        public string Detail => "Detail";

        [TitleGroup("$Caption", "$Detail", indent: true)] public int A { get; set; }
    }
}
