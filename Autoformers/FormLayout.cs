namespace Autoformers;

/// <summary>Describes the kind of presentation group in a GUI-free form layout.</summary>
[PublicAPI]
public enum FormGroupKind
{
    /// <summary>A titled, always-open container.</summary>
    Box,

    /// <summary>A collapsible container.</summary>
    Foldout,
    /// <summary>A set of pages with one selected page visible; its items are <see cref="TabPage"/> groups.</summary>
    Tab,

    /// <summary>One page of a <see cref="Tab"/> group, named by its tab.</summary>
    TabPage,
    /// <summary>A horizontal row of fields.</summary>
    Horizontal,
    /// <summary>A vertical stack of fields.</summary>
    Vertical,
    /// <summary>A vertical column within a column layout.</summary>
    Column,
    /// <summary>A titled region.</summary>
    Title,
    /// <summary>A region controlled by a boolean member.</summary>
    Toggle,
    /// <summary>A row of actions.</summary>
    Button
}

/// <summary>A field or nested group in its section's ordered presentation tree.</summary>
/// <param name="Field">The field when this item is a leaf.</param>
/// <param name="Group">The group when this item contains child items.</param>
[PublicAPI]
public sealed record FormLayoutItem(FormField? Field, FormGroup? Group)
{
    /// <summary>The action when this item is a button leaf.</summary>
    public Button? Button { get; init; }

    /// <summary>The width, margins, padding and bounds this item's own attribute sets for its cell when its parent is
    /// a horizontal group; the default draws an unconfigured cell.</summary>
    public FormCellStyle Cell { get; init; } = FormCellStyle.Default;
}

/// <summary>A named presentation group and its ordered fields or child groups.</summary>
/// <param name="Kind">The group's presentation behavior.</param>
/// <param name="Name">The heading or dynamic title reference.</param>
/// <param name="Expanded">Whether a foldout starts open.</param>
/// <param name="FirstFieldIndex">The stable section field index used to anchor its identity.</param>
/// <param name="Items">The ordered fields and child groups.</param>
[PublicAPI]
public sealed record FormGroup(FormGroupKind Kind, string Name, bool Expanded, int FirstFieldIndex,
    IReadOnlyList<FormLayoutItem> Items)
{
    /// <summary>The label, gap and visibility settings merged from every declaration of the group.</summary>
    public FormGroupStyle Style { get; init; } = FormGroupStyle.Default;
}

/// <summary>The size of one member's cell in a horizontal group, read from that member's own attribute. Sizes use
/// Odin's units: 0 is unset, 0 to 1 is a fraction of the row, larger values are pixels.</summary>
/// <param name="Width">The cell width; 0 shares the remaining space.</param>
/// <param name="MarginLeft">The left margin.</param>
/// <param name="MarginRight">The right margin.</param>
/// <param name="PaddingLeft">The left padding.</param>
/// <param name="PaddingRight">The right padding.</param>
/// <param name="MinWidth">The minimum width; 0 sets none.</param>
/// <param name="MaxWidth">The maximum width; 0 sets none.</param>
[PublicAPI]
public sealed record FormCellStyle(float Width = 0f, float MarginLeft = 0f, float MarginRight = 0f,
    float PaddingLeft = 0f, float PaddingRight = 0f, float MinWidth = 0f, float MaxWidth = 0f)
{
    /// <summary>The settings of a cell that declares none.</summary>
    public static FormCellStyle Default { get; } = new();
}

/// <summary>Presentation settings of a group, merged from its attributes; the defaults keep it unconfigured.</summary>
/// <param name="ShowLabel">Whether a box draws its heading.</param>
/// <param name="CenterLabel">Whether a box centers its heading.</param>
/// <param name="Gap">The space between a horizontal group's members: 0 to 1 is a fraction of the row, larger is
/// pixels.</param>
/// <param name="Title">The heading text; null draws the group name for a box and no heading for a horizontal group.
/// </param>
/// <param name="LabelWidth">A horizontal group's label column width in pixels; 0 keeps the form's default.</param>
/// <param name="VisibleIf">The bool member that shows the whole group; null always shows it.</param>
/// <param name="HideWhenEmpty">Whether the group is hidden when none of its members is visible.</param>
/// <param name="PaddingTop">The pixels above a vertical group's members.</param>
/// <param name="PaddingBottom">The pixels below a vertical group's members.</param>
/// <param name="Subtitle">A title group's text under the title, or a <c>$member</c> reference.</param>
/// <param name="Alignment">Where a title group's title and subtitle sit.</param>
/// <param name="HorizontalLine">Whether a title group draws a line under its title.</param>
/// <param name="BoldTitle">Whether a title group's title is bold.</param>
/// <param name="Indent">Whether a title group indents its members by one level.</param>
/// <param name="TabIcon">The glyph a tab page shows before its name.</param>
/// <param name="TabColor">The color string of a tab page's name.</param>
/// <param name="TabLayout">How a tab group's buttons behave when they do not fit one row.</param>
/// <param name="FixedHeight">Whether a tab group's content keeps the height of its tallest page.</param>
/// <param name="Paddingless">Whether a tab group draws its content without the surrounding padding.</param>
/// <param name="HideSingleTab">Whether a tab group with one visible page draws only that page.</param>
/// <param name="ButtonHeight">A button group's button height in pixels; 0 keeps the default.</param>
/// <param name="ButtonAlignment">Where a button group's non-stretched row sits, 0 left to 1 right.</param>
/// <param name="Stretch">Whether a button group's buttons share the row width.</param>
/// <param name="IconAlignment">Where a button group's icons sit in their buttons.</param>
/// <param name="ExpandedDefined">Whether any declaration of a foldout group set its start state.</param>
/// <param name="CollapseOthers">Whether expanding a toggle group collapses its sibling toggle groups.</param>
[PublicAPI]
public sealed record FormGroupStyle(bool ShowLabel = true, bool CenterLabel = false, float Gap = 0f,
    string? Title = null, float LabelWidth = 0f, string? VisibleIf = null, bool HideWhenEmpty = true,
    float PaddingTop = 0f, float PaddingBottom = 0f, string? Subtitle = null,
    TitleAlignments Alignment = TitleAlignments.Left, bool HorizontalLine = true, bool BoldTitle = true,
    bool Indent = false, string? TabIcon = null, string? TabColor = null,
    TabLayouting TabLayout = TabLayouting.MultiRow,
    bool FixedHeight = false, bool Paddingless = false, bool HideSingleTab = false, int ButtonHeight = 0,
    float ButtonAlignment = 0.5f, bool Stretch = true, IconAlignment IconAlignment = IconAlignment.LeftOfText,
    bool ExpandedDefined = false, bool CollapseOthers = true)
{
    /// <summary>The settings of a group that declares none.</summary>
    public static FormGroupStyle Default { get; } = new();
}
