namespace Autoformers;

/// <summary>
/// A button the inspector draws to run an action on the inspected object — the editor half of a
/// <c>[Button]</c> method, the way Odin lets a tool run straight from a scriptable object's members.
/// </summary>
/// <param name="Label">The text the button shows.</param>
/// <param name="Invoke">Runs the annotated method on the form's target.</param>
/// <param name="CanInvoke">Whether the action can run in the current context.</param>
public sealed record Button(string Label, Action Invoke, Func<bool>? CanInvoke = null)
{
    /// <summary>Typed values edited inline before this action runs.</summary>
    public IReadOnlyList<FormField> Arguments { get; init; } = [];

    /// <summary>The optional glyph from the button attribute.</summary>
    public string? Icon { get; init; }

    /// <summary>The presentation size from the button attribute.</summary>
    public ButtonSize Size { get; init; }

    /// <summary>The height in pixels from the button attribute; 0 takes the height of <see cref="Size"/>.</summary>
    public int Height { get; init; }

    /// <summary>Whether the button fills the row; null takes the enclosing button group's setting.</summary>
    public bool? Stretch { get; init; }

    /// <summary>Where a non-stretching button sits, 0 to 1; null takes the enclosing button group's setting.</summary>
    public float? ButtonAlignment { get; init; }

    /// <summary>The icon side; null takes the enclosing button group's setting.</summary>
    public IconAlignment? IconAlignment { get; init; }

    /// <summary>How the parameter editors are framed.</summary>
    public ButtonStyle Style { get; init; }

    /// <summary>Whether the parameter box or foldout starts open.</summary>
    public bool Expanded { get; init; } = true;

    /// <summary>Whether the parameter editors are drawn; false runs with the kept or default values.</summary>
    public bool DisplayParameters { get; init; } = true;

    /// <summary>The <c>[SetOrder]</c> priority that sorts this action among the fields.</summary>
    public int Priority { get; init; }

    /// <summary>A color name, hex value or <c>$member</c> for the button surface; null keeps the stylesheet's.</summary>
    public string? ButtonColor { get; init; }

    /// <summary>A color name, hex value or <c>$member</c> for the label; null keeps the stylesheet's.</summary>
    public string? TextColor { get; init; }

    /// <summary>A color name, hex value or <c>$member</c> for the icon; null keeps the label color.</summary>
    public string? IconColor { get; init; }

    /// <summary>The declared type of the value the method returns and the form shows; null when none is shown.</summary>
    public Type? ResultType { get; init; }

    /// <summary>Whether the method has returned a value for this owner, so the result is drawn.</summary>
    public bool HasResult => Result?.Has == true;

    /// <summary>The last value the method returned, or null before it has returned one.</summary>
    public object? LastResult => Result?.Value;

    internal ButtonResult? Result { get; init; }

    /// <summary>The <c>[GUIColor]</c> that tints this action's control, when the method has one.</summary>
    public GuiColorAttribute? Tint { get; init; }

    /// <summary>The owner field that resolves a color member named by <see cref="Tint"/>.</summary>
    public FormField? TintOwner { get; init; }

    /// <summary>The <c>[Title]</c>, <c>[InfoBox]</c> and <c>[PropertySpace]</c> attributes drawn around this action.</summary>
    public IReadOnlyList<Attribute> Decorators { get; init; } = [];

    /// <summary>The owner field that resolves <c>$member</c> texts and conditions of <see cref="Decorators"/>.</summary>
    public FormField? DecoratorOwner { get; init; }

    /// <summary>The optional layout group that contains this action.</summary>
    public string? GroupName { get; init; }

    /// <summary>A field of the action's owner that resolves <c>$member</c> references of its groups.</summary>
    internal FormField? Owner { get; init; }

    internal IReadOnlyList<Attribute> GroupAttributes { get; init; } = [];

    /// <summary>A stable action identity within the target's form.</summary>
    public string? Identity { get; init; }

    /// <summary>The optional live rule that hides the action; null always shows it.</summary>
    public Func<bool>? CanShow { get; init; }

    /// <summary>Whether the action is drawn in the current context.</summary>
    public bool IsVisible => CanShow?.Invoke() ?? true;

    /// <summary>Whether the action is currently available.</summary>
    public bool IsEnabled => CanInvoke?.Invoke() ?? true;
}

/// <summary>The last value a button's method returned, kept per owner so it survives rebuilding the form.</summary>
sealed class ButtonResult
{
    /// <summary>Whether the method has returned a value yet.</summary>
    public bool Has { get; set; }

    /// <summary>The last returned value.</summary>
    public object? Value { get; set; }
}
