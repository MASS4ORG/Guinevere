namespace Guinevere.Tests;

/// <summary>Checks a layout node's path and child removal.</summary>
public class LayoutNodeTraversalTests : LayoutNodeTestBase
{
    /// <summary>The path joins every ancestor's id from the root down to the node.</summary>
    [Fact]
    public void GetPathJoinsIdsFromRootToNode()
    {
        var gui = CreateTestGui();
        var root = new LayoutNode("app", gui, null);
        var panel = new LayoutNode("panel", gui, root);
        root.AddChild(panel);
        var button = new LayoutNode("button", gui, panel);
        panel.AddChild(button);

        Assert.Equal(root.Id, root.GetPath());
        Assert.Equal($"{root.Id}/{panel.Id}/{button.Id}", button.GetPath());
    }

    /// <summary>A child that is not present cannot be removed, and removing one drops it from its parent.</summary>
    [Fact]
    public void RemoveChildReportsWhetherTheChildWasPresent()
    {
        var gui = CreateTestGui();
        var root = new LayoutNode("app", gui, null);
        var child = new LayoutNode("panel", gui, root);
        var stranger = new LayoutNode("other", gui, null);
        root.AddChild(child);

        Assert.False(root.RemoveChild(stranger));
        Assert.True(root.RemoveChild(child));
        Assert.DoesNotContain(child, root.ChildNodes);
        Assert.False(root.RemoveChild(child));
    }

    /// <summary>Removing an absolutely positioned child releases the count the parent kept for it.</summary>
    [Fact]
    public void RemoveChildReleasesAbsoluteChildCount()
    {
        var gui = CreateTestGui();
        var root = new LayoutNode("app", gui, null);
        var overlay = new LayoutNode("overlay", gui, root);
        overlay.Style.IsAbsolute = true;
        root.AddChild(overlay);
        Assert.Equal(1, GetPrivateField<int>(root, "_absoluteChildCount"));

        Assert.True(root.RemoveChild(overlay));
        Assert.Equal(0, GetPrivateField<int>(root, "_absoluteChildCount"));
    }
}
