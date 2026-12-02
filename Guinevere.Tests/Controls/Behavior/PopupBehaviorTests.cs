namespace Guinevere.Tests.Controls.Behavior;

/// <summary>Covers the popup open and dismiss rules without any Excalibur control.</summary>
public class PopupBehaviorTests
{
    static readonly Rect Area = new(10, 10, 100, 100);

    [Fact]
    public void SyncOpensAndClosesFollowingTheCallersFlag()
    {
        var popup = new PopupBehavior();

        popup.Sync(true, new Vector2(5, 6));
        Assert.True(popup.IsOpen);
        Assert.True(popup.JustOpened);
        Assert.Equal(5f, popup.Position.X, 0.01f);

        popup.Sync(false, new Vector2(50, 60));
        Assert.False(popup.IsOpen);
        Assert.False(popup.JustOpened);
        Assert.Equal(5f, popup.Position.X, 0.01f);
    }

    [Fact]
    public void ConsumeJustOpenedClearsTheGuard()
    {
        var popup = new PopupBehavior();
        popup.Sync(true);

        popup.ConsumeJustOpened();

        Assert.False(popup.JustOpened);
    }

    [Fact]
    public void TheOpeningPressDoesNotDismissButTheNextOutsidePressDoes()
    {
        var h = new BehaviorHarness { Mouse = new Vector2(300, 250) };
        h.Pressed.Add(MouseButton.Left);
        var popup = new PopupBehavior();
        popup.Sync(true);

        h.Frame(BehaviorHarness.RenderPass(g => popup.DismissOutside(g, Area)));
        Assert.True(popup.IsOpen);

        h.Frame(BehaviorHarness.RenderPass(g => popup.DismissOutside(g, Area)));
        Assert.False(popup.IsOpen);
    }

    [Fact]
    public void APressInsideLeavesThePopupOpen()
    {
        var h = new BehaviorHarness { Mouse = new Vector2(50, 50) };
        h.Pressed.Add(MouseButton.Left);
        var popup = new PopupBehavior();
        popup.Sync(true);
        popup.ConsumeJustOpened();

        h.Frame(BehaviorHarness.RenderPass(g => popup.DismissOutside(g, Area)));

        Assert.True(popup.IsOpen);
    }

    [Fact]
    public void OutsidePressesAreIgnoredWhenDismissalIsOff()
    {
        var h = new BehaviorHarness { Mouse = new Vector2(300, 250) };
        h.Pressed.Add(MouseButton.Left);
        var popup = new PopupBehavior { CloseOnOutsidePress = false };
        popup.Sync(true);
        popup.ConsumeJustOpened();

        h.Frame(BehaviorHarness.RenderPass(g => popup.DismissOutside(g, Area)));

        Assert.True(popup.IsOpen);
    }

    [Fact]
    public void WithoutAPressNothingDismisses()
    {
        var h = new BehaviorHarness { Mouse = new Vector2(300, 250) };
        var popup = new PopupBehavior();
        popup.Sync(true);
        popup.ConsumeJustOpened();

        h.Frame(BehaviorHarness.RenderPass(g => popup.DismissOutside(g, Area)));

        Assert.True(popup.IsOpen);
    }

    [Fact]
    public void CancelClosesTheOpenPopup()
    {
        var h = new BehaviorHarness();
        h.Keys.Add(KeyboardKey.Escape);
        var popup = new PopupBehavior();
        popup.Sync(true);

        h.Frame(BehaviorHarness.RenderPass(g => popup.HandleCancel(g)));

        Assert.False(popup.IsOpen);
    }

    [Fact]
    public void CancelIsIgnoredWhenTurnedOff()
    {
        var h = new BehaviorHarness();
        h.Keys.Add(KeyboardKey.Escape);
        var popup = new PopupBehavior { CloseOnCancel = false };
        popup.Sync(true);

        h.Frame(BehaviorHarness.RenderPass(g => popup.HandleCancel(g)));

        Assert.True(popup.IsOpen);
    }

    [Fact]
    public void CancelDoesNothingOnTheBuildPass()
    {
        var h = new BehaviorHarness();
        h.Keys.Add(KeyboardKey.Escape);
        var popup = new PopupBehavior();
        popup.Sync(true);

        h.Frame(BehaviorHarness.BuildPass(g => popup.HandleCancel(g)));

        Assert.True(popup.IsOpen);
    }

    [Fact]
    public void RecordSizeReportsChangesBeyondTheTolerance()
    {
        var popup = new PopupBehavior();

        Assert.False(popup.HasSize);
        Assert.True(popup.RecordSize(new Vector2(100, 50), 0.5f));
        Assert.True(popup.HasSize);
        Assert.False(popup.RecordSize(new Vector2(100.2f, 50), 0.5f));
        Assert.True(popup.RecordSize(new Vector2(120, 50), 0.5f));
        Assert.Equal(120f, popup.Size.X, 0.01f);
    }

    [Fact]
    public void CenteredPositionUsesTheFallbackUntilASizeIsKnown()
    {
        var popup = new PopupBehavior();
        var bounds = new Rect(0, 0, 400, 300);

        Assert.Equal(150f, popup.CenteredPosition(bounds, new Vector2(100, 0)).X, 0.01f);

        popup.RecordSize(new Vector2(200, 100));
        var position = popup.CenteredPosition(bounds, new Vector2(100, 0));
        Assert.Equal(100f, position.X, 0.01f);
        Assert.Equal(100f, position.Y, 0.01f);
    }

    [Fact]
    public void CloseClosesThePopup()
    {
        var popup = new PopupBehavior();
        popup.Sync(true);

        popup.Close();

        Assert.False(popup.IsOpen);
    }

    [Fact]
    public void NodeDismissalRespectsChildOverlays()
    {
        var h = new BehaviorHarness { Mouse = new Vector2(210, 210) };
        h.Pressed.Add(MouseButton.Left);

        Assert.True(DismissesOverNode(h, includeChildOverlays: false));
        Assert.False(DismissesOverNode(h, includeChildOverlays: true));
    }

    static bool DismissesOverNode(BehaviorHarness h, bool includeChildOverlays)
    {
        var popup = new PopupBehavior();
        popup.Sync(true);
        popup.ConsumeJustOpened();
        h.Frame(g =>
        {
            using (g.Node().Width(100).Height(100).AbsoluteScreen(10, 10).Enter())
            {
                using (g.Node().Width(50).Height(50).AbsoluteScreen(200, 200).BlockInput().Enter())
                {
                }

                if (g.Pass == Pass.Pass2Render)
                {
                    popup.DismissOutside(g, g.CurrentNode, includeChildOverlays);
                }
            }
        });

        return !popup.IsOpen;
    }
}
