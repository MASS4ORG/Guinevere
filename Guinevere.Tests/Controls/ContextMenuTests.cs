using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Controls;

/// <summary>Context menus share cascade navigation and retain their opening position.</summary>
public class ContextMenuTests
{
    /// <summary>Checks context anchoring, submenu travel and action dismissal.</summary>
    [Fact]
    public void DefaultAnchorStaysAtTheOpeningPointerAndNestedActionsCloseTheMenu()
    {
        using var h = new FrameHarness(width: 700);
        var open = true;
        var runs = 0;
        void Draw(Gui gui) => gui.ContextMenu(ref open, menu => menu
            .Item("Off", () => runs += 10, enabled: false)
            .Separator()
            .Submenu("More", sub => sub.Item("Run", () => runs++)));
        h.Input.MoveTo(new Vector2(30, 40));
        h.Frame(Draw);
        var root = h.Gui.RootNode!.Children[0];
        Assert.Equal(new Vector2(30, 40), root.Rect.Position);
        h.Click(Draw, root.Children[0].Center);
        Assert.Equal(0, runs);
        h.Input.MoveTo(root.Children[2].Center);
        h.Frame(Draw);
        var child = h.Gui.RootNode!.Children[1];
        Assert.Equal(new Vector2(30, 40), h.Gui.RootNode.Children[0].Rect.Position);
        h.Input.MoveTo(root.Children[1].Center);
        h.Frame(Draw);
        Assert.Equal(2, h.Gui.RootNode.Children.Count);
        h.Click(Draw, child.Children[0].Center);
        Assert.Equal(1, runs);
        Assert.False(open);
        h.Frame(Draw);
        Assert.Empty(h.Gui.RootNode.Children);
    }

    /// <summary>A menu that does not fit below its anchor ends at it, so no item is under the pointer.</summary>
    [Fact]
    public void AMenuAtTheBottomOpensUpwards()
    {
        using var h = new FrameHarness(width: 700, height: 200);
        var open = true;
        var anchor = new Vector2(30, 190);
        void Draw(Gui gui) => gui.ContextMenu(ref open, static menu => menu.Item("One", static () => { })
            .Item("Two", static () => { }), anchor);
        h.Frame(Draw);
        var root = h.Gui.RootNode!.Children[0];
        Assert.Equal(anchor.Y, root.Rect.Y + root.Rect.H, 0.01f);
    }

    /// <summary>An item's tooltip shows beside the menu once the pointer rests on it, and on the left at the edge.</summary>
    /// <param name="x">Where the menu opens.</param>
    /// <param name="right">Whether the tooltip has room on the right.</param>
    [Theory]
    [InlineData(30f, true)]
    [InlineData(560f, false)]
    public void AnItemTellsMoreBesideTheMenu(float x, bool right)
    {
        using var h = new FrameHarness(width: 700);
        var open = true;
        void Draw(Gui gui) => gui.ContextMenu(ref open, static menu => menu
            .Item("Plan", static () => { }, tooltip: "Changes nothing").Item("Ask", static () => { }),
            new Vector2(x, 40), id: "m");
        LayoutNode Tip() =>
            h.Gui.RootNode!.Children[0].Children[0].Children.Single(n => n.Id.EndsWith("/tip", StringComparison.Ordinal));
        h.Frame(Draw);
        h.Input.MoveTo(h.Gui.RootNode!.Children[0].Children[0].Center);
        for (var i = 0; i < 60; i++)
        {
            h.Frame(Draw);
        }

        var menu = h.Gui.RootNode!.Children[0].Rect;
        var tip = Tip().Rect;
        Assert.True(tip.W > 0f);
        Assert.Equal(right, tip.X >= menu.X + menu.W);
        Assert.Equal(!right, tip.X + tip.W <= menu.X);
    }
}
