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
    /// <summary>The stable selection key or controlling member name for interactive group kinds.</summary>
    public string? StateKey { get; init; }

}
