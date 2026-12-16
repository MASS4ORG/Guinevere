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

    /// <summary>
    /// Optional element member used as the entry label: a field, a property or a parameterless method of the element,
    /// with or without a leading <c>$</c>.
    /// </summary>
    public string? ListElementLabelName { get; set; }

    /// <summary>Whether the entry count appears in the heading.</summary>
    public bool ShowItemCount { get; set; } = true;

    /// <summary>
    /// Name of a parameterless owner method the add control calls in place of the default add. A method returning the
    /// element type has its result appended and meets the same unique and exclusion rules as a pick; a <c>void</c>
    /// method adds to the list itself. Lists and arrays only.
    /// </summary>
    public string? CustomAddFunction { get; set; }

    /// <summary>
    /// Name of an owner method <c>void M(int index)</c> called instead of removing the entry at that index; it removes
    /// the entry itself. Lists and arrays only; takes precedence over <see cref="CustomRemoveElementFunction"/>.
    /// </summary>
    public string? CustomRemoveIndexFunction { get; set; }

    /// <summary>
    /// Name of an owner method <c>void M(TElement element)</c> called instead of removing the entry; it removes the
    /// entry itself. Lists and arrays only.
    /// </summary>
    public string? CustomRemoveElementFunction { get; set; }

    /// <summary>Whether the list starts expanded the first time it is drawn; later folding is the user's.</summary>
    public bool DefaultExpandedState { get; set; } = true;

    /// <summary>
    /// Whether the add control appends a shallow copy of the last element; an empty list adds the default element.
    /// A custom add function takes precedence.
    /// </summary>
    public bool AddCopiesLastElement { get; set; }

    /// <summary>
    /// Whether the add control always appends the element type's default. Always the case today, since a list add
    /// never offers a type picker; accepted for Odin parity.
    /// </summary>
    public bool AlwaysAddDefaultValue { get; set; }

    /// <summary>
    /// Name of an owner method <c>Color M(int index)</c> or <c>Color M(int index, Color defaultColor)</c> returning the
    /// background tint of an entry row, as a Guinevere or System.Drawing color.
    /// </summary>
    public string? ElementColor { get; set; }

    /// <summary>
    /// Name of an owner method <c>void M(int index)</c> or <c>void M(Gui gui, int index)</c> run before each entry
    /// row, so it can draw above it.
    /// </summary>
    public string? OnBeginListElementGUI { get; set; }

    /// <summary>
    /// Name of an owner method <c>void M(int index)</c> or <c>void M(Gui gui, int index)</c> run after each entry
    /// row, so it can draw below it.
    /// </summary>
    public string? OnEndListElementGUI { get; set; }

    /// <summary>
    /// Name of an owner method <c>void M()</c> or <c>void M(Gui gui)</c> run in the list's title bar, before the add
    /// control.
    /// </summary>
    public string? OnTitleBarGUI { get; set; }
}
