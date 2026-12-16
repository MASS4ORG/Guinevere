namespace MASS4.Attributes;

/// <summary>
/// Marks a public or non-public, instance or static method to be shown in the inspector as a clickable button.
/// Pressing it invokes the method on the inspected object.
/// </summary>
/// <remarks>
/// Parameters are edited inline using their declared types. The label defaults to the method's humanized name, and
/// a label starting with <c>$</c> reads the named owner member each frame.
/// </remarks>
[AttributeUsage(AttributeTargets.Method, Inherited = true)]
public sealed class ButtonAttribute : Attribute
{
    float? _alignment;
    IconAlignment? _iconAlignment;
    bool? _stretch;

    /// <summary>Uses the humanized method name as the button label.</summary>
    public ButtonAttribute() { }

    /// <summary>Uses an explicit button label, or an empty label for an icon-only button.</summary>
    public ButtonAttribute(string label) => Label = label;

    /// <summary>Uses the humanized method name and a preset size.</summary>
    public ButtonAttribute(ButtonSize size) => Size = size;

    /// <summary>Uses the humanized method name, a preset size and a parameter style.</summary>
    public ButtonAttribute(ButtonSize size, ButtonStyle parameterBtnStyle)
    {
        Size = size;
        Style = parameterBtnStyle;
    }

    /// <summary>Uses the humanized method name and a parameter style.</summary>
    public ButtonAttribute(ButtonStyle parameterBtnStyle) => Style = parameterBtnStyle;

    /// <summary>Uses the humanized method name and a height in pixels.</summary>
    public ButtonAttribute(int buttonSize) => ButtonHeight = buttonSize;

    /// <summary>Uses the humanized method name, a height in pixels and a parameter style.</summary>
    public ButtonAttribute(int buttonSize, ButtonStyle parameterBtnStyle)
    {
        ButtonHeight = buttonSize;
        Style = parameterBtnStyle;
    }

    /// <summary>Uses an explicit label and a preset size.</summary>
    public ButtonAttribute(string label, ButtonSize size)
    {
        Label = label;
        Size = size;
    }

    /// <summary>Uses an explicit label, a preset size and a parameter style.</summary>
    public ButtonAttribute(string label, ButtonSize size, ButtonStyle parameterBtnStyle)
    {
        Label = label;
        Size = size;
        Style = parameterBtnStyle;
    }

    /// <summary>Uses an explicit label and a parameter style.</summary>
    public ButtonAttribute(string label, ButtonStyle parameterBtnStyle)
    {
        Label = label;
        Style = parameterBtnStyle;
    }

    /// <summary>Uses an explicit label and a height in pixels.</summary>
    public ButtonAttribute(string label, int buttonSize)
    {
        Label = label;
        ButtonHeight = buttonSize;
    }

    /// <summary>Uses an explicit label, a height in pixels and a parameter style.</summary>
    public ButtonAttribute(string label, int buttonSize, ButtonStyle parameterBtnStyle)
    {
        Label = label;
        ButtonHeight = buttonSize;
        Style = parameterBtnStyle;
    }

    /// <summary>The optional button label; null uses the humanized method name.</summary>
    public string? Label { get; }

    /// <summary>An optional glyph shown with the label, or by itself when <see cref="Label"/> is empty.</summary>
    public string? Icon { get; set; }

    /// <summary>The optional presentation size class consumed by the form stylesheet.</summary>
    public ButtonSize Size { get; set; }

    /// <summary>The button height in pixels; 0 or less takes the height of <see cref="Size"/>.</summary>
    public int ButtonHeight { get; set; }

    /// <summary>How the parameters of a method that takes some are framed.</summary>
    public ButtonStyle Style { get; set; }

    /// <summary>
    /// Whether the parameter box or foldout starts open. It defaults to true, so a parameterized button shows its
    /// editors as before; Odin starts a foldout closed.
    /// </summary>
    public bool Expanded { get; set; } = true;

    /// <summary>Whether the parameter editors are shown; false invokes with the kept or default values.</summary>
    public bool DisplayParameters { get; set; } = true;

    /// <summary>Whether the last value a method returned is shown under the button.</summary>
    public bool DrawResult { get; set; } = true;

    /// <summary>Accepted for Odin parity; every click notifies the form's mutation notifier either way.</summary>
    public bool DirtyOnClick { get; set; } = true;

    /// <summary>Whether the button fills the row width; false sizes it to its content.</summary>
    public bool Stretch
    {
        get => _stretch ?? true;
        set => _stretch = value;
    }

    /// <summary>Where a button that does not stretch sits, from 0 (left) to 1 (right).</summary>
    public float ButtonAlignment
    {
        get => _alignment ?? 0.5f;
        set => _alignment = value;
    }

    /// <summary>Where the icon sits relative to the text.</summary>
    public IconAlignment IconAlignment
    {
        get => _iconAlignment ?? IconAlignment.LeftOfText;
        set => _iconAlignment = value;
    }

    /// <summary>Whether <see cref="ButtonHeight"/> was set; a button group's height applies otherwise.</summary>
    public bool HasDefinedButtonHeight => ButtonHeight > 0;

    /// <summary>Whether <see cref="Stretch"/> was set; a button group's setting applies otherwise.</summary>
    public bool HasDefinedStretch => _stretch.HasValue;

    /// <summary>Whether <see cref="ButtonAlignment"/> was set; a button group's setting applies otherwise.</summary>
    public bool HasDefinedButtonAlignment => _alignment.HasValue;

    /// <summary>Whether <see cref="IconAlignment"/> was set; a button group's setting applies otherwise.</summary>
    public bool HasDefinedButtonIconAlignment => _iconAlignment.HasValue;

    /// <summary>Whether <see cref="Icon"/> was set.</summary>
    public bool HasDefinedIcon => Icon is not null;
}

/// <summary>Presentation sizes available to buttons in an inspector.</summary>
public enum ButtonSize
{
    /// <summary>Uses the default form row height and font size.</summary>
    Regular,

    /// <summary>Uses a compact height and font size.</summary>
    Small,

    /// <summary>Uses a taller height and larger font size.</summary>
    Large,

    /// <summary>Uses a height between regular and large.</summary>
    Medium,

    /// <summary>Uses a very tall height and a large font size.</summary>
    Gigantic
}

/// <summary>How the parameters of a <c>[Button]</c> method are framed around its button.</summary>
public enum ButtonStyle
{
    /// <summary>The parameters sit in a compact box above the button.</summary>
    CompactBox,

    /// <summary>The parameters fold under a foldout beside the button.</summary>
    FoldoutButton,

    /// <summary>The parameters sit in a framed box with a heading and the button below.</summary>
    Box
}
