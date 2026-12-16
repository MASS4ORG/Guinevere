namespace MASS4.Attributes;

/// <summary>How a list or array is presented: paging, reordering by drag and index labels.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class ListDrawerSettingsAttribute : Attribute
{
    /// <summary>Entries per page when paging is shown.</summary>
    public int NumberOfItemsPerPage { get; set; } = 10;

    /// <summary>Whether entries can be reordered by dragging their handle.</summary>
    public bool DraggableItems { get; set; } = true;

    /// <summary>Whether each entry is labelled with its index.</summary>
    public bool ShowIndexLabels { get; set; }

    /// <summary>Whether long lists are split into pages with controls in the header.</summary>
    public bool ShowPaging { get; set; } = true;

    /// <summary>Whether the collection heading can collapse its entries.</summary>
    public bool ShowFoldout { get; set; } = true;

    /// <summary>Whether entries and collection structure are read-only.</summary>
    public bool IsReadOnly { get; set; }

    /// <summary>Whether to hide the collection's add control.</summary>
    public bool HideAddButton { get; set; }

    /// <summary>Whether to hide each entry's remove control.</summary>
    public bool HideRemoveButton { get; set; }

    /// <summary>Optional element member name used as the entry label.</summary>
    public string? ListElementLabelName { get; set; }

    /// <summary>Whether the entry count appears in the heading.</summary>
    public bool ShowItemCount { get; set; } = true;

    /// <summary>
    /// Name of a parameterless owner method returning the element the add control appends, in place of the element
    /// type's default. Lists and arrays only; the returned value meets the same unique and exclusion rules as a pick.
    /// </summary>
    public string? CustomAddFunction { get; set; }
}
