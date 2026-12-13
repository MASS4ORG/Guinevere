namespace MASS4.Attributes;

/// <summary>Displays styled text above a field.</summary>
public sealed class DecoratorAttribute(string text) : Attribute
{
    /// <summary>The text to display.</summary>
    public string Text { get; } = text;
}
