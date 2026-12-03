namespace Guinevere.Tests.Controls.Behavior;

/// <summary>Covers the headless menu tree driver over a plain item model, with no Excalibur control.</summary>
public class MenuBehaviorTests
{
    sealed record Item(string Key, bool IsEnabled = true, bool IsSeparator = false,
        IReadOnlyList<IMenuItem>? Children = null) : IMenuItem;

    static readonly Item A = new("A");
    static readonly Item C = new("C", Children: [new Item("X"), new Item("Y")]);
    static readonly IReadOnlyList<IMenuItem> Root =
        [A, new Item("-", IsSeparator: true), new Item("B", IsEnabled: false), C, new Item("D")];

    static readonly Item P = new("P", Children: [new Item("c")]);
    static readonly IReadOnlyList<IMenuItem> HoverMenu = [P, new Item("Q", Children: [new Item("d")]), new Item("R")];
    static readonly Rect HoverPanel = new(0, 0, 100, 90);

    static IMenuItem? Press(BehaviorHarness h, MenuBehavior menu, params KeyboardKey[] keys)
    {
        IMenuItem? result = null;
        h.Keys.Clear();
        h.Keys.UnionWith(keys);
        h.Frame(BehaviorHarness.RenderPass(g => result = menu.HandleKeyboard(g, Root)));
        h.Keys.Clear();
        return result;
    }

    static int Resolve(BehaviorHarness h, MenuBehavior menu, int hovered, float seconds = 0.016f)
    {
        var result = -2;
        h.Frame(BehaviorHarness.BuildPass(g =>
        {
            menu.BeginPopupFrame(g, "menu", isOpen: true);
            result = menu.ResolveBranch(g, "menu", HoverMenu, HoverPanel, hovered, 0);
            menu.AddSubmenuRect(HoverPanel);
        }), seconds);
        return result;
    }

    static void Snapshot(BehaviorHarness h, MenuBehavior menu) =>
        h.Frame(BehaviorHarness.BuildPass(g => menu.BeginFrame(g, "bar")));

    [Fact]
    public void NextSelectableIndexSkipsSeparatorsAndDisabledRowsAndWraps()
    {
        Assert.Equal(0, MenuBehavior.NextSelectableIndex(Root, -1, 1));
        Assert.Equal(3, MenuBehavior.NextSelectableIndex(Root, 0, 1));
        Assert.Equal(0, MenuBehavior.NextSelectableIndex(Root, 4, 1));
        Assert.Equal(4, MenuBehavior.NextSelectableIndex(Root, 0, -1));
        Assert.Equal(-1, MenuBehavior.NextSelectableIndex([new Item("x", IsEnabled: false)], -1, 1));
        Assert.Equal(-1, MenuBehavior.NextSelectableIndex([], -1, 1));
    }

    [Fact]
    public void HoveredRowFindsTheRowUnderThePointer()
    {
        var panel = new Rect(0, 0, 100, 45);
        IReadOnlyList<IMenuItem> items = [A, new Item("-", IsSeparator: true), C];

        Assert.Equal(0, MenuBehavior.HoveredRow(items, panel, new Vector2(5, 5), 18f, 9f));
        Assert.Equal(1, MenuBehavior.HoveredRow(items, panel, new Vector2(5, 20), 18f, 9f));
        Assert.Equal(2, MenuBehavior.HoveredRow(items, panel, new Vector2(5, 30), 18f, 9f));
        Assert.Equal(-1, MenuBehavior.HoveredRow(items, panel, new Vector2(5, 45), 18f, 9f));
        Assert.Equal(-1, MenuBehavior.HoveredRow(items, panel, new Vector2(200, 5), 18f, 9f));
        Assert.Equal(27f, MenuBehavior.RowOffset(items, 2, 18f, 9f), 0.01f);
    }

    [Fact]
    public void ArrowKeysWalkTheSelectableRowsAndEnterAndLeaveSubmenus()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();

        Press(h, menu, KeyboardKey.Down);
        Assert.Equal([0], menu.KeyboardPath);
        Assert.True(menu.KeyboardActive);

        Press(h, menu, KeyboardKey.Down);
        Assert.Equal([3], menu.KeyboardPath);

        Press(h, menu, KeyboardKey.Right);
        Assert.Equal([3, 0], menu.KeyboardPath);

        Press(h, menu, KeyboardKey.Down);
        Assert.Equal([3, 1], menu.KeyboardPath);

        Press(h, menu, KeyboardKey.Left);
        Assert.Equal([3], menu.KeyboardPath);

        Press(h, menu, KeyboardKey.Up);
        Assert.Equal([0], menu.KeyboardPath);
    }

    [Fact]
    public void ArrowKeysThatDoNothingLeaveThePathAlone()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();
        Press(h, menu, KeyboardKey.Down);

        Assert.Null(Press(h, menu, KeyboardKey.Left));
        Assert.Null(Press(h, menu, KeyboardKey.Right));
        Assert.Null(Press(h, menu));

        Assert.Equal([0], menu.KeyboardPath);
    }

    [Fact]
    public void AcceptReturnsALeafRowAndCompleteClosesTheMenus()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior { OpenIndex = 0 };
        Press(h, menu, KeyboardKey.Down);

        var activated = Press(h, menu, KeyboardKey.Enter);
        menu.Complete();

        Assert.Same(A, activated);
        Assert.True(menu.Activated);
        Assert.Equal(-1, menu.OpenIndex);
        Assert.Empty(menu.KeyboardPath);
    }

    [Fact]
    public void AcceptOnASubmenuRowOpensItWithoutActivating()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();
        Press(h, menu, KeyboardKey.Down);
        Press(h, menu, KeyboardKey.Down);

        Assert.Null(Press(h, menu, KeyboardKey.Enter));

        Assert.Equal([3, 0], menu.KeyboardPath);
    }

    [Fact]
    public void CancelClosesEverything()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior { OpenIndex = 2, Expanded = true };
        Press(h, menu, KeyboardKey.Down);

        Press(h, menu, KeyboardKey.Escape);

        Assert.Equal(-1, menu.OpenIndex);
        Assert.False(menu.KeyboardActive);
        Assert.False(menu.Expanded);
        Assert.Empty(menu.KeyboardPath);
    }

    [Fact]
    public void AKeyboardPathThatNoLongerMatchesTheTreeIsTrimmed()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();
        Assert.False(menu.Activate(C, 0, 3));
        IReadOnlyList<IMenuItem> other = [A];

        h.Frame(BehaviorHarness.RenderPass(g => menu.HandleKeyboard(g, other)));

        Assert.Empty(menu.KeyboardPath);
    }

    [Fact]
    public void ActivateIgnoresDisabledAndSeparatorRowsAndTreatsEmptySubmenusAsLeaves()
    {
        var menu = new MenuBehavior();

        Assert.False(menu.Activate(new Item("x", IsEnabled: false), 0, 0));
        Assert.False(menu.Activate(new Item("-", IsSeparator: true), 0, 0));
        Assert.True(menu.Activate(new Item("e", Children: []), 0, 0));
        Assert.True(menu.Activate(A, 0, 0));
        Assert.Empty(menu.KeyboardPath);
    }

    [Fact]
    public void HoveringAnotherRowKeepsTheOpenSubmenuUntilTheSwitchDelayPasses()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();

        Assert.Equal(0, Resolve(h, menu, hovered: 0));
        Assert.Equal(0, Resolve(h, menu, hovered: 1));
        Assert.InRange(h.Gui.FrameWaitSeconds, 0.01, MenuBehavior.DefaultSwitchDelay);

        Assert.Equal(1, Resolve(h, menu, hovered: 1, seconds: 0.5f));
    }

    [Fact]
    public void APressSwitchesTheSubmenuAtOnce()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();
        Resolve(h, menu, hovered: 0);
        h.Pressed.Add(MouseButton.Left);

        Assert.Equal(1, Resolve(h, menu, hovered: 1));
    }

    [Fact]
    public void HoveringARowWithoutASubmenuClosesTheOpenOneAfterTheDelay()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior(switchDelay: 0.1f);
        Resolve(h, menu, hovered: 0);

        Assert.Equal(-1, Resolve(h, menu, hovered: 2, seconds: 0.5f));
    }

    [Fact]
    public void ThePointerInsideTheChildPanelKeepsTheSubmenuOpen()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();
        h.Frame(BehaviorHarness.BuildPass(g =>
        {
            menu.BeginPopupFrame(g, "menu", isOpen: true);
            menu.ResolveBranch(g, "menu", HoverMenu, HoverPanel, 0, 0);
            menu.ResolveBranch(g, "menu/P", P.Children!, new Rect(100, 0, 100, 30), -1, 1);
        }));
        h.Mouse = new Vector2(110, 10);

        Assert.Equal(0, Resolve(h, menu, hovered: 1, seconds: 1f));
    }

    [Fact]
    public void TheKeyboardPathDrivesTheOpenSubmenuUntilThePointerMoves()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();
        Resolve(h, menu, hovered: -1);
        menu.Activate(P, 0, 0);

        Assert.Equal(0, Resolve(h, menu, hovered: 1));
        Assert.True(menu.FrameKeyboardActive);
        Assert.True(menu.IsKeyboardTarget(1, 0));
        Assert.True(menu.IsRowSelected(0, 0));
        Assert.False(menu.IsRowSelected(0, 1));

        h.Mouse = new Vector2(20, 20);
        Resolve(h, menu, hovered: -1);

        Assert.False(menu.KeyboardActive);
        Assert.False(menu.FrameKeyboardActive);
    }

    [Fact]
    public void AMenuOpenedByKeyboardSelectsItsFirstSelectableRow()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();

        menu.OpenTitle(0, viaKeyboard: true);

        Assert.True(menu.KeyboardActive);
        Assert.Null(Press(h, menu));
        Assert.Equal([0], menu.KeyboardPath);
        Assert.True(menu.IsKeyboardTarget(0, 0));

        Press(h, menu, KeyboardKey.Down);
        Assert.Equal([3], menu.KeyboardPath);
    }

    [Fact]
    public void AKeyboardOpenOverARowSetWithNothingSelectableSelectsNothing()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();
        menu.OpenTitle(0, viaKeyboard: true);
        IReadOnlyList<IMenuItem> disabled = [new Item("x", IsEnabled: false)];

        h.Frame(BehaviorHarness.RenderPass(g => Assert.Null(menu.HandleKeyboard(g, disabled))));

        Assert.Equal([-1], menu.KeyboardPath);
    }

    [Fact]
    public void APointerOpenedMenuSelectsNoRow()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();

        menu.OpenTitle(0);

        Assert.False(menu.KeyboardActive);
        Press(h, menu);
        Assert.Empty(menu.KeyboardPath);
        Assert.False(menu.KeyboardActive);
    }

    [Fact]
    public void ActivatingATitleByKeyboardOpensItWithTheFirstRowSelectedButHoverDoesNot()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();

        menu.UpdateTitle(0, hovered: false, activated: true, viaKeyboard: true);
        Press(h, menu);
        Assert.Equal([0], menu.KeyboardPath);

        Snapshot(h, menu);
        menu.UpdateTitle(1, hovered: true, activated: false, viaKeyboard: true);
        Press(h, menu);

        Assert.Equal(1, menu.OpenIndex);
        Assert.Empty(menu.KeyboardPath);
        Assert.False(menu.KeyboardActive);
    }

    [Fact]
    public void APopupOpenedByKeyboardSelectsItsFirstRowOnlyWhenItOpens()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();
        void Begin(bool isOpen, bool viaKeyboard) =>
            h.Frame(BehaviorHarness.BuildPass(g => menu.BeginPopupFrame(g, "popup", isOpen, viaKeyboard)));

        Begin(isOpen: false, viaKeyboard: true);
        Press(h, menu);
        Assert.Empty(menu.KeyboardPath);

        Begin(isOpen: true, viaKeyboard: true);
        Press(h, menu);
        Assert.Equal([0], menu.KeyboardPath);
        Press(h, menu, KeyboardKey.Down);
        Begin(isOpen: true, viaKeyboard: true);
        Press(h, menu);
        Assert.Equal([3], menu.KeyboardPath);

        Begin(isOpen: false, viaKeyboard: false);
        Begin(isOpen: true, viaKeyboard: false);
        Press(h, menu);
        Assert.Empty(menu.KeyboardPath);
        Assert.False(menu.KeyboardActive);
    }

    [Fact]
    public void PointerMotionDropsKeyboardModeOnlyOverAMenuPanelOrTitle()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();
        menu.SyncTitles(1);
        menu.RecordTitle(0, new Rect(200, 0, 50, 20));
        menu.Activate(C, 0, 3);
        Assert.True(menu.KeyboardActive);
        Resolve(h, menu, hovered: -1);

        h.Mouse = new Vector2(350, 250);
        Resolve(h, menu, hovered: -1);
        Assert.True(menu.KeyboardActive);

        h.Mouse = new Vector2(210, 10);
        Resolve(h, menu, hovered: -1);
        Assert.False(menu.KeyboardActive);

        menu.Activate(C, 0, 3);
        h.Mouse = new Vector2(20, 20);
        Resolve(h, menu, hovered: -1);
        Assert.False(menu.KeyboardActive);
    }

    [Fact]
    public void ActivatingATitleTogglesItsMenuAndHoveringSwitchesWhileOneIsOpen()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();

        menu.UpdateTitle(0, hovered: false, activated: true);
        Assert.Equal(0, menu.OpenIndex);

        Snapshot(h, menu);
        Assert.Equal(0, menu.FrameOpenIndex);
        menu.UpdateTitle(1, hovered: true, activated: false);
        Assert.Equal(1, menu.OpenIndex);
        menu.UpdateTitle(0, hovered: true, activated: false);
        Assert.Equal(1, menu.OpenIndex);

        menu.UpdateTitle(0, hovered: false, activated: true);
        Assert.Equal(-1, menu.OpenIndex);
    }

    [Fact]
    public void HoveringATitleOpensNothingWhileTheBarIsClosed()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();
        Snapshot(h, menu);

        menu.UpdateTitle(1, hovered: true, activated: false);

        Assert.Equal(-1, menu.OpenIndex);
    }

    [Fact]
    public void DropdownAnchorPrefersTheTitleThenTheBarThenNothing()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();
        menu.SyncTitles(2);
        menu.RecordTitle(0, new Rect(5, 0, 40, 20));
        menu.BarRect = new Rect(0, 0, 300, 20);
        menu.OpenTitle(0);
        Snapshot(h, menu);
        Assert.Equal(40f, ControlsExtensions.DropdownAnchor(menu)!.Value.W, 0.01f);

        menu.OpenTitle(1);
        Snapshot(h, menu);
        Assert.Equal(300f, ControlsExtensions.DropdownAnchor(menu)!.Value.W, 0.01f);

        menu.BarRect = new Rect();
        Snapshot(h, menu);
        Assert.Null(ControlsExtensions.DropdownAnchor(menu));

        menu.OpenTitle(7);
        Snapshot(h, menu);
        Assert.Null(ControlsExtensions.DropdownAnchor(menu));
    }

    [Fact]
    public void FrameKeyboardPathSnapshotsTheKeyboardPath()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();
        Assert.False(menu.Activate(C, 0, 3));

        Assert.Empty(menu.FrameKeyboardPath);
        Snapshot(h, menu);

        Assert.Equal([3, 0], menu.FrameKeyboardPath);
    }

    [Fact]
    public void TitleAndBarRectsAreSnapshottedPerFrame()
    {
        var h = new BehaviorHarness();
        var menu = new MenuBehavior();
        menu.SyncTitles(2);
        menu.RecordTitle(1, new Rect(5, 0, 40, 20));
        menu.BarRect = new Rect(0, 0, 300, 20);

        Snapshot(h, menu);

        Assert.Equal(40f, menu.FrameTitleRect(1)!.Value.W, 0.01f);
        Assert.Null(menu.FrameTitleRect(5));
        Assert.Null(menu.FrameTitleRect(-1));
        Assert.Equal(300f, menu.FrameBarRect.W, 0.01f);

        menu.SyncTitles(2);
        menu.SyncTitles(3);
        Snapshot(h, menu);
        Assert.Equal(0f, menu.FrameTitleRect(1)!.Value.W, 0.01f);
    }

    [Fact]
    public void APopupMenuClosesOnAPressOutsideItsPanelsOnly()
    {
        var h = new BehaviorHarness { Mouse = new Vector2(300, 250) };
        var menu = new MenuBehavior { OpenIndex = 0 };
        menu.AddSubmenuRect(new Rect(0, 0, 100, 100));

        h.Frame(BehaviorHarness.RenderPass(g => Assert.False(menu.DismissOutside(g, rightClick: false))));
        h.Pressed.Add(MouseButton.Right);
        h.Frame(BehaviorHarness.RenderPass(g => Assert.False(menu.DismissOutside(g, rightClick: false))));
        Assert.Equal(0, menu.OpenIndex);

        h.Frame(BehaviorHarness.RenderPass(g => Assert.True(menu.DismissOutside(g, rightClick: true))));
        Assert.Equal(-1, menu.OpenIndex);
    }

    [Fact]
    public void APressInsideAPanelKeepsAPopupMenuOpen()
    {
        var h = new BehaviorHarness { Mouse = new Vector2(50, 50) };
        h.Pressed.Add(MouseButton.Left);
        var menu = new MenuBehavior { OpenIndex = 0 };
        menu.AddSubmenuRect(new Rect(0, 0, 100, 100));

        h.Frame(BehaviorHarness.RenderPass(g => Assert.False(menu.DismissOutside(g, rightClick: false))));

        Assert.Equal(0, menu.OpenIndex);
    }

    [Theory]
    [InlineData(300, 250, true)]
    [InlineData(10, 10, false)]
    [InlineData(30, 60, false)]
    public void TheBarClosesOnlyOnAPressOutsideItsTitlesAndPanels(float x, float y, bool closes)
    {
        var h = new BehaviorHarness { Mouse = new Vector2(x, y) };
        h.Pressed.Add(MouseButton.Left);
        var menu = new MenuBehavior();
        menu.OpenTitle(0);
        var dismissed = false;

        h.Frame(g =>
        {
            if (g.Pass == Pass.Pass1Build)
            {
                menu.BeginFrame(g, "bar");
                menu.SyncTitles(1);
                menu.AddSubmenuRect(new Rect(0, 20, 100, 90));
                Assert.False(menu.DismissBarOutside(g));
            }
            else
            {
                menu.RecordTitle(0, new Rect(0, 0, 50, 20));
                dismissed = menu.DismissBarOutside(g);
            }
        });

        Assert.Equal(closes, dismissed);
        Assert.Equal(closes ? -1 : 0, menu.OpenIndex);
    }

    [Fact]
    public void ABarWithNoOpenMenuNeverDismisses()
    {
        var h = new BehaviorHarness { Mouse = new Vector2(300, 250) };
        h.Pressed.Add(MouseButton.Left);
        var menu = new MenuBehavior();
        var dismissed = true;

        h.Frame(g =>
        {
            if (g.Pass == Pass.Pass1Build)
            {
                menu.BeginFrame(g, "bar");
            }
            else
            {
                dismissed = menu.DismissBarOutside(g);
            }
        });

        Assert.False(dismissed);
    }
}
