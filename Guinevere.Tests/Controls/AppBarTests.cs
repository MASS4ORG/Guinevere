using System.Runtime.CompilerServices;
using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Controls;

/// <summary>Application chrome, direct composition, movement and runtime decoration changes.</summary>
public class AppBarTests : IDisposable
{
    readonly Bitmap _badge = Bitmap.FromPixels(new SKImageInfo(1, 1), [255, 255, 255, 255]);

    public void Dispose() => _badge.Dispose();

    sealed class Window(FrameHarness harness) : IWindowChromeCapability
    {
        /// <inheritdoc />
        public bool IsMaximized { get; private set; }
        /// <inheritdoc />
        public bool CanMove { get; set; } = true;
        /// <inheritdoc />
        public Vector2 Position { get; set; } = new(100, 100);
        /// <inheritdoc />
        public Vector2 PointerPosition => Position + harness.Input.MousePosition;
        /// <summary>The decoration requests sent to the host.</summary>
        public List<bool> Decorations { get; } = [];
        /// <summary>Counts minimization requests.</summary>
        public int MinimizeCalls { get; private set; }
        /// <summary>Counts close requests.</summary>
        public int CloseRequests { get; private set; }
        /// <summary>Controls the simulated unsaved-work guard.</summary>
        public bool AllowClose { get; set; }
        /// <summary>Reports whether the guard allowed the last close request.</summary>
        public bool Closed { get; private set; }
        /// <summary>Enables the simulated desktop move operation.</summary>
        public bool NativeMoveSupported { get; set; }
        /// <summary>Counts attempts to hand a gesture to the desktop.</summary>
        public int BeginMoveCalls { get; private set; }
        /// <inheritdoc />
        public bool TryBeginMove()
        {
            BeginMoveCalls++;
            return NativeMoveSupported;
        }
        /// <inheritdoc />
        public void DrawWindowTitlebar(bool show) => Decorations.Add(show);
        /// <inheritdoc />
        public void Minimize() => MinimizeCalls++;
        /// <inheritdoc />
        public void Maximize() => IsMaximized = true;
        /// <inheritdoc />
        public void Restore() => IsMaximized = false;
        /// <inheritdoc />
        public void RequestClose()
        {
            CloseRequests++;
            Closed = AllowClose;
        }
    }

    static LayoutNode Bar(FrameHarness h) => h.Gui.RootNode!.Children[0];
    static LayoutNode Content(FrameHarness h) => Bar(h).Children[0];

    static void Draw(Gui gui)
    {
        using (gui.AppBar())
        {
            gui.DrawText("Studio");
        }
    }

    /// <summary>The bar is 36 units high by default.</summary>
    [Fact]
    public void BarDefaultsTo36Units()
    {
        using var h = new FrameHarness();
        h.Frame(Draw);
        h.Frame(Draw);

        Assert.Equal(36f, Bar(h).Rect.H, 1);
    }

    /// <summary>An <c>appbar</c> height from a sheet replaces the default.</summary>
    [Fact]
    public void SheetHeightWinsOverTheDefault()
    {
        using var h = new FrameHarness();
        h.Gui.StyleSheets.Add(StyleSheet.Parse("appbar { height = 48; }"));
        h.Frame(Draw);
        h.Frame(Draw);

        Assert.Equal(48f, Bar(h).Rect.H, 1);
        Assert.Equal(48f, Content(h).Rect.H, 1);
    }

    /// <summary>Hands each background press to the desktop once and leaves subsequent movement to the OS.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeMoveOwnsTheGestureIncludingMaximizedWindows(bool maximized)
    {
        using var h = new FrameHarness();
        var window = new Window(h) { NativeMoveSupported = true };
        if (maximized)
        {
            window.Maximize();
        }

        h.Gui.Platform.Register<IWindowChromeCapability>(window);
        h.Frame(Draw);
        var point = Content(h).Center;
        h.Input.MoveTo(point);
        h.Input.PressButton();
        h.Frame(Draw);
        h.Input.MoveTo(point + new Vector2(40, 20));
        h.Frame(Draw);
        h.Frame(Draw);
        Assert.Equal(1, window.BeginMoveCalls);
        Assert.Equal(new Vector2(100, 100), window.Position);
        h.Input.ReleaseButton();
        h.Frame(Draw, 0.5);
        h.Input.MoveTo(point + new Vector2(40, 0));
        h.Input.PressButton();
        h.Frame(Draw);
        Assert.Equal(2, window.BeginMoveCalls);
    }

    /// <summary>Interactive children never start an OS move gesture.</summary>
    [Fact]
    public void NativeMovementDoesNotStealControlPresses()
    {
        using var h = new FrameHarness();
        var window = new Window(h) { NativeMoveSupported = true };
        h.Gui.Platform.Register<IWindowChromeCapability>(window);
        static void Custom(Gui gui)
        {
            using var bar = gui.AppBar();
            gui.Button("Search").Width(100).Height(36);
        }
        h.Frame(Custom);
        h.Input.MoveTo(Content(h).Children[0].Center);
        h.Input.PressButton();
        h.Frame(Custom);
        h.Input.MoveTo(new Vector2(200, 18));
        h.Frame(Custom);
        Assert.Equal(0, window.BeginMoveCalls);
    }

    /// <summary>Checks window commands and the unsaved-work close guard.</summary>
    [Fact]
    public void ControlsUseTheWindowCapabilityAndCloseRequestsCanBeVetoed()
    {
        using var h = new FrameHarness();
        var window = new Window(h);
        h.Gui.Platform.Register<IWindowChromeCapability>(window);
        h.Frame(Draw);
        Assert.Equal([false], window.Decorations);
        h.Click(Draw, Bar(h).Children[^3].Center);
        Assert.Equal(1, window.MinimizeCalls);
        h.Click(Draw, Bar(h).Children[^2].Center);
        Assert.True(window.IsMaximized);
        h.Frame(Draw);
        h.Click(Draw, Bar(h).Children[^2].Center);
        Assert.False(window.IsMaximized);
        h.Click(Draw, Bar(h).Children[^1].Center);
        Assert.Equal(1, window.CloseRequests);
        Assert.False(window.Closed);
        window.AllowClose = true;
        h.Click(Draw, Bar(h).Children[^1].Center);
        Assert.True(window.Closed);
        Assert.Single(window.Decorations);
    }

    /// <summary>Checks stable desktop coordinates after moving the host changes local pointer coordinates.</summary>
    [Fact]
    public void DragUsesDesktopCoordinatesAndStopsWhenThePointerStops()
    {
        using var h = new FrameHarness();
        var window = new Window(h);
        h.Gui.Platform.Register<IWindowChromeCapability>(window);
        h.Frame(Draw);
        var press = Content(h).Center;
        h.Input.MoveTo(press);
        h.Input.PressButton();
        h.Frame(Draw);
        h.Input.MoveTo(press + new Vector2(40, 20));
        h.Frame(Draw);
        Assert.Equal(new Vector2(140, 120), window.Position);
        h.Input.MoveTo(press);
        h.Frame(Draw);
        h.Frame(Draw);
        Assert.Equal(new Vector2(140, 120), window.Position);
        h.Input.ReleaseButton();
        h.Frame(Draw);
        h.Input.MoveTo(press + new Vector2(30, 10));
        h.Frame(Draw);
        Assert.Equal(new Vector2(140, 120), window.Position);
    }

    /// <summary>Checks double-click maximization and movement while maximized.</summary>
    [Fact]
    public void DoubleClickMaximizesWithoutMovingTheMaximizedWindow()
    {
        using var h = new FrameHarness();
        var window = new Window(h);
        h.Gui.Platform.Register<IWindowChromeCapability>(window);
        h.Frame(Draw);
        var point = Content(h).Center;
        h.Click(Draw, point);
        h.Click(Draw, point);
        Assert.True(window.IsMaximized);
        h.Input.MoveTo(point);
        h.Input.PressButton();
        h.Frame(Draw);
        h.Input.MoveTo(point + new Vector2(20, 10));
        h.Frame(Draw);
        Assert.Equal(new Vector2(100, 100), window.Position);
    }

    /// <summary>Keeps the background draggable when interactive widgets and menus fill the bar.</summary>
    [Fact]
    public void MenuBarAndWidgetsStillLeaveTheBarDraggable()
    {
        using var h = new FrameHarness();
        var window = new Window(h);
        h.Gui.Platform.Register<IWindowChromeCapability>(window);
        var checkbox = false;
        LayoutNode? spacer = null;
        void Gallery(Gui gui)
        {
            using var bar = gui.AppBar();
            gui.MenuBar(menu => menu.Collapsible()
                .Menu("File", file => file.Item("Close", () => { }))
                .Menu("View", view => view.Item("Toggle", () => { })));
            gui.DrawText("Guinevere Excalibur");
            using (gui.Node().ExpandWidth().Enter())
            {
                spacer = gui.CurrentNode;
            }

            gui.DrawText("FPS: 60.0");
            gui.Checkbox(ref checkbox, "Native title bar");
            gui.Button("◐").Width(36).Height(36);
        }
        h.Frame(Gallery);
        Assert.NotNull(spacer);
        h.Input.MoveTo(spacer.Center);
        h.Input.PressButton();
        h.Frame(Gallery);
        h.Input.MoveTo(spacer.Center + new Vector2(40, 20));
        h.Frame(Gallery);
        Assert.Equal(new Vector2(140, 120), window.Position);
    }

    /// <summary>Keeps native decorations when the backend cannot move the window.</summary>
    [Fact]
    public void UnsupportedMovementKeepsTheNativeTitlebar()
    {
        using var h = new FrameHarness();
        var window = new Window(h) { CanMove = false };
        h.Gui.Platform.Register<IWindowChromeCapability>(window);
        h.Frame(Draw);
        Assert.Equal([true], window.Decorations);
        Assert.Equal(4, Bar(h).Children.Count);
        h.Input.MoveTo(Content(h).Center);
        h.Input.PressButton();
        h.Frame(Draw);
        h.Input.MoveTo(Content(h).Center + new Vector2(40, 10));
        h.Frame(Draw);
        Assert.Equal(new Vector2(100, 100), window.Position);
    }

    /// <summary>Retains working window buttons when movement is unavailable or native chrome is requested.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void WindowButtonsRemainAvailableWithNativeDecorations(bool canMove, bool native)
    {
        using var h = new FrameHarness();
        var window = new Window(h) { CanMove = canMove, AllowClose = true };
        h.Gui.Platform.Register<IWindowChromeCapability>(window);
        void Native(Gui gui)
        {
            using var bar = gui.AppBar(nativeTitlebar: native);
        }
        h.Frame(Native);
        Assert.Equal([true], window.Decorations);
        h.Click(Native, Bar(h).Children[^3].Center);
        Assert.Equal(1, window.MinimizeCalls);
        h.Click(Native, Bar(h).Children[^2].Center);
        Assert.True(window.IsMaximized);
        h.Frame(Native);
        h.Click(Native, Bar(h).Children[^2].Center);
        Assert.False(window.IsMaximized);
        h.Click(Native, Bar(h).Children[^1].Center);
        Assert.True(window.Closed);
    }

    /// <summary>Places repeated arbitrary widgets sequentially and makes passive images draggable.</summary>
    [Fact]
    public void ArbitraryImagesKeepTheirOrderAndMoveTheWindow()
    {
        using var h = new FrameHarness();
        var window = new Window(h);
        h.Gui.Platform.Register<IWindowChromeCapability>(window);
        void Images(Gui gui)
        {
            using var bar = gui.AppBar();
            bar.Node.Gap(6);
            gui.Image(_badge, width: 15, height: 15);
            gui.Image(_badge, width: 15, height: 15);
            gui.Image(_badge, width: 15, height: 15);
        }
        h.Frame(Images);
        var children = Content(h).Children;
        Assert.Equal(3, children.Count);
        Assert.True(children[0].Rect.X + children[0].Rect.W < children[1].Rect.X);
        Assert.True(children[1].Rect.X + children[1].Rect.W < children[2].Rect.X);
        h.Input.MoveTo(children[1].Center);
        h.Input.PressButton();
        h.Frame(Images);
        h.Input.MoveTo(children[1].Center + new Vector2(25, 10));
        h.Frame(Images);
        Assert.Equal(new Vector2(125, 110), window.Position);
    }

    /// <summary>Preserves button activation and never turns a control press into window movement.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ControlsStayInteractiveAndBackgroundStartsANewDrag(bool shaped)
    {
        using var h = new FrameHarness();
        var window = new Window(h);
        h.Gui.Platform.Register<IWindowChromeCapability>(window);
        var clicked = 0;
        void Custom(Gui gui)
        {
            using var bar = gui.AppBar();
            using var group = gui.Node(100, 36).Enter();
            if (shaped)
            {
                if (gui.Pass == Pass.Pass2Render
                    && gui.GetInteractable(gui.CurrentNode.Rect.Position, Shape.Rectangle(100, 36)).OnClick())
                {
                    clicked++;
                }
            }
            else if (gui.Button("Search").Width(100).Height(36).Clicked)
            {
                clicked++;
            }
        }
        h.Frame(Custom);
        var control = Content(h).Children[0].Center;
        h.Input.MoveTo(control);
        h.Input.PressButton();
        h.Frame(Custom);
        h.Input.MoveTo(new Vector2(200, 18));
        h.Frame(Custom);
        Assert.Equal(1, clicked);
        Assert.Equal(new Vector2(100, 100), window.Position);
        h.Input.ReleaseButton();
        h.Frame(Custom);
        h.Input.PressButton();
        h.Frame(Custom);
        h.Input.MoveTo(new Vector2(230, 28));
        h.Frame(Custom);
        Assert.Equal(new Vector2(130, 110), window.Position);
    }

    /// <summary>Preserves explicit pointer event handlers inside the bar.</summary>
    [Fact]
    public void EventControlsOwnTheirPointerGesture()
    {
        using var h = new FrameHarness();
        var window = new Window(h);
        h.Gui.Platform.Register<IWindowChromeCapability>(window);
        var presses = 0;
        void Custom(Gui gui)
        {
            using var bar = gui.AppBar();
            using var control = gui.Node(100, 36).On<PointerDownEvent>(_ => presses++).Enter();
        }
        h.Frame(Custom);
        h.Input.MoveTo(Content(h).Children[0].Center);
        h.Input.PressButton();
        h.Frame(Custom);
        h.Input.MoveTo(new Vector2(200, 18));
        h.Frame(Custom);
        Assert.Equal(1, presses);
        Assert.Equal(new Vector2(100, 100), window.Position);
    }

    /// <summary>Supports ordinary controls without a native window or while embedded in a host.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HeadlessAndEmbeddedBarsUseOrdinaryButtons(bool registerWindow)
    {
        using var h = new FrameHarness();
        var window = new Window(h);
        if (registerWindow)
        {
            h.Gui.Platform.Register<IWindowChromeCapability>(window);
        }

        var runs = 0;
        void Embedded(Gui gui)
        {
            using var bar = gui.AppBar(windowControls: false);
            if (gui.Button("Run").Width(50).Height(36).Clicked)
            {
                runs++;
            }

            if (gui.Button("Off", enabled: false).Width(50).Height(36).Clicked)
            {
                runs++;
            }
        }
        h.Frame(Embedded);
        Assert.Single(Bar(h).Children);
        h.Click(Embedded, Content(h).Children[0].Center);
        Assert.Equal(1, runs);
        h.Click(Embedded, Content(h).Children[1].Center);
        Assert.Equal(1, runs);
        Assert.Empty(window.Decorations);
    }

    /// <summary>Switches decoration modes at runtime and restores chrome when management stops.</summary>
    [Fact]
    public void NativeTitlebarCanBeToggledAndManagementCanBeReleased()
    {
        using var h = new FrameHarness();
        var window = new Window(h);
        h.Gui.Platform.Register<IWindowChromeCapability>(window);
        var native = new StrongBox<bool>(false);
        var manage = new StrongBox<bool>(true);
        void Toggle(Gui gui)
        {
            using var bar = gui.AppBar(windowControls: manage.Value, nativeTitlebar: native.Value);
            if (gui.Button("Decorations").Width(100).Height(36).Clicked)
            {
                native.Value = !native.Value;
            }
        }
        h.Frame(Toggle);
        Assert.Equal(4, Bar(h).Children.Count);
        h.Click(Toggle, Content(h).Children[0].Center);
        h.Frame(Toggle);
        Assert.Equal(4, Bar(h).Children.Count);
        h.Click(Toggle, Content(h).Children[0].Center);
        h.Frame(Toggle);
        Assert.Equal(4, Bar(h).Children.Count);
        manage.Value = false;
        h.Frame(Toggle);
        Assert.Single(Bar(h).Children);
        Assert.Equal([false, true, false, true], window.Decorations);
    }
}
