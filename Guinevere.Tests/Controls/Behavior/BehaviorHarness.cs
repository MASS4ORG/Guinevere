using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Controls.Behavior;

/// <summary>
/// Runs two-pass frames over a scripted pointer and keyboard so headless overlay behaviors can be driven without
/// any Excalibur control: each frame builds a host node and hands the content the gui in both passes.
/// </summary>
sealed class BehaviorHarness
{
    const int Width = 400;
    const int Height = 300;

    readonly SKSurface _surface = SKSurface.Create(new SKImageInfo(Width, Height));
    readonly IInputHandler _input = Substitute.For<IInputHandler>();

    public BehaviorHarness()
    {
        var gui = new TestableGui { Input = _input };
        gui.SetScreenRect(Width, Height);
        Gui = gui;
        Mouse = new Vector2(-100, -100);
        _input.GetTypedCharacters().Returns(string.Empty);
        _input.MousePosition.Returns(_ => Mouse);
        _input.PrevMousePosition.Returns(_ => Mouse);
        _input.IsMouseButtonPressed(Arg.Any<MouseButton>()).Returns(call => Pressed.Contains(call.Arg<MouseButton>()));
        _input.IsKeyPressed(Arg.Any<KeyboardKey>()).Returns(call => Keys.Contains(call.Arg<KeyboardKey>()));
    }

    public Gui Gui { get; }

    public Vector2 Mouse { get; set; }

    public HashSet<MouseButton> Pressed { get; } = [];

    public HashSet<KeyboardKey> Keys { get; } = [];

    /// <summary>Runs one frame, invoking <paramref name="content"/> inside a host node in both passes.</summary>
    public void Frame(Action<Gui> content, float seconds = 0.016f)
    {
        Gui.Time.Update(seconds);
        Gui.SetStage(Pass.Pass1Build);
        Gui.BeginFrame(_surface.Canvas);
        Build(content);
        Gui.CalculateLayout();
        Gui.SetStage(Pass.Pass2Render);
        Build(content);
        Gui.Render();
        Gui.EndFrame();
    }

    /// <summary>Wraps <paramref name="action"/> so it runs only in the render pass.</summary>
    public static Action<Gui> RenderPass(Action<Gui> action) => gui =>
    {
        if (gui.Pass == Pass.Pass2Render)
        {
            action(gui);
        }
    };

    /// <summary>Wraps <paramref name="action"/> so it runs only in the build pass.</summary>
    public static Action<Gui> BuildPass(Action<Gui> action) => gui =>
    {
        if (gui.Pass == Pass.Pass1Build)
        {
            action(gui);
        }
    };

    void Build(Action<Gui> content)
    {
        using (Gui.Node().Enter())
        {
            content(Gui);
        }
    }
}
