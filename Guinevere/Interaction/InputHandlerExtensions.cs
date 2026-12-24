namespace Guinevere;

/// <summary>Common input handler queries.</summary>
public static class InputHandlerExtensions
{
    /// <summary>Returns whether either Enter key was pressed.</summary>
    public static bool IsEnterPressed(this IInputHandler input) =>
        input.IsKeyPressed(KeyboardKey.Enter) || input.IsKeyPressed(KeyboardKey.KeyPadEnter);
}
