namespace Guinevere.Tests;

/// <summary>Checks whether a scroll container reports scrolling on each axis.</summary>
public class GuiScrollQueryTests : LayoutNodeTestBase
{
    /// <summary>A node that has never been a scroll container cannot scroll on either axis.</summary>
    [Fact]
    public void CanScrollIsFalseWithoutScrollState()
    {
        var gui = CreateTestGui();
        Assert.False(gui.CanScroll("missing", Axis.Horizontal));
        Assert.False(gui.CanScroll("missing", Axis.Vertical));
    }

    /// <summary>A container whose content fits on an axis reports no scrolling there.</summary>
    [Fact]
    public void CanScrollIsFalseWhenContentFitsTheViewport()
    {
        var gui = CreateTestGui();
        gui.GetOrCreateScrollState("panel");
        Assert.False(gui.CanScroll("panel", Axis.Horizontal));
        Assert.False(gui.CanScroll("panel", Axis.Vertical));
    }
}
