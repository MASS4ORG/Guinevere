namespace MASS4.Attributes;

/// <summary>Places a member in a titled region drawn like Odin's: a title, an optional subtitle and a line, without a
/// border.</summary>
/// <param name="name">The shared group name and heading, or a member name prefixed with <c>$</c>.</param>
/// <param name="subtitle">The text under the title, or a member name prefixed with <c>$</c>; null shows none.</param>
/// <param name="alignment">Where the title and subtitle sit.</param>
/// <param name="horizontalLine">Whether a line is drawn under the title.</param>
/// <param name="boldTitle">Whether the title is bold.</param>
/// <param name="indent">Whether the members are indented by one level.</param>
/// <param name="order">The group's position among its siblings, lower first; NaN keeps it at its first member.</param>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method, AllowMultiple = true)]
public sealed class TitleGroupAttribute(string name, string? subtitle = null,
    TitleAlignments alignment = TitleAlignments.Left, bool horizontalLine = true, bool boldTitle = true, bool indent = false, float order = float.NaN)
    : PropertyGroupAttribute(order)
{
    /// <summary>The heading text or a member reference prefixed with <c>$</c>.</summary>
    public string Name { get; } = string.IsNullOrWhiteSpace(name)
        ? throw new ArgumentException("A title is required.", nameof(name))
        : name;

    /// <inheritdoc />
    public override string GroupID => Name;

    /// <summary>The text under the title, or a member reference prefixed with <c>$</c>; null shows none.</summary>
    public string? Subtitle { get; set; } = string.IsNullOrWhiteSpace(subtitle) ? null : subtitle;

    /// <summary>Where the title and subtitle sit.</summary>
    public TitleAlignments Alignment { get; set; } = alignment;

    /// <summary>Whether a line is drawn under the title.</summary>
    public bool HorizontalLine { get; set; } = horizontalLine;

    /// <summary>Whether the title is bold.</summary>
    public bool BoldTitle { get; set; } = boldTitle;

    /// <summary>Whether the members are indented by one level.</summary>
    public bool Indent { get; set; } = indent;
}
