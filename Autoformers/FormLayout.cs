namespace Autoformers;

/// <summary>Describes the kind of presentation group in a GUI-free form layout.</summary>
[PublicAPI]
public enum FormGroupKind
{
    /// <summary>A titled, always-open container.</summary>
    Box,

    /// <summary>A collapsible container.</summary>
    Foldout,
    /// <summary>A set of pages with one selected page visible.</summary>
    Tab,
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
    /// <summary>The label, width, margin and gap settings; the default draws an unconfigured group.</summary>
    public FormGroupStyle Style { get; init; } = FormGroupStyle.Default;
}

/// <summary>Presentation settings of a group, read from its attribute; the defaults keep it unconfigured.</summary>
/// <param name="ShowLabel">Whether a box draws its heading.</param>
/// <param name="CenterLabel">Whether a box centers its heading.</param>
/// <param name="Width">A horizontal group's width: 0 fills the parent, 0 to 1 is a fraction, larger is pixels.</param>
/// <param name="MarginLeft">A horizontal group's left margin, in the units of <paramref name="Width"/>.</param>
/// <param name="MarginRight">A horizontal group's right margin, in the units of <paramref name="Width"/>.</param>
/// <param name="Gap">The pixels between a horizontal group's members; none by default.</param>
/// <param name="Title">The heading text; null draws the group name for a box and no heading for a horizontal group.
/// </param>
/// <param name="LabelWidth">A horizontal group's label column width in pixels; 0 keeps the form's default.</param>
/// <param name="PaddingLeft">A horizontal group's left padding, in the units of <paramref name="Width"/>.</param>
/// <param name="PaddingRight">A horizontal group's right padding, in the units of <paramref name="Width"/>.</param>
/// <param name="MinWidth">A horizontal group's minimum width, in the units of <paramref name="Width"/>; 0 sets none.
/// </param>
/// <param name="MaxWidth">A horizontal group's maximum width, in the units of <paramref name="Width"/>; 0 sets none.
/// </param>
[PublicAPI]
public sealed record FormGroupStyle(bool ShowLabel = true, bool CenterLabel = false, float Width = 0f,
    float MarginLeft = 0f, float MarginRight = 0f, float Gap = 0f, string? Title = null, float LabelWidth = 0f,
    float PaddingLeft = 0f, float PaddingRight = 0f, float MinWidth = 0f, float MaxWidth = 0f)
{
    /// <summary>The settings of a group that declares none.</summary>
    public static FormGroupStyle Default { get; } = new();
}
