using System.Globalization;

namespace Guinevere;

/// <summary>
/// The edit and commit model of a numeric text field: an invariant-culture text buffer that commits on Enter or focus
/// loss, falls back to the previous value on invalid text, clamps to a range, and selects by click count.
/// </summary>
public sealed class NumberFieldBehavior
{
    bool _captured;
    int _clickCount;

    /// <summary>The text being edited, which shows the formatted value until the user types.</summary>
    public TextEditState Buffer { get; } = new("0");

    /// <summary>Whether a valid number was committed since <see cref="BeginFrame"/>.</summary>
    public bool Committed { get; private set; }

    /// <summary>Orders a range so that <paramref name="min"/> never exceeds <paramref name="max"/>.</summary>
    public static (double Min, double Max) Order(double min, double max) => max < min ? (max, min) : (min, max);

    /// <summary>Parses finite invariant-culture number text, ignoring surrounding whitespace.</summary>
    /// <returns>Whether the text holds a finite number.</returns>
    public static bool TryParse(string? text, out double number) =>
        double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out number)
        && double.IsFinite(number);

    /// <summary>Formats a number with the invariant culture, for example with <c>0.##</c>.</summary>
    public static string Format(double value, string format) => value.ToString(format, CultureInfo.InvariantCulture);

    /// <summary>Clears <see cref="Committed"/> at the start of the render pass.</summary>
    public void BeginFrame(Gui gui)
    {
        if (gui.Pass == Pass.Pass2Render)
        {
            Committed = false;
        }
    }

    /// <summary>
    /// Shows <paramref name="value"/> in the buffer, formatted, when it differs from the last value shown; a mixed
    /// value shows empty text.
    /// </summary>
    public void Sync(double value, string format, bool mixed)
    {
        var formatted = mixed ? "" : Format(value, format);
        if (!string.Equals(Buffer.External, formatted, StringComparison.Ordinal))
        {
            Buffer.Text = formatted;
            Buffer.External = formatted;
            Buffer.MoveTo(formatted.Length, extend: false);
        }
    }

    /// <summary>
    /// Applies this frame's pointer and keyboard input to the field in the current node: a click places the caret or
    /// selects by click count, Enter or losing focus commits. Render pass only.
    /// </summary>
    /// <returns>The value after any commit, clamped when the field is disabled.</returns>
    public double Update(Gui gui, InteractableElement interactable, double value, double min, double max,
        string format, float fontSize, bool enabled)
    {
        if (gui.Pass != Pass.Pass2Render)
        {
            return value;
        }

        if (!enabled)
        {
            Buffer.IsFocused = false;
            _captured = false;
            return Math.Clamp(value, min, max);
        }

        gui.RegisterFocusable(canReceiveFocus: true, isInteractable: true);
        gui.Focus.RegisterTextInput(gui.CurrentNode.Id);
        var hasFocus = gui.HasFocus();
        HandlePointer(gui, interactable, fontSize);
        var wasEditing = Buffer.IsFocused;
        Buffer.IsFocused = hasFocus;
        if (hasFocus)
        {
            return ProcessFocused(gui, value, min, max, format);
        }

        return wasEditing ? Commit(value, min, max, format) : value;
    }

    /// <summary>
    /// Commits the buffer: valid text becomes the clamped number and sets <see cref="Committed"/>, anything else keeps
    /// <paramref name="fallback"/>. The buffer is rewritten with the formatted result.
    /// </summary>
    /// <returns>The committed value, clamped into [<paramref name="min"/>, <paramref name="max"/>].</returns>
    public double Commit(double fallback, double min, double max, string format)
    {
        var valid = TryParse(Buffer.Text, out var number);
        Committed = valid;
        var parsed = Math.Clamp(valid ? number : fallback, min, max);
        Buffer.SetValue(Format(parsed, format));
        return parsed;
    }

    /// <summary>Selects by click count: all text for three, the word at <paramref name="position"/> for two.</summary>
    public void SelectByClicks(int clicks, int position)
    {
        if (clicks >= 3)
        {
            Buffer.SelectAll();
        }
        else if (clicks == 2)
        {
            var (start, end) = TextEditor.WordAt(Buffer.Text, position);
            Buffer.MoveTo(start, extend: false);
            Buffer.MoveTo(end, extend: true);
        }
        else
        {
            Buffer.MoveTo(position, extend: false);
        }
    }

    double ProcessFocused(Gui gui, double value, double min, double max, string format)
    {
        if (!gui.Input.IsKeyPressed(KeyboardKey.Enter) && !gui.Input.IsKeyPressed(KeyboardKey.KeyPadEnter))
        {
            TextEditor.ProcessKeyboard(gui, Buffer);
            return value;
        }

        var committed = Commit(value, min, max, format);
        Buffer.IsFocused = false;
        gui.ClearFocus();
        return committed;
    }

    void HandlePointer(Gui gui, InteractableElement interactable, float fontSize)
    {
        if (interactable.OnClick(out var clicks))
        {
            _captured = true;
            _clickCount = clicks;
        }

        if (!_captured || gui.Input.IsMouseButtonDown(MouseButton.Left))
        {
            return;
        }

        gui.RequestFocus(FocusReason.Mouse);
        var at = TextEditor.PositionAt(gui, gui.LocalMousePosition, gui.CurrentNode.InnerRect, Buffer.Text, fontSize);
        SelectByClicks(_clickCount, at);
        Buffer.BlinkTimer = 0f;
        _captured = false;
    }
}
