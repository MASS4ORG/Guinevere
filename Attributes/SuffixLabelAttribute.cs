namespace MASS4.Attributes;

/// <summary>
/// Adds a short unit, qualifier or glyph after a form value; the text may name a <c>$member</c> that supplies it.
/// </summary>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = true)]
public sealed class SuffixLabelAttribute : Attribute
{
    /// <summary>Creates a text suffix.</summary>
    /// <param name="text">The suffix to display.</param>
    /// <param name="overlay">Whether to place the suffix over the editor's right edge.</param>
    public SuffixLabelAttribute(string text, bool overlay = false)
    {
        Text = string.IsNullOrWhiteSpace(text)
            ? throw new ArgumentException("A suffix label is required.", nameof(text))
            : text;
        Overlay = overlay;
    }

    /// <summary>Creates a suffix with a glyph drawn before the text; the text may be empty for a glyph alone.</summary>
    /// <param name="text">The suffix to display; empty shows only the glyph.</param>
    /// <param name="icon">The glyph drawn before the text.</param>
    /// <param name="overlay">Whether to place the suffix over the editor's right edge.</param>
    public SuffixLabelAttribute(string text, string icon, bool overlay = false)
    {
        if (string.IsNullOrWhiteSpace(icon) && string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("A suffix label needs text or an icon.", nameof(icon));
        }

        Text = text ?? string.Empty;
        Icon = string.IsNullOrWhiteSpace(icon) ? null : icon;
        Overlay = overlay;
    }

    /// <summary>The text displayed after the value; empty when only the glyph is shown.</summary>
    public string Text { get; }

    /// <summary>Whether the suffix is drawn over the value editor.</summary>
    public bool Overlay { get; }

    /// <summary>A glyph drawn before the text, or by itself when the text is empty.</summary>
    public string? Icon { get; }

    /// <summary>The icon color as hex, RGB(A) or a color name; null uses the suffix color.</summary>
    public string? IconColor { get; set; }
}
