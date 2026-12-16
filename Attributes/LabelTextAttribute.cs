namespace MASS4.Attributes;

/// <summary>Overrides the display label of a form field; the text may name a <c>$member</c> that supplies it.</summary>
/// <param name="text">The label to display.</param>
/// <param name="nicifyText">Whether the resolved text is formatted as a human-readable label.</param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class LabelTextAttribute(string text, bool nicifyText = false) : Attribute
{
    /// <summary>Creates a label with a glyph drawn before the text.</summary>
    /// <param name="text">The label to display; empty shows only the glyph.</param>
    /// <param name="icon">The glyph drawn before the text.</param>
    /// <param name="nicifyText">Whether the resolved text is formatted as a human-readable label.</param>
    public LabelTextAttribute(string text, string icon, bool nicifyText = false) : this(text, nicifyText) =>
        Icon = icon;

    /// <summary>Creates a label with a glyph drawn before the text, in Odin's argument order.</summary>
    /// <param name="text">The label to display; empty shows only the glyph.</param>
    /// <param name="nicifyText">Whether the resolved text is formatted as a human-readable label.</param>
    /// <param name="icon">The glyph drawn before the text.</param>
    public LabelTextAttribute(string text, bool nicifyText, string icon) : this(text, nicifyText) => Icon = icon;

    /// <summary>The label to display.</summary>
    public string Text { get; } = text;

    /// <summary>Whether resolved text should be formatted as a human-readable label.</summary>
    public bool NicifyText { get; } = nicifyText;

    /// <summary>A glyph drawn before the label text, or by itself when the text is empty.</summary>
    public string? Icon { get; set; }

    /// <summary>The icon color as hex, RGB(A) or a color name; null uses the label color.</summary>
    public string? IconColor { get; set; }
}
