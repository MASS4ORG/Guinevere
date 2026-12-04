using System.ComponentModel;
using System.Diagnostics;
using System.Numerics;
using System.Reflection;
using System.Text;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Common.Input;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace Guinevere;

/// <summary>
/// Represents a GUI window implementation using OpenTK for OpenGL rendering.
/// Provides input handling, window management, and rendering capabilities for the Guinevere GUI framework.
/// </summary>
public partial class GuiWindow : GameWindow, IInputHandler, IWindowIdentityCapability, IWindowChromeCapability,
    IDisplayCapability, ICursorCapability,
    IPointerCapability, IWindowResizeCapability, IDisposable
{
    readonly FileDropQueue _fileDrops = new();
    readonly SystemAppearanceMonitor _appearance = SystemAppearanceMonitor.Create();
    readonly Gui _gui;
    readonly LinuxAccessibility? _accessibility;
    readonly ICanvasRenderer _canvasRenderer;
    Action _guiCallback = null!;
    int _width;
    int _height;
    readonly Font _fontText;
    readonly Font _fontIcon;
    readonly Font _fontWidgetIcon;
    readonly StringBuilder _typedCharacters = new();
    readonly WindowCloseGate _close = new();

    /// <summary>
    /// Initializes a new instance of the GuiWindow class with the specified parameters.
    /// </summary>
    /// <param name="gui">The GUI instance to render.</param>
    /// <param name="width">The initial width of the window. Default is 800.</param>
    /// <param name="height">The initial height of the window. Default is 600.</param>
    /// <param name="title">The title of the window. Default is empty string.</param>
    public GuiWindow(Gui gui, int width = 800, int height = 600, string title = "") : base(GameWindowSettings.Default,
        new NativeWindowSettings { ClientSize = (width, height), Title = title, WindowBorder = WindowBorder.Hidden })
    {
        _width = width;
        _height = height;
        _gui = gui;
        _accessibility = LinuxAccessibility.TryRegister(_gui, title, () => new Vector2(Location.X, Location.Y), Focus);
        _gui.Input = this;
        _gui.WindowHandler = this;
        _gui.Platform.Register<IWindowChromeCapability>(this);
        _gui.Platform.Register<IWindowIdentityCapability>(this);
        _gui.Platform.Register<IWindowResizeCapability>(this);
        _gui.Platform.Register<IDisplayCapability>(this);
        _gui.Platform.Register<ICursorCapability>(this);
        _gui.Platform.Register<IPointerCapability>(this);
        _gui.Platform.Register<IGameInputCapability>(_gameInput);
        _gui.Platform.Register<IFileDropCapability>(_fileDrops);
        _gui.Platform.Register<IAppearanceCapability>(_appearance);
        FileDrop += drop => _fileDrops.Enqueue(drop.FileNames, MousePosition);
        var fontStream = GetStreamResource("Guinevere.font.ttf");
        _fontText = Font.FromStream(fontStream);
        fontStream = GetStreamResource("Guinevere.icons.ttf");
        _fontIcon = Font.FromStream(fontStream);
        fontStream = GetStreamResource("Guinevere.widget-icons.ttf");
        _fontWidgetIcon = Font.FromStream(fontStream);
        _gui.ConfigureFonts(_fontText, _fontIcon, _fontWidgetIcon);
        _canvasRenderer = new CanvasRenderer();
        _gui.Platform.Register(_canvasRenderer);
        _gui.Platform.Register<IGpuEffectsCapability>(SkiaEffectsCapability.Instance);
        PlaceInitialWindow();
        _width = ClientSize.X;
        _height = ClientSize.Y;
        _canvasRenderer.Initialize(_width, _height);

        // Subscribe to text input events
        TextInput += OnTextInput;
        HookPacingEvents();
    }

    float IDisplayCapability.ScaleFactor => Size.X > 0 ? (float)FramebufferSize.X / Size.X : 1f;

    Vector2 IDisplayCapability.LogicalSize => new(Size.X, Size.Y);

    Vector2 IDisplayCapability.FramebufferSize => new(FramebufferSize.X, FramebufferSize.Y);

    /// <summary>
    /// Asked when the user closes the window; returning false keeps it open. With no handler the close proceeds.
    /// </summary>
    public Func<bool>? CloseRequested
    {
        get => _close.CloseRequested;
        set => _close.CloseRequested = value;
    }

    /// <summary>
    /// Ends the run loop, so <see cref="RunGui"/> returns and the caller can shut down in order.
    /// Safe to call from inside the draw callback, or from <see cref="CloseRequested"/> itself:
    /// the window closes at the end of the frame, and a close is never vetoed.
    /// </summary>
    public override void Close()
    {
        _close.Approve();
        base.Close();
    }

    /// <inheritdoc />
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_close.MayClose())
        {
            return;
        }

        e.Cancel = true;
    }

    /// <summary>
    /// Handles window resize events by updating internal dimensions and resizing the canvas renderer.
    /// </summary>
    /// <param name="e">The resize event arguments containing the new window dimensions.</param>
    protected override void OnResize(ResizeEventArgs e)
    {
        base.OnResize(e);
        _width = e.Width;
        _height = e.Height;
        _canvasRenderer.Resize(_width, _height);
    }

    /// <summary>
    /// Handles frame update events by updating the GUI time.
    /// </summary>
    /// <param name="args">The frame event arguments.</param>
    protected override void OnUpdateFrame(FrameEventArgs args)
    {
        base.OnUpdateFrame(args);
        _gui.UpdateFrameTime(args.Time);
    }

    /// <summary>
    /// Handles text input events by appending typed characters to the input buffer.
    /// </summary>
    /// <param name="e">The text input event arguments.</param>
    protected override void OnTextInput(TextInputEventArgs e)
    {
        try
        {
            if (!string.IsNullOrEmpty(e.AsString))
            {
                _gui.FrameController?.Input(new GuiInputEvent("text", Text: e.AsString));
                _typedCharacters.Append(e.AsString);
            }
        }
        catch (Exception ex)
        {
            // Log and ignore text input errors to prevent crashes
            Console.WriteLine($"Text input error: {ex.Message}");
        }
    }

    /// <summary>Journals releases before the host dispatches its native move and pacing handlers.</summary>
    /// <param name="e">The released pointer button.</param>
    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        _gui.FrameController?.Input(new GuiInputEvent("release", Code: (int)e.Button));
        base.OnMouseUp(e);
    }

    /// <summary>
    /// Handles frame rendering by executing the GUI draw callback and rendering the result.
    /// </summary>
    /// <param name="args">The frame event arguments.</param>
    protected override void OnRenderFrame(FrameEventArgs args)
    {
        base.OnRenderFrame(args);

        _canvasRenderer.Render(canvas => _gui.RenderFrame(canvas, _guiCallback));

        SwapBuffers();
        _nativeMovePress = false;
        ApplyPendingResize();
    }

    /// <summary>
    /// When frames render: on demand by default; clear <see cref="FramePacer.OnDemand"/> to render continuously.
    /// <c>GUINEVERE_PACING=on-demand</c> or <c>continuous</c> overrides it at run time.
    /// </summary>
    public FramePacer Pacing { get; } = new();

    /// <summary>
    /// Runs the GUI application with the specified draw callback until the window closes.
    /// </summary>
    /// <param name="draw">The callback method that defines the GUI layout and rendering.</param>
    public void RunGui(Action draw)
    {
        _guiCallback = draw;
        Pacing.ApplyOverride(Environment.GetEnvironmentVariable("GUINEVERE_PACING"));
        _gui.WakeHost = GLFW.PostEmptyEvent;
        try
        {
            _lifecycle.Run(RunLoop);
        }
        finally
        {
            _gui.WakeHost = null;
        }
    }

    unsafe void RunLoop()
    {
        Context.MakeCurrent();
        var clock = Stopwatch.StartNew();
        while (!GLFW.WindowShouldClose(WindowPtr))
        {
            // Input edges compare against the state saved here, so it is saved before waiting for events.
            NewInputFrame();
            PollGameInput();
            WaitForEvents();
            ProcessWindowEvents(false);
            RenderOneFrame(clock);
        }
    }

    /// <summary>Runs one update and render, unless the window was closed while its events were processed.</summary>
    unsafe void RenderOneFrame(Stopwatch clock)
    {
        if (GLFW.WindowShouldClose(WindowPtr))
        {
            return;
        }

        var frame = new FrameEventArgs(clock.Elapsed.TotalSeconds);
        clock.Restart();
        OnUpdateFrame(frame);
        OnRenderFrame(frame);
        _gameInput.NewFrame();
        Pacing.FrameRendered();
    }

    void WaitForEvents()
    {
        for (var wait = NextWait(); wait > 0; wait = NextWait())
        {
            GLFW.WaitEventsTimeout(Math.Min(wait, 0.008));
            PollGameInput();
        }
    }

    /// <summary>How long to wait for input before the next frame; none once the window is closing.</summary>
    unsafe double NextWait() =>
        GLFW.WindowShouldClose(WindowPtr) ? 0 : Pacing.WaitSeconds(_gui, InputHeld);

    bool InputHeld => PointerInputHeld || OtherInputHeld;

    bool PointerInputHeld => _nativeMove ? OtherMouseButtonHeld : MouseState.IsAnyButtonDown;

    bool OtherInputHeld => KeyboardState.IsAnyKeyDown || GamepadHeld;

    bool GamepadHeld => _gameInput.AnyButtonDown || _gui.ControllerNavigation.HasPendingRepeat;

    bool OtherMouseButtonHeld =>
        Enumerable.Range(1, 7).Any(button =>
            MouseState.IsButtonDown((OpenTK.Windowing.GraphicsLibraryFramework.MouseButton)button));

    /// <summary>Input and window events that change what is shown count as input for pacing.</summary>
    void HookPacingEvents()
    {
        KeyDown += args =>
        {
            ForwardInput(new GuiInputEvent("key-down", Code: (int)args.Key));
            Pacing.NotifyInput();
        };
        KeyUp += args =>
        {
            ForwardInput(new GuiInputEvent("key-up", Code: (int)args.Key));
            Pacing.NotifyInput();
        };
        MouseDown += args =>
        {
            ForwardInput(new GuiInputEvent("press", Code: (int)args.Button));
            if (args.Button == OpenTK.Windowing.GraphicsLibraryFramework.MouseButton.Left)
            {
                _nativeMovePress = _nativeMove;
                _nativeMove = false;
                _nativeX11Move = false;
            }
            Pacing.NotifyInput();
        };
        MouseUp += args =>
        {
            if (args.Button == OpenTK.Windowing.GraphicsLibraryFramework.MouseButton.Left)
            {
                CancelX11MoveIfPending();
            }
            Pacing.NotifyInput();
        };
        MouseMove += _ =>
        {
            ForwardInput(new GuiInputEvent("move", MousePosition));
            Pacing.NotifyInput();
        };
        MouseWheel += _ =>
        {
            ForwardInput(new GuiInputEvent("scroll", Delta: MouseWheelDelta));
            Pacing.NotifyInput();
        };
        TextInput += _ => Pacing.NotifyInput();
        Resize += _ => Pacing.NotifyInput();
        FileDrop += _ => Pacing.NotifyInput();
        FocusedChanged += _ => Pacing.NotifyInput();
        Minimized += _ => Pacing.NotifyInput();
        Maximized += _ => Pacing.NotifyInput();
    }

    /// <summary>
    /// Releases all resources used by the GuiWindow. Safe to call more than once, and it never throws: a failure
    /// while releasing is reported on standard error, so the exception that ended a faulted run loop stays the one
    /// the caller sees.
    /// </summary>
    public new void Dispose()
    {
        if (!_lifecycle.BeginDispose())
        {
            return;
        }

        Teardown("accessibility", () => _accessibility?.Dispose());
        Teardown("window", base.Dispose);
        Teardown("renderer", _canvasRenderer.Dispose);
        Teardown("text font", _fontText.Dispose);
        Teardown("icon font", _fontIcon.Dispose);
        Teardown("widget icon font", _fontWidgetIcon.Dispose);
        Teardown("appearance monitor", _appearance.Dispose);
    }

    readonly WindowLifecycle _lifecycle = new();

    void Teardown(string step, Action release) => _lifecycle.Teardown(step, release);

    /// <summary>
    /// Gets a string resource from the assembly's embedded resources.
    /// </summary>
    /// <param name="resource">The name of the resource to retrieve.</param>
    /// <returns>The content of the resource as a string.</returns>
    public static string GetStringResource(string resource)
    {
        using var stream = GetStreamResource(resource);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// Gets a stream resource from the assembly's embedded resources.
    /// </summary>
    /// <param name="resource">The name of the resource to retrieve.</param>
    /// <returns>A stream containing the resource data.</returns>
    static Stream GetStreamResource(string resource)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new Exception($"Could not load resource: `{resource}`");
        return stream;
    }

    #region Cursor and pointer

    PointerCursor _cursor;
    bool _pointerVisible = true;
    bool _pointerLocked;
    (Vector2 From, Vector2 To)? _warp;
    static readonly Dictionary<PointerCursor, MouseCursor> MouseCursors = new()
    {
        [PointerCursor.Arrow] = MouseCursor.Default,
        [PointerCursor.Default] = MouseCursor.Default,
        [PointerCursor.Text] = MouseCursor.IBeam,
        [PointerCursor.Hand] = MouseCursor.PointingHand,
        [PointerCursor.Crosshair] = MouseCursor.Crosshair,
        [PointerCursor.ResizeHorizontal] = MouseCursor.ResizeEW,
        [PointerCursor.ResizeVertical] = MouseCursor.ResizeNS,
        [PointerCursor.ResizeDiagonalNorthWestSouthEast] = MouseCursor.ResizeNWSE,
        [PointerCursor.ResizeDiagonalNorthEastSouthWest] = MouseCursor.ResizeNESW,
        [PointerCursor.NotAllowed] = MouseCursor.NotAllowed,
        [PointerCursor.Move] = MouseCursor.ResizeAll
    };

    PointerCursor ICursorCapability.Cursor
    {
        get => _cursor;
        set
        {
            _cursor = value;
            Cursor = MouseCursors.GetValueOrDefault(value, MouseCursor.Default);
        }
    }

    bool IPointerCapability.Visible
    {
        get => _pointerVisible;
        set
        {
            _pointerVisible = value;
            ApplyCursorState();
        }
    }

    bool IPointerCapability.Locked
    {
        get => _pointerLocked;
        set
        {
            _pointerLocked = value;
            ApplyCursorState();
        }
    }

    void IPointerCapability.Warp(Vector2 position)
    {
        var from = new Vector2(MouseState.Position.X, MouseState.Position.Y);
        base.MousePosition = new OpenTK.Mathematics.Vector2(position.X, position.Y);
        _warp = (from, position);
    }

    void ForwardInput(GuiInputEvent input) => _gui.FrameController?.Input(input);

    unsafe void CancelX11MoveIfPending()
    {
        if (_nativeX11Move)
        {
            _nativeX11Move = false;
            X11WindowPosition.CancelMove(GLFW.GetX11Display(), GLFW.GetX11Window(WindowPtr));
        }
    }

    /// <summary>GLFW's grabbed state hides the pointer and reports unbounded virtual positions.</summary>
    void ApplyCursorState() => CursorState = _pointerLocked ? CursorState.Grabbed : UnlockedCursorState();

    CursorState UnlockedCursorState() => _pointerVisible ? CursorState.Normal : CursorState.Hidden;

    #endregion Cursor and pointer

    #region IInputHandler

    /// <summary>
    /// Gets the mouse movement delta from the previous frame.
    /// </summary>
    public Vector2 MouseDelta => new(MouseState.Delta.X, MouseState.Delta.Y);

    /// <summary>
    /// Gets the current mouse position. After a <see cref="IPointerCapability.Warp"/> it reports the warped position
    /// until GLFW's state moves off the stale one, so the warp never shows up as movement.
    /// </summary>
    public new Vector2 MousePosition
    {
        get
        {
            var position = new Vector2(MouseState.Position.X, MouseState.Position.Y);
            return _warp is { } warp ? ResolveWarp(warp, position) : position;
        }
    }

    /// <summary>The warped position while GLFW still reports the position the warp left from; otherwise the reported one.</summary>
    Vector2 ResolveWarp((Vector2 From, Vector2 To) warp, Vector2 position)
    {
        if (position == warp.From)
        {
            return warp.To;
        }

        _warp = null;
        return position;
    }

    /// <summary>Whether a button is the left button while the native move owns the pointer.</summary>
    static bool IsNativeLeft(MouseButton button, bool nativeMove) => button == MouseButton.Left && nativeMove;

    /// <summary>
    /// Gets the mouse wheel scroll delta.
    /// </summary>
    public float MouseWheelDelta => MouseState.ScrollDelta.Y;

    /// <summary>
    /// Gets the previous mouse position.
    /// </summary>
    public Vector2 PrevMousePosition => new(MouseState.PreviousPosition.X, MouseState.PreviousPosition.Y);

    /// <summary>
    /// Gets a value indicating whether any key is currently pressed.
    /// </summary>
    public new bool IsAnyKeyDown => KeyboardState.IsAnyKeyDown;

    /// <summary>
    /// Determines whether the specified key was just pressed this frame.
    /// </summary>
    /// <param name="keyboardKey">The key to check.</param>
    /// <returns>True if the key was just pressed; otherwise, false.</returns>
    public bool IsKeyPressed(KeyboardKey keyboardKey) =>
        IsKeyPressed((Keys)(int)keyboardKey);

    /// <summary>
    /// Determines whether the specified key is currently held down.
    /// </summary>
    /// <param name="keyboardKey">The key to check.</param>
    /// <returns>True if the key is held down; otherwise, false.</returns>
    public bool IsKeyDown(KeyboardKey keyboardKey) =>
        IsKeyDown((Keys)(int)keyboardKey);

    /// <summary>
    /// Determines whether the specified key is currently up (not pressed).
    /// </summary>
    /// <param name="keyboardKey">The key to check.</param>
    /// <returns>True if the key is up; otherwise, false.</returns>
    public bool IsKeyUp(KeyboardKey keyboardKey) =>
        IsKeyReleased((Keys)(int)keyboardKey);

    /// <summary>
    /// Determines whether the specified mouse button was just pressed this frame.
    /// </summary>
    /// <param name="button">The mouse button to check.</param>
    /// <returns>True if the button was just pressed; otherwise, false.</returns>
    public bool IsMouseButtonPressed(MouseButton button) =>
        IsNativeLeft(button, _nativeMovePress)
        || IsMouseButtonPressed((OpenTK.Windowing.GraphicsLibraryFramework.MouseButton)(int)button);

    /// <summary>
    /// Determines whether the specified mouse button is currently held down.
    /// </summary>
    /// <param name="button">The mouse button to check.</param>
    /// <returns>True if the button is held down; otherwise, false.</returns>
    public bool IsMouseButtonDown(MouseButton button) =>
        !IsNativeLeft(button, _nativeMove)
        && IsMouseButtonDown((OpenTK.Windowing.GraphicsLibraryFramework.MouseButton)(int)button);

    /// <summary>
    /// Determines whether the specified mouse button is currently up (not pressed).
    /// </summary>
    /// <param name="button">The mouse button to check.</param>
    /// <returns>True if the button is up; otherwise, false.</returns>
    public bool IsMouseButtonUp(MouseButton button) =>
        IsNativeLeft(button, _nativeMove)
        || IsMouseButtonReleased((OpenTK.Windowing.GraphicsLibraryFramework.MouseButton)(int)button);

    /// <summary>
    /// Gets all characters typed since the last call to this method.
    /// </summary>
    /// <returns>A string containing all typed characters.</returns>
    public string GetTypedCharacters()
    {
        try
        {
            var result = _typedCharacters.ToString();
            _typedCharacters.Clear();
            return result;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"GetTypedCharacters error: {ex.Message}");
            _typedCharacters.Clear(); // Clear to prevent further issues
            return "";
        }
    }

    /// <summary>
    /// Gets the current clipboard text content.
    /// </summary>
    /// <returns>The clipboard text content, or an empty string if retrieval fails.</returns>
    public unsafe string GetClipboardText()
    {
        try
        {
            var result = GLFW.GetClipboardString(WindowPtr);
            return result ?? "";
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Clipboard get error: {ex.Message}");
            return "";
        }
    }

    /// <summary>
    /// Sets the clipboard text content.
    /// </summary>
    /// <param name="text">The text to set in the clipboard.</param>
    public unsafe void SetClipboardText(string text)
    {
        try
        {
            if (!string.IsNullOrEmpty(text))
            {
                GLFW.SetClipboardString(WindowPtr, text);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Clipboard set error: {ex.Message}");
        }
    }

    #endregion IInputHandler

    /// <summary>
    /// Shows or hides the window title bar.
    /// </summary>
    /// <param name="show">True to show the title bar; false to hide it.</param>
    public void DrawWindowTitlebar(bool show) =>
        WindowBorder = show ? WindowBorder.Resizable : WindowBorder.Hidden;
}
