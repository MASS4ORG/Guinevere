namespace MASS4.Attributes;

/// <summary>
/// Adds a button beside a field that invokes an owner method. The method takes no argument, or the field's value;
/// a method that returns the field's type assigns its result to the field.
/// </summary>
/// <remarks>
/// Odin's icon overload <c>(action, icon, label)</c> is not offered: an icon is a glyph string here, which would
/// collide with <c>(action, label)</c>, so it is the settable <see cref="Icon"/>.
/// </remarks>
[PublicAPI]
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = true, Inherited = true)]
public sealed class InlineButtonAttribute(string actionName, string? label = null) : Attribute
{
    /// <summary>The name of the instance method to invoke.</summary>
    public string ActionName { get; } = actionName;

    /// <summary>The button label, or null to use the humanized action name.</summary>
    public string? Label { get; } = label;

    /// <summary>The optional icon shown on the button.</summary>
    public string? Icon { get; set; }

    /// <summary>Where the icon sits relative to the label.</summary>
    public IconAlignment IconAlignment { get; set; }

    /// <summary>The name of an owner bool member that shows the button while true; null always shows it.</summary>
    public string? ShowIf { get; set; }

    /// <summary>A color name, hex value or <c>$member</c> that tints the button; null keeps the default.</summary>
    public string? ButtonColor { get; set; }

    /// <summary>A color name, hex value or <c>$member</c> for the label; null keeps the default.</summary>
    public string? TextColor { get; set; }

    /// <summary>A color name, hex value or <c>$member</c> for the icon; null keeps the label color.</summary>
    public string? IconColor { get; set; }
}
