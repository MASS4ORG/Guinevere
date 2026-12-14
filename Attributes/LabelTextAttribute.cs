namespace MASS4.Attributes;

/// <summary>Overrides the display label of a form field.</summary>
/// <param name="text">The label to display.</param>
/// <param name="nicifyText">Whether the resolved text is formatted as a human-readable label.</param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class LabelTextAttribute(string text, bool nicifyText = false) : Attribute
{
    /// <summary>The label to display.</summary>
    public string Text { get; } = text;

    /// <summary>Whether resolved text should be formatted as a human-readable label.</summary>
    public bool NicifyText { get; } = nicifyText;
}
