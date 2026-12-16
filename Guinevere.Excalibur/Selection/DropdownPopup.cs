namespace Guinevere;

/// <summary>Optional popup behavior for <see cref="ControlsExtensions.Dropdown"/>: a title, search, size, tree and confirm rules.</summary>
public sealed record DropdownPopup
{
    /// <summary>A header row above the options, or null for none.</summary>
    public string? Title { get; init; }

    /// <summary>The option count from which a search box is shown; <see cref="int.MaxValue"/> never shows it.</summary>
    public int SearchThreshold { get; init; } = int.MaxValue;

    /// <summary>The popup width in pixels; 0 matches the button.</summary>
    public float Width { get; init; }

    /// <summary>The popup height in pixels including title and search; 0 fits the options up to the visible limit.</summary>
    public float Height { get; init; }

    /// <summary>Splits option labels on this character into expandable groups and leaves; null keeps a flat list.</summary>
    public char? TreeSeparator { get; init; }

    /// <summary>Whether tree groups start expanded.</summary>
    public bool ExpandAll { get; init; }

    /// <summary>Whether an option is only highlighted by a click and chosen by a double click or Enter.</summary>
    public bool ConfirmOnDoubleClick { get; init; }
}
