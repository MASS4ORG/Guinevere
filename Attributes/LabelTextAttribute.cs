namespace MASS4.Attributes;

/// <summary>Overrides the display label of a form field.</summary>
/// <param name="text">The label to display.</param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class LabelTextAttribute(string text) : Attribute
{
    /// <summary>The label to display.</summary>
    public string Text { get; } = text;
}
