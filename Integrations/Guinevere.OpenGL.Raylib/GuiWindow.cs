using System.Numerics;
using System.Reflection;
using System.Text;
using Raylib_cs;

namespace Guinevere;

/// <summary>
/// Represents a GUI window implementation using Raylib for OpenGL rendering.
/// Provides input handling, window management, and rendering capabilities for the Guinevere GUI framework.
/// </summary>
public partial class GuiWindow : IDisposable, IInputHandler, IWindowIdentityCapability, IWindowChromeCapability,
    IDisplayCapability, ICursorCapability,
    IPointerCapability, IWindowResizeCapability
{
    readonly ICanvasRenderer _canvasRenderer;
    readonly FileDropQueue _fileDrops = new();
    readonly SystemAppearanceMonitor _appearance = SystemAppearanceMonitor.Create();
    readonly Gui _gui;
    readonly LinuxAccessibility? _accessibility;
    int _width;
    int _height;
    readonly StringBuilder _typedCharacters = new();
    Vector2 _prevMousePosition;
    Vector2 _currentMousePosition;
    readonly Font _fontText;
    readonly Font _fontIcon;
    readonly Font _fontWidgetIcon;
    readonly WindowCloseGate _close = new();
    bool _closeSeen;

    /// <summary>
    /// Initializes a new instance of the GuiWindow class with the specified parameters.
    /// </summary>
    /// <param name="gui">The GUI instance to render.</param>
    /// <param name="width">The initial width of the window. Default is 800.</param>
    /// <param name="height">The initial height of the window. Default is 600.</param>
    /// <param name="title">The title of the window. Default is empty string.</param>
    /// <exception cref="InvalidOperationException">Raylib could not initialize the OpenGL window.</exception>
    public GuiWindow(Gui gui, int width = 800, int height = 600, string title = "")
    {
        _width = width;
        _height = height;
        _gui = gui;
        var fontStream = GetStreamResource("Guinevere.font.ttf");
        _fontText = Font.FromStream(fontStream);
        fontStream = GetStreamResource("Guinevere.icons.ttf");
        _fontIcon = Font.FromStream(fontStream);
        fontStream = GetStreamResource("Guinevere.widget-icons.ttf");
        _fontWidgetIcon = Font.FromStream(fontStream);
        Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
        Raylib.InitWindow(_width, _height, title);
        if (!Raylib.IsWindowReady())
        {
            throw new InvalidOperationException("Raylib could not initialize the OpenGL window. See the Raylib startup diagnostics.");
        }

        _gui.Input = this;
        _gui.WindowHandler = this;
        _gui.Platform.Register<IWindowChromeCapability>(this);
        _gui.Platform.Register<IWindowIdentityCapability>(this);
        _gui.Platform.Register<IWindowResizeCapability>(this);
        _gui.Platform.Register<IDisplayCapability>(this);
        _gui.Platform.Register<ICursorCapability>(this);
        _gui.Platform.Register<IPointerCapability>(this);
        _gui.Platform.Register<IGameInputCapability>(_gameInput);
        _gui.Platform.Register<ITouchCapability>(_touchInput);
        _gui.Platform.Register<IFileDropCapability>(_fileDrops);
        _gui.Platform.Register<IAppearanceCapability>(_appearance);
        _gui.ConfigureFonts(_fontText, _fontIcon, _fontWidgetIcon);
        _accessibility = LinuxAccessibility.TryRegister(_gui, title, () => Position, Raylib.SetWindowFocused);
        _title = title;
        PlaceInitialWindow();
        _canvasRenderer = new CanvasRenderer();
        _gui.Platform.Register(_canvasRenderer);
        _gui.Platform.Register<IGpuEffectsCapability>(SkiaEffectsCapability.Instance);
        _canvasRenderer.Initialize(_width, _height);
    }

    /// <inheritdoc />
    public float ScaleFactor => Raylib.GetWindowScaleDPI().X;

    /// <inheritdoc />
    public Vector2 LogicalSize => new(Raylib.GetScreenWidth(), Raylib.GetScreenHeight());

    /// <inheritdoc />
    public Vector2 FramebufferSize => LogicalSize * ScaleFactor;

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
    /// the loop stops at the end of the frame, and a close is never vetoed.
    /// </summary>
    public void Close() => _close.Approve();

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
        var stream = assembly.GetManifestResourceStream(resource);
        if (stream == null)
        {
            throw new Exception($"Could not load resource: `{resource}`");
        }

        return stream;
    }

    /// <summary>
    /// Runs the GUI application with the specified draw callback.
    /// </summary>
    /// <param name="draw">The callback method that defines the GUI layout and rendering.</param>
    public void RunGui(Action draw)
    {
        Pacing.ApplyOverride(Environment.GetEnvironmentVariable("GUINEVERE_PACING"));
        _lifecycle.Run(() =>
        {
            while (!_close.Approved)
            {
                WaitForFrame();
                ObserveCloseRequest();
                if (_close.Approved)
                {
                    break;
                }

                RenderFrame(draw);
                Pacing.FrameRendered();
            }
        });
    }

    readonly WindowLifecycle _lifecycle = new();

    void Teardown(string step, Action release) => _lifecycle.Teardown(step, release);

    /// <summary>
    /// When frames render: on demand by default; clear <see cref="FramePacer.OnDemand"/> to render continuously.
    /// <c>GUINEVERE_PACING=on-demand</c> or <c>continuous</c> overrides it at run time.
    /// </summary>
    public FramePacer Pacing { get; } = new();

    /// <summary>Longest sleep between input polls while waiting; Raylib has no timed event wait.</summary>
    const double PollInterval = 0.008;

    /// <summary>
    /// Sleeps in short slices and polls input until something needs a frame. Each poll moves Raylib's input edges, so
    /// the frame renders right after the poll that saw input.
    /// </summary>
    void WaitForFrame()
    {
        PollGameInput();
        double wait;
        while ((wait = Pacing.WaitSeconds(_gui, InputHeld)) > 0)
        {
            // Raylib.WaitTime spins for part of every wait; a plain sleep keeps the idle loop off the CPU.
            Thread.Sleep(TimeSpan.FromSeconds(Math.Min(wait, PollInterval)));
            Raylib.PollInputEvents();
            PollGameInput();
            if (InputArrived())
            {
                Pacing.NotifyInput();
            }

            if (Raylib.WindowShouldClose())
            {
                return;
            }
        }
    }

    bool InputHeld => _gameInput.AnyButtonDown || _gui.ControllerNavigation.HasPendingRepeat || _touchInput.HasActiveContacts
                             || Raylib.IsMouseButtonDown(Raylib_cs.MouseButton.Left)
                             || Raylib.IsMouseButtonDown(Raylib_cs.MouseButton.Right)
                             || Raylib.IsMouseButtonDown(Raylib_cs.MouseButton.Middle);

    bool InputArrived()
    {
        var arrived = Raylib.GetMouseDelta() != Vector2.Zero || Raylib.GetMouseWheelMove() != 0
                      || Raylib.IsWindowResized() || Raylib.IsFileDropped() || Raylib.GetKeyPressed() != 0
                      || Raylib.IsMouseButtonPressed(Raylib_cs.MouseButton.Left)
                      || Raylib.IsMouseButtonPressed(Raylib_cs.MouseButton.Right)
                      || Raylib.IsMouseButtonReleased(Raylib_cs.MouseButton.Left)
                      || Raylib.IsMouseButtonReleased(Raylib_cs.MouseButton.Right);
        // Typed characters are queued until read; keep them for the frame instead of losing them to the next poll.
        for (var c = Raylib.GetCharPressed(); c > 0; c = Raylib.GetCharPressed())
        {
            OnCharInput((uint)c);
            arrived = true;
        }
        return arrived;
    }

    /// <summary>
    /// Raylib reports a close as a flag it never clears, so the window manager's request is consumed once here: a veto
    /// leaves the flag ignored and the loop running until <see cref="Close"/> ends it. A handler is free to answer by
    /// closing, which the latch records before this returns, so the veto cannot outlive the exit it just granted.
    /// </summary>
    void ObserveCloseRequest()
    {
        if (_closeSeen || !Raylib.WindowShouldClose())
        {
            return;
        }

        _closeSeen = true;
        if (_close.MayClose())
        {
            _close.Approve();
        }
    }

    /// <summary>Advances the window by one frame.</summary>
    /// <param name="draw">The callback method that defines the GUI layout and rendering.</param>
    void RenderFrame(Action draw)
    {
        if (_width != Raylib.GetScreenWidth() || _height != Raylib.GetScreenHeight())
        {
            _width = Raylib.GetScreenWidth();
            _height = Raylib.GetScreenHeight();
            _canvasRenderer.Resize(_width, _height);
        }

        _gui.UpdateFrameTime(Raylib.GetFrameTime());
        PollGameInput();

        // Update mouse position tracking
        _prevMousePosition = _currentMousePosition;
        _currentMousePosition = Raylib.GetMousePosition();

        // Handle text input
        var keyPressed = Raylib.GetCharPressed();
        while (keyPressed > 0)
        {
            OnCharInput((uint)keyPressed);
            keyPressed = Raylib.GetCharPressed();
        }

        _canvasRenderer.Render(canvas =>
        {
            if (Raylib.IsFileDropped())
            {
                _fileDrops.Enqueue(Raylib.GetDroppedFiles(), MousePosition);
            }
            _gui.RenderFrame(canvas, draw);
        });
        ApplyPendingResize();
        _gameInput.NewFrame();
        _touchInput.NewFrame();
    }

    void OnCharInput(uint codepoint)
    {
        if (!TryGetText(codepoint, out var text))
        {
            return;
        }

        _gui.FrameController?.Input(new GuiInputEvent("text", Text: text));
        _typedCharacters.Append(text);
        Pacing.NotifyInput();
    }

    internal static bool TryGetText(uint codepoint, out string text)
    {
        if (!Rune.TryCreate(codepoint, out var rune))
        {
            text = string.Empty;
            return false;
        }

        text = rune.ToString();
        return true;
    }

    /// <summary>
    /// Releases all resources used by the GuiWindow. Safe to call more than once, and it never throws: a failure
    /// while releasing is reported on standard error, so the exception that ended a faulted run loop stays the one
    /// the caller sees.
    /// </summary>
    public void Dispose()
    {
        if (!_lifecycle.BeginDispose())
        {
            return;
        }

        Teardown("accessibility", () => _accessibility?.Dispose());
        Teardown("desktop pointer", _desktopPointer.Dispose);
        Teardown("renderer", _canvasRenderer.Dispose);
        Teardown("text font", _fontText.Dispose);
        Teardown("icon font", _fontIcon.Dispose);
        Teardown("widget icon font", _fontWidgetIcon.Dispose);
        Teardown("appearance monitor", _appearance.Dispose);
        Teardown("window", Raylib.CloseWindow);
    }

    #region Cursor and pointer

    PointerCursor _cursor;
    bool _pointerVisible = true;
    bool _pointerLocked;

    /// <inheritdoc />
    public PointerCursor Cursor
    {
        get => _cursor;
        set
        {
            _cursor = value;
            Raylib.SetMouseCursor(value switch
            {
                PointerCursor.Arrow => MouseCursor.Arrow,
                PointerCursor.Text => MouseCursor.IBeam,
                PointerCursor.Hand => MouseCursor.PointingHand,
                PointerCursor.Crosshair => MouseCursor.Crosshair,
                PointerCursor.ResizeHorizontal => MouseCursor.ResizeEw,
                PointerCursor.ResizeVertical => MouseCursor.ResizeNs,
                PointerCursor.ResizeDiagonalNorthWestSouthEast => MouseCursor.ResizeNwse,
                PointerCursor.ResizeDiagonalNorthEastSouthWest => MouseCursor.ResizeNesw,
                PointerCursor.NotAllowed => MouseCursor.NotAllowed,
                PointerCursor.Move => MouseCursor.ResizeAll,
                _ => MouseCursor.Default
            });
        }
    }

    /// <inheritdoc />
    public bool Visible
    {
        get => _pointerVisible;
        set
        {
            _pointerVisible = value;
            ApplyCursorState();
        }
    }

    /// <inheritdoc />
    public bool Locked
    {
        get => _pointerLocked;
        set
        {
            _pointerLocked = value;
            ApplyCursorState();
        }
    }

    /// <inheritdoc />
    public void Warp(Vector2 position)
    {
        Raylib.SetMousePosition((int)position.X, (int)position.Y);
        _currentMousePosition = _prevMousePosition = position;
    }

    /// <summary>Raylib's disabled cursor hides the pointer and reports unbounded virtual positions.</summary>
    void ApplyCursorState()
    {
        if (_pointerLocked)
        {
            Raylib.DisableCursor();
            return;
        }

        Raylib.EnableCursor();
        if (_pointerVisible)
        {
            Raylib.ShowCursor();
        }
        else
        {
            Raylib.HideCursor();
        }
    }

    #endregion Cursor and pointer

    #region IInputHandler

    /// <summary>
    /// Gets a value indicating whether any key is currently pressed.
    /// </summary>
    public bool IsAnyKeyDown => Raylib.GetKeyPressed() != 0;

    /// <summary>
    /// Gets the mouse movement delta from the previous frame.
    /// </summary>
    public Vector2 MouseDelta => Raylib.GetMouseDelta();

    /// <summary>
    /// Gets the current mouse position.
    /// </summary>
    public Vector2 MousePosition => _currentMousePosition;

    /// <summary>
    /// Gets the mouse wheel scroll delta.
    /// </summary>
    public float MouseWheelDelta => Raylib.GetMouseWheelMove();

    /// <summary>
    /// Gets the previous mouse position.
    /// </summary>
    public Vector2 PrevMousePosition => _prevMousePosition;

    /// <summary>
    /// Determines whether the specified key was just pressed this frame.
    /// </summary>
    /// <param name="keyboardKey">The key to check.</param>
    /// <returns>True if the key was just pressed; otherwise, false.</returns>
    public bool IsKeyPressed(KeyboardKey keyboardKey) =>
        Raylib.IsKeyPressed((Raylib_cs.KeyboardKey)(int)keyboardKey);

    /// <summary>
    /// Determines whether the specified key is currently held down.
    /// </summary>
    /// <param name="keyboardKey">The key to check.</param>
    /// <returns>True if the key is held down; otherwise, false.</returns>
    public bool IsKeyDown(KeyboardKey keyboardKey) =>
        Raylib.IsKeyDown((Raylib_cs.KeyboardKey)(int)keyboardKey);

    /// <summary>
    /// Determines whether the specified key is currently up (not pressed).
    /// </summary>
    /// <param name="keyboardKey">The key to check.</param>
    /// <returns>True if the key is up; otherwise, false.</returns>
    public bool IsKeyUp(KeyboardKey keyboardKey) =>
        Raylib.IsKeyUp((Raylib_cs.KeyboardKey)(int)keyboardKey);

    /// <summary>
    /// Determines whether the specified mouse button was just pressed this frame.
    /// </summary>
    /// <param name="button">The mouse button to check.</param>
    /// <returns>True if the button was just pressed; otherwise, false.</returns>
    public bool IsMouseButtonPressed(MouseButton button) =>
        Raylib.IsMouseButtonPressed((Raylib_cs.MouseButton)(int)button);

    /// <summary>
    /// Determines whether the specified mouse button is currently held down.
    /// </summary>
    /// <param name="button">The mouse button to check.</param>
    /// <returns>True if the button is held down; otherwise, false.</returns>
    public bool IsMouseButtonDown(MouseButton button) =>
        Raylib.IsMouseButtonDown((Raylib_cs.MouseButton)(int)button);

    /// <summary>
    /// Determines whether the specified mouse button is currently up (not pressed).
    /// </summary>
    /// <param name="button">The mouse button to check.</param>
    /// <returns>True if the button is up; otherwise, false.</returns>
    public bool IsMouseButtonUp(MouseButton button) =>
        Raylib.IsMouseButtonUp((Raylib_cs.MouseButton)(int)button);

    /// <summary>
    /// Gets all characters typed since the last call to this method.
    /// </summary>
    /// <returns>A string containing all typed characters.</returns>
    public string GetTypedCharacters()
    {
        var result = _typedCharacters.ToString();
        _typedCharacters.Clear();
        return result;
    }

    /// <summary>
    /// Gets the current clipboard text content.
    /// </summary>
    /// <returns>The clipboard text content, or an empty string if retrieval fails.</returns>
    public unsafe string GetClipboardText()
    {
        try
        {
            var ptr = Raylib.GetClipboardText();
            return ptr != null ? new string(ptr) : "";
        }
        catch
        {
            return "";
        }
    }

    /// <summary>
    /// Sets the clipboard text content.
    /// </summary>
    /// <param name="text">The text to set in the clipboard.</param>
    public void SetClipboardText(string text)
    {
        try
        {
            Raylib.SetClipboardText(text);
        }
        catch
        {
            // Ignore clipboard errors
        }
    }

    #endregion IInputHandler

    #region IWindowHandler

    /// <summary>
    /// Shows or hides the window title bar.
    /// </summary>
    /// <param name="show">True to show the title bar; false to hide it.</param>
    public void DrawWindowTitlebar(bool show)
    {
        Raylib.SetWindowState(ConfigFlags.ResizableWindow);
        if (show)
        {
            Raylib.ClearWindowState(ConfigFlags.UndecoratedWindow);
        }
        else
        {
            Raylib.SetWindowState(ConfigFlags.UndecoratedWindow);
        }
    }

    #endregion IWindowHandler
}
