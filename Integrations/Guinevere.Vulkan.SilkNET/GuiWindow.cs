using System.Numerics;
using System.Reflection;
using System.Text;
using Serilog;
using Silk.NET.GLFW;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.Windowing;

namespace Guinevere;

/// <summary>
/// Represents a GUI window implementation using SilkNET for Vulkan rendering.
/// Provides input handling, window management, and rendering capabilities for the Guinevere GUI framework.
/// </summary>
public unsafe partial class GuiWindow : IInputHandler, IWindowIdentityCapability, IWindowChromeCapability, IDisplayCapability, ICursorCapability,
    IPointerCapability, IWindowResizeCapability, IDisposable
{
    readonly ILogger _logger;
    readonly FileDropQueue _fileDrops = new();
    readonly SystemAppearanceMonitor _appearance = SystemAppearanceMonitor.Create();
    readonly Gui _gui;
    readonly LinuxAccessibility? _accessibility;
    readonly IWindow _window;
    readonly CanvasRenderer _renderer;
    IInputContext? _inputContext;
    IMouse? _mouse;
    IKeyboard _keyboard = null!;
    Action _draw = null!;
    bool _isInitialized;
    readonly WindowCloseGate _close = new();
    Vector2 _mousePosition;
    Vector2 _prevMousePosition;
    Vector2 _mouseDelta;
    float _mouseWheelDelta;
    bool _nativeX11Move;
    readonly HashSet<Silk.NET.Input.MouseButton> _pressedButtons = [];
    readonly HashSet<Silk.NET.Input.MouseButton> _heldButtons = [];
    readonly HashSet<Key> _pressedKeys = [];
    readonly HashSet<Key> _heldKeys = [];
    readonly StringBuilder _typedCharacters = new();
    readonly Font _fontText;
    readonly Font _fontIcon;
    readonly Font _fontWidgetIcon;
    readonly Glfw _glfw = Glfw.GetApi();
    readonly GlfwCallbacks.CharCallback _charCallback;

    /// <summary>
    /// Initializes a new instance of the GuiWindow class with the specified parameters.
    /// </summary>
    /// <param name="gui">The GUI instance to render.</param>
    /// <param name="width">The initial width of the window. Default is 800.</param>
    /// <param name="height">The initial height of the window. Default is 600.</param>
    /// <param name="title">The title of the window. Default is empty string.</param>
    /// <param name="logger">The logger that receives window and renderer diagnostics.</param>
    public GuiWindow(Gui gui, int width = 800, int height = 600, string title = "", ILogger? logger = null)
    {
        _logger = logger ?? Log.Logger;
        _charCallback = OnCharInput;
        _gui = gui;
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
        var fontStream = GetStreamResource("Guinevere.font.ttf");
        _fontText = Font.FromStream(fontStream);
        fontStream = GetStreamResource("Guinevere.icons.ttf");
        _fontIcon = Font.FromStream(fontStream);
        fontStream = GetStreamResource("Guinevere.widget-icons.ttf");
        _fontWidgetIcon = Font.FromStream(fontStream);
        _gui.ConfigureFonts(_fontText, _fontIcon, _fontWidgetIcon);
        _renderer = new CanvasRenderer(logger);
        _gui.Platform.Register<ICanvasRenderer>(_renderer);
        _gui.Platform.Register<IGpuEffectsCapability>(SkiaEffectsCapability.Instance);

        // Create window options with Vulkan API
        var options = WindowOptions.Default;
        options.Size = new Vector2D<int>(width, height);
        options.Title = title;
        options.API = new GraphicsAPI(ContextAPI.Vulkan, ContextProfile.Core, ContextFlags.Default,
            new APIVersion(1, 2));
        options.VSync = false;
        // options.UpdatesPerSecond = 60.0;
        // options.FramesPerSecond = 60.0;
        options.ShouldSwapAutomatically = false; // We'll handle swapping manually
        options.WindowState = WindowState.Normal;
        options.IsVisible = true;
        options.WindowBorder = WindowBorder.Resizable;

        ConfigureWindowPlatform();
        _window = Window.Create(options);
        _accessibility = LinuxAccessibility.TryRegister(_gui, title, () => Position,
            () => _glfw.FocusWindow((WindowHandle*)_window.Handle));

        // Hook up all necessary events
        _window.FileDrop += paths =>
        {
            _fileDrops.Enqueue(paths, MousePosition);
            Pacing.NotifyInput();
        };
        _window.Load += OnLoad;
        _window.Render += OnRender;
        _window.FramebufferResize += OnResize;
        _window.Closing += OnClosing;
        _window.Update += OnUpdate;
        HookPacingEvents();
    }

    /// <inheritdoc />
    public float ScaleFactor => _window.Size.X > 0 ? (float)_window.FramebufferSize.X / _window.Size.X : 1f;

    /// <inheritdoc />
    public Vector2 LogicalSize => new(_window.Size.X, _window.Size.Y);

    /// <inheritdoc />
    public Vector2 FramebufferSize => new(_window.FramebufferSize.X, _window.FramebufferSize.Y);

    /// <summary>
    /// Ends the run loop, so <see cref="RunGui"/> returns and the caller can shut down in order.
    /// Safe to call from inside the draw callback, or from <see cref="CloseRequested"/> itself:
    /// the window closes at the end of the frame, and a close is never vetoed.
    /// </summary>
    public void Close()
    {
        _close.Approve();
        _window.Close();
    }

    /// <summary>
    /// Asked when the user closes the window; returning false keeps it open. With no handler the close proceeds.
    /// </summary>
    public Func<bool>? CloseRequested
    {
        get => _close.CloseRequested;
        set => _close.CloseRequested = value;
    }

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

    /// <summary>
    /// Handles frame update events by updating the GUI time.
    /// </summary>
    /// <param name="deltaTime">The time elapsed since the last update.</param>
    void OnUpdate(double deltaTime)
    {
        _gui.UpdateFrameTime(deltaTime);
    }

    /// <summary>
    /// Handles window load events by initializing the Vulkan renderer and input systems.
    /// </summary>
    void OnLoad()
    {
        PlaceInitialWindow();
        ApplyPendingIcon();
        _logger.Debug("OnLoad called");
        // Initialize the Vulkan renderer with our window context
        _renderer.Initialize(_window.Size.X, _window.Size.Y, _window);

        // Initialize input
        _inputContext = _window.CreateInput();
        _mouse = _inputContext.Mice[0];
        _mousePosition = _prevMousePosition = _mouse.Position;
        Cursor = _cursor;
        ApplyCursorMode();
        _keyboard = _inputContext.Keyboards[0];

        // Hook up mouse events
        _mouse.MouseMove += OnMouseMove;
        _mouse.Scroll += OnMouseScroll;
        _mouse.MouseDown += OnMouseDown;
        _mouse.MouseUp += OnMouseUp;

        // Hook up keyboard events
        _keyboard.KeyDown += OnKeyDown;
        _keyboard.KeyUp += OnKeyUp;
        _glfw.SetCharCallback((WindowHandle*)_window.Handle, _charCallback);

        _isInitialized = true;
        _logger.Debug("OnLoad completed");
    }

    /// <summary>
    /// Handles frame rendering by executing the GUI draw callback and rendering the result.
    /// </summary>
    /// <param name="deltaTime">The time elapsed since the last render.</param>
    void OnRender(double deltaTime)
    {
        // Make sure we're initialized before rendering
        if (!_isInitialized)
        {
            return;
        }

        // Render our GUI using the Vulkan canvas renderer
        try
        {
            _renderer.Render(canvas => _gui.RenderFrame(canvas, _draw));
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Render exception");
            throw;
        }

        ApplyPendingResize();

        // Reset mouse wheel delta and pressed buttons/keys after frame
        _mouseWheelDelta = 0f;
        _pressedButtons.Clear();
        _pressedKeys.Clear();
    }

    /// <summary>
    /// Handles window resize events by updating renderer dimensions.
    /// </summary>
    /// <param name="newSize">The new window size.</param>
    void OnResize(Vector2D<int> newSize)
    {
        if (!_isInitialized)
        {
            return;
        }

        // Update renderer size
        _renderer.Resize(newSize.X, newSize.Y);
        Pacing.NotifyInput();
    }

    /// <summary>
    /// Handles window closing events by cleaning up resources.
    /// </summary>
    void OnClosing()
    {
        if (!_close.MayClose())
        {
            _window.IsClosing = false;
            return;
        }

        _isInitialized = false;
    }

    void OnMouseMove(IMouse mouse, Vector2 position)
    {
        _prevMousePosition = _mousePosition;
        _mousePosition = position;
        _gui.FrameController?.Input(new GuiInputEvent("move", position));
        _mouseDelta = _mousePosition - _prevMousePosition;
        Pacing.NotifyInput();
    }

    void OnMouseScroll(IMouse mouse, ScrollWheel scrollWheel)
    {
        _mouseWheelDelta = scrollWheel.Y;
        _gui.FrameController?.Input(new GuiInputEvent("scroll", Delta: scrollWheel.Y));
        Pacing.NotifyInput();
    }

    void OnMouseDown(IMouse mouse, Silk.NET.Input.MouseButton button)
    {
        _nativeX11Move &= button != Silk.NET.Input.MouseButton.Left;
        ForwardMouse("press", button);
        _pressedButtons.Add(button);
        _heldButtons.Add(button);
        Pacing.NotifyInput();
    }

    void OnMouseUp(IMouse mouse, Silk.NET.Input.MouseButton button)
    {
        ForwardMouse("release", button);
        _heldButtons.Remove(button);
        if (button == Silk.NET.Input.MouseButton.Left)
        {
            CancelNativeMove();
        }

        Pacing.NotifyInput();
    }

    void ForwardMouse(string kind, Silk.NET.Input.MouseButton button) =>
        _gui.FrameController?.Input(new GuiInputEvent(kind, Code: (int)button));

    void CancelNativeMove()
    {
        if (!_nativeX11Move)
        {
            return;
        }

        _nativeX11Move = false;
        CancelX11Move();
    }

    void CancelX11Move()
    {
        if (NativeX11 is { } x11)
        {
            X11WindowPosition.CancelMove(x11.Display, x11.Window);
        }
    }

    void OnKeyDown(IKeyboard keyboard, Key key, int scanCode)
    {
        _gui.FrameController?.Input(new GuiInputEvent("key-down", Code: (int)key));
        _pressedKeys.Add(key);
        _heldKeys.Add(key);
        Pacing.NotifyInput();
    }

    void OnKeyUp(IKeyboard keyboard, Key key, int scanCode)
    {
        _gui.FrameController?.Input(new GuiInputEvent("key-up", Code: (int)key));
        _heldKeys.Remove(key);
        Pacing.NotifyInput();
    }

    void OnCharInput(WindowHandle* window, uint codepoint)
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
    /// Releases all resources used by the GuiWindow. Safe to call more than once, and it never throws: after a
    /// run loop that faulted the native window cannot be reset, so that failure is logged and the exception that
    /// ended the loop stays the one the caller sees.
    /// </summary>
    public void Dispose()
    {
        if (!_lifecycle.BeginDispose())
        {
            return;
        }

        Teardown("accessibility", () => _accessibility?.Dispose());
        if (_window.IsInitialized)
        {
            Teardown("text input", () => _glfw.SetCharCallback((WindowHandle*)_window.Handle, null));
        }
        Teardown("input", () => _inputContext?.Dispose());
        Teardown("renderer", _renderer.Dispose);
        Teardown("window", _window.Dispose);
        Teardown("text font", _fontText.Dispose);
        Teardown("icon font", _fontIcon.Dispose);
        Teardown("widget icon font", _fontWidgetIcon.Dispose);
        Teardown("appearance monitor", _appearance.Dispose);
        GC.SuppressFinalize(this);
    }

    void ReportSuppressed(string message, Exception exception) => _logger.Warning(exception, "{Message}", message);

    /// <summary>
    /// Shows or hides the window title bar.
    /// </summary>
    /// <param name="show">True to show the title bar; false to hide it.</param>
    public void DrawWindowTitlebar(bool show)
    {
        if (!_window.IsInitialized)
        {
            _window.WindowBorder = BorderFor(show);
            return;
        }

        _glfw.SetWindowAttrib((WindowHandle*)_window.Handle, WindowAttributeSetter.Decorated, show);
        // Native maximization requires a resizable window even when decorations are hidden.
        _glfw.SetWindowAttrib((WindowHandle*)_window.Handle, WindowAttributeSetter.Resizable, true);
    }

    static WindowBorder BorderFor(bool show) => show ? WindowBorder.Resizable : WindowBorder.Hidden;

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
            if (_mouse is not null)
            {
                _mouse.Cursor.StandardCursor = ToStandardCursor(value);
            }
        }
    }

    /// <inheritdoc />
    public bool Visible
    {
        get => _pointerVisible;
        set
        {
            _pointerVisible = value;
            ApplyCursorMode();
        }
    }

    /// <inheritdoc />
    public bool Locked
    {
        get => _pointerLocked;
        set
        {
            _pointerLocked = value;
            ApplyCursorMode();
        }
    }

    /// <inheritdoc />
    public void Warp(Vector2 position)
    {
        if (_mouse is null)
        {
            return;
        }

        _mouse.Position = position;
        _mousePosition = _prevMousePosition = position;
        _mouseDelta = Vector2.Zero;
    }

    /// <summary>GLFW's disabled mode hides the pointer and reports unbounded virtual positions.</summary>
    void ApplyCursorMode()
    {
        if (_mouse is null)
        {
            return;
        }

        _mouse.Cursor.CursorMode = SilkCursorMap.ToCursorMode(_pointerLocked, _pointerVisible);
    }

    static StandardCursor ToStandardCursor(PointerCursor cursor) => SilkCursorMap.ToStandardCursor(cursor);

    #endregion Cursor and pointer

    #region IInputHandler

    /// <summary>
    /// Gets a value indicating whether any key is currently pressed.
    /// </summary>
    public bool IsAnyKeyDown => _heldKeys.Count > 0;

    /// <summary>
    /// Gets the mouse movement delta from the previous frame.
    /// </summary>
    public Vector2 MouseDelta => new(_mouseDelta.X, _mouseDelta.Y);

    /// <summary>
    /// Gets the current mouse position, as last reported by the platform. Reading it never queries the window
    /// system, which on X11 costs a server round-trip per read.
    /// </summary>
    public Vector2 MousePosition => _mousePosition;

    /// <summary>
    /// Gets the mouse wheel scroll delta.
    /// </summary>
    public float MouseWheelDelta => _mouseWheelDelta;

    /// <summary>
    /// Gets the previous mouse position.
    /// </summary>
    public Vector2 PrevMousePosition => new(_prevMousePosition.X, _prevMousePosition.Y);

    /// <summary>
    /// Determines whether the specified key was just pressed this frame.
    /// </summary>
    /// <param name="keyboardKey">The key to check.</param>
    /// <returns>True if the key was just pressed; otherwise, false.</returns>
    public bool IsKeyPressed(KeyboardKey keyboardKey) =>
        _pressedKeys.Contains((Key)(int)keyboardKey);

    /// <summary>
    /// Determines whether the specified key is currently held down.
    /// </summary>
    /// <param name="keyboardKey">The key to check.</param>
    /// <returns>True if the key is held down; otherwise, false.</returns>
    public bool IsKeyDown(KeyboardKey keyboardKey) =>
        _heldKeys.Contains((Key)(int)keyboardKey);

    /// <summary>
    /// Determines whether the specified key is currently up (not pressed).
    /// </summary>
    /// <param name="keyboardKey">The key to check.</param>
    /// <returns>True if the key is up; otherwise, false.</returns>
    public bool IsKeyUp(KeyboardKey keyboardKey) =>
        !_heldKeys.Contains((Key)(int)keyboardKey) &&
        !_pressedKeys.Contains((Key)(int)keyboardKey);

    /// <summary>
    /// Determines whether the specified mouse button was just pressed this frame.
    /// </summary>
    /// <param name="button">The mouse button to check.</param>
    /// <returns>True if the button was just pressed; otherwise, false.</returns>
    public bool IsMouseButtonPressed(MouseButton button) =>
        _pressedButtons.Contains((Silk.NET.Input.MouseButton)(int)button);

    /// <summary>
    /// Determines whether the specified mouse button is currently held down.
    /// </summary>
    /// <param name="button">The mouse button to check.</param>
    /// <returns>True if the button is held down; otherwise, false.</returns>
    public bool IsMouseButtonDown(MouseButton button) =>
        _heldButtons.Contains((Silk.NET.Input.MouseButton)(int)button);

    /// <summary>
    /// Determines whether the specified mouse button is currently up (not pressed).
    /// </summary>
    /// <param name="button">The mouse button to check.</param>
    /// <returns>True if the button is up; otherwise, false.</returns>
    public bool IsMouseButtonUp(MouseButton button) =>
        !_heldButtons.Contains((Silk.NET.Input.MouseButton)(int)button) &&
        !_pressedButtons.Contains((Silk.NET.Input.MouseButton)(int)button);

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
    public string GetClipboardText()
    {
        try
        {
            return _glfw.GetClipboardString((WindowHandle*)_window.Handle) ?? "";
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
            _glfw.SetClipboardString((WindowHandle*)_window.Handle, text);
        }
        catch
        {
            // Ignore clipboard errors
        }
    }

    #endregion IInputHandler
}
