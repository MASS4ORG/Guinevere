namespace MASS4.Attributes;

/// <summary>Adds a short unit or qualifier after a form value.</summary>
/// <param name="text">The suffix to display.</param>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = true)]
public sealed class SuffixLabelAttribute(string text) : Attribute
{
    /// <summary>The text displayed after the value.</summary>
    public string Text { get; } = string.IsNullOrWhiteSpace(text)
        ? throw new ArgumentException("A suffix label is required.", nameof(text))
        : text;
}
