using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>Group <c>Order</c> among sibling groups, ungrouped members and actions, nested groups, and the SetOrder
/// placement that groups without an order keep.</summary>
public class GroupOrderTests
{
    [Fact]
    public void GroupOrderSortsSiblingGroupsAndUngroupedMembers()
    {
        var layout = FormBuilder.Build(new Siblings()).Sections[0].Layout;

        Assert.Equal(["Early", "Plain", "Ranked", "Late"], Labels(layout));
    }

    [Fact]
    public void GroupWithoutOrderKeepsTheFirstMemberPlaceAmongSetOrderedMembers()
    {
        var layout = FormBuilder.Build(new AnchoredGroup()).Sections[0].Layout;

        Assert.Equal(["Plain", "Single", "Anchored"], Labels(layout));
    }

    [Fact]
    public void GroupOrderPlacesUngroupedActionsAmongSiblings()
    {
        var layout = FormBuilder.Build(new WithAction()).Sections[0].Layout;

        Assert.Equal(["Early", "Plain", "Run", "Late"], Labels(layout));
    }

    [Fact]
    public void NestedGroupsSortWithinTheirParent()
    {
        var outer = Assert.Single(FormBuilder.Build(new Nested()).Sections[0].Layout).Group!;

        Assert.Equal(["Second", "Gamma", "First"],
            outer.Items.Select(static item => item.Group?.Name ?? item.Field!.Name));
    }

    [Fact]
    public void OrderIsUnsetUnlessDeclared()
    {
        Assert.True(float.IsNaN(new BoxGroupAttribute("Name").Order));
        Assert.Equal(7f, new BoxGroupAttribute("Name") { Order = 7f }.Order);
    }

    [Fact]
    public void OrderedGroupRendersAboveAGroupAfterIt()
    {
        var model = FormBuilder.Build(new Siblings());
        var layout = model.Sections[0].Layout;
        using var harness = new FrameHarness(800, 1200);
        harness.Frame(gui => gui.Form(model, "order", new FormRenderContext()));

        var early = Find(harness.Gui, $"order/s0/group{IndexOf(layout, "Early")}/group")!.Rect;
        var late = Find(harness.Gui, $"order/s0/group{IndexOf(layout, "Late")}/group")!.Rect;

        Assert.True(early.Y < late.Y);
    }

    static IReadOnlyList<string> Labels(IReadOnlyList<FormLayoutItem> layout) =>
        [.. layout.Select(static item => item.Group?.Name ?? item.Button?.Label ?? item.Field!.Name)];

    static int IndexOf(IReadOnlyList<FormLayoutItem> layout, string name) =>
        layout.Single(item => item.Group?.Name == name).Group!.FirstFieldIndex;

    static LayoutNode? Find(Gui gui, string id) => Walk(gui.RootNode!).FirstOrDefault(node => node.Id == id);

    static IEnumerable<LayoutNode> Walk(LayoutNode node) => node.Children.SelectMany(Walk).Prepend(node);

    sealed class Siblings
    {
        [BoxGroup("Late", Order = 10)] public int LateMember { get; set; }
        public int Plain { get; set; }
        [BoxGroup("Early", Order = -1)] public int EarlyMember { get; set; }
        [SetOrder(5)] public int Ranked { get; set; }
    }

    sealed class AnchoredGroup
    {
        [SetOrder(5), BoxGroup("Anchored")] public int InGroup { get; set; }
        public int Plain { get; set; }
        [SetOrder(3)] public int Single { get; set; }
    }

    sealed class WithAction
    {
        [BoxGroup("Early", Order = -1)] public int EarlyMember { get; set; }
        [BoxGroup("Late", Order = 5)] public int LateMember { get; set; }
        public int Plain { get; set; }

        [Button]
        public void Run()
        {
        }
    }

    sealed class Nested
    {
        [BoxGroup("Outer"), BoxGroup("Outer/Second", Order = -1)] public int Alpha { get; set; }
        [BoxGroup("Outer")] public int Gamma { get; set; }
        [BoxGroup("Outer"), BoxGroup("Outer/First", Order = 4)] public int Beta { get; set; }
    }
}
