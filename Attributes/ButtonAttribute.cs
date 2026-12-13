namespace MASS4.Attributes;

/// <summary>
/// Marks a public instance method to be shown in the inspector as a clickable button. Pressing it
/// invokes the method on the inspected object.
/// </summary>
/// <remarks>
/// Parameters are edited inline using their declared types. The label defaults to the method's humanized name.
/// </remarks>
[AttributeUsage(AttributeTargets.Method, Inherited = true)]
public sealed class ButtonAttribute : Attribute
{
    /// <summary>Uses the humanized method name as the button label.</summary>
    public ButtonAttribute() { }

    /// <summary>Uses an explicit button label, or an empty label for an icon-only button.</summary>
    public ButtonAttribute(string label) => Label = label;

    /// <summary>The optional button label; null uses the humanized method name.</summary>
    public string? Label { get; }

    /// <summary>An optional glyph shown before the label, or by itself when <see cref="Label"/> is empty.</summary>
    public string? Icon { get; set; }

    /// <summary>The optional presentation size class consumed by the form stylesheet.</summary>
    public ButtonSize Size { get; set; }
}

/// <summary>Presentation sizes available to buttons in an inspector.</summary>
public enum ButtonSize
{
    /// <summary>Uses the default form row height and font size.</summary>
    Regular,

    /// <summary>Uses a compact height and font size.</summary>
    Small,

    /// <summary>Uses a taller height and larger font size.</summary>
    Large
}
