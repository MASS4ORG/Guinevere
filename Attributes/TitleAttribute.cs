namespace MASS4.Attributes;

/// <summary>
/// A heading drawn above a field or a <c>[Button]</c> method, optionally with a subtitle and a separating line.
/// Title and subtitle may name a <c>$member</c> that supplies the text.
/// </summary>
/// <param name="title">The heading text.</param>
/// <param name="subtitle">Smaller text under the heading, or null.</param>
/// <param name="bold">Whether the heading is bold.</param>
/// <param name="horizontalLine">Whether a line separates the heading from the field.</param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method)]
public sealed class TitleAttribute(string title, string? subtitle = null, bool bold = true,
    bool horizontalLine = true) : Attribute
{
    /// <summary>Creates a title with an explicit alignment, in Odin's argument order.</summary>
    /// <param name="title">The heading text.</param>
    /// <param name="subtitle">Smaller text under the heading, or null.</param>
    /// <param name="titleAlignment">Where the title and subtitle sit.</param>
    /// <param name="horizontalLine">Whether a line separates the heading from the field.</param>
    /// <param name="bold">Whether the heading is bold.</param>
    public TitleAttribute(string title, string? subtitle, TitleAlignments titleAlignment, bool horizontalLine = true,
        bool bold = true) : this(title, subtitle, bold, horizontalLine) => TitleAlignment = titleAlignment;

    /// <summary>The heading text.</summary>
    public string Title { get; } = title;

    /// <summary>Smaller text under the heading, or null.</summary>
    public string? Subtitle { get; } = subtitle;

    /// <summary>Whether the heading is bold.</summary>
    public bool Bold { get; } = bold;

    /// <summary>Whether a line separates the heading from the field.</summary>
    public bool HorizontalLine { get; } = horizontalLine;

    /// <summary>Where the title and subtitle sit.</summary>
    public TitleAlignments TitleAlignment { get; set; }
}
