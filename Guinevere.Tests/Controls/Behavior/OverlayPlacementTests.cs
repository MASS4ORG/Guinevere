namespace Guinevere.Tests.Controls.Behavior;

/// <summary>Covers the placement math shared by popups, dialogs and menus.</summary>
public class OverlayPlacementTests
{
    static readonly Rect Bounds = new(0, 0, 400, 300);

    [Fact]
    public void CenterPutsTheOverlayInTheMiddleOfTheBounds()
    {
        var position = OverlayPlacement.Center(new Rect(100, 50, 400, 300), new Vector2(100, 40));

        Assert.Equal(250f, position.X, 0.01f);
        Assert.Equal(180f, position.Y, 0.01f);
    }

    [Fact]
    public void ClampKeepsAnOverlayInsideTheBoundsWithAnInset()
    {
        var position = OverlayPlacement.Clamp(Bounds, new Vector2(390, 290), new Vector2(100, 50));

        Assert.Equal(400 - OverlayPlacement.EdgeInset - 100, position.X, 0.01f);
        Assert.Equal(300 - OverlayPlacement.EdgeInset - 50, position.Y, 0.01f);
    }

    [Fact]
    public void ClampLeavesAFittingPositionAlone()
    {
        var position = OverlayPlacement.Clamp(Bounds, new Vector2(20, 30), new Vector2(100, 50));

        Assert.Equal(20f, position.X, 0.01f);
        Assert.Equal(30f, position.Y, 0.01f);
    }

    [Fact]
    public void AnOverlayLargerThanTheBoundsSticksToTheTopLeftInset()
    {
        var position = OverlayPlacement.Clamp(Bounds, new Vector2(50, 50), new Vector2(500, 400));

        Assert.Equal(OverlayPlacement.EdgeInset, position.X, 0.01f);
        Assert.Equal(OverlayPlacement.EdgeInset, position.Y, 0.01f);
    }

    [Fact]
    public void CenterClampedCentersAnOverlayThatFits()
    {
        var position = OverlayPlacement.CenterClamped(Bounds, new Vector2(100, 100));

        Assert.Equal(150f, position.X, 0.01f);
        Assert.Equal(100f, position.Y, 0.01f);
    }

    [Fact]
    public void AnchoredPlacesTheOverlayBelowTheAnchor()
    {
        var position = OverlayPlacement.Anchored(Bounds, new Rect(40, 20, 80, 20), new Vector2(100, 60), 4f);

        Assert.Equal(40f, position.X, 0.01f);
        Assert.Equal(44f, position.Y, 0.01f);
    }

    [Fact]
    public void AnchoredFlipsAboveWhenItDoesNotFitBelow()
    {
        var position = OverlayPlacement.Anchored(Bounds, new Rect(40, 250, 80, 20), new Vector2(100, 100), 4f);

        Assert.Equal(146f, position.Y, 0.01f);
    }

    [Fact]
    public void AnchoredClampsWhenItFitsNeitherBelowNorAbove()
    {
        var position = OverlayPlacement.Anchored(Bounds, new Rect(350, 140, 80, 20), new Vector2(200, 290));

        Assert.Equal(300 - OverlayPlacement.EdgeInset - 290, position.Y, 0.01f);
        Assert.Equal(400 - OverlayPlacement.EdgeInset - 200, position.X, 0.01f);
    }

    [Fact]
    public void BesidePutsTheSubmenuToTheRightLevelWithItsRow()
    {
        var position = OverlayPlacement.Beside(Bounds, new Rect(10, 20, 100, 90), 18f, 80f);

        Assert.Equal(110f, position.X, 0.01f);
        Assert.Equal(38f, position.Y, 0.01f);
    }

    [Fact]
    public void BesideFlipsLeftWhenTheRightSideOverflows()
    {
        var position = OverlayPlacement.Beside(Bounds, new Rect(300, 20, 90, 90), 0f, 80f);

        Assert.Equal(220f, position.X, 0.01f);
    }

    [Fact]
    public void BesideStaysRightWhenTheLeftSideDoesNotFitEither()
    {
        var position = OverlayPlacement.Beside(new Rect(0, 0, 150, 300), new Rect(10, 20, 100, 90), 0f, 80f);

        Assert.Equal(110f, position.X, 0.01f);
    }
}
