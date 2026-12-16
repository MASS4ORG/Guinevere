using System.Collections.Generic;

namespace MASS4.Attributes;

/// <summary>Selects a value from options returned by a named instance member on the owner.</summary>
/// <param name="providerName">A nameof-resolved method or property returning typed options.</param>
[PublicAPI]
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class ValueDropdownAttribute(string providerName) : Attribute
{
    /// <summary>The nameof-resolved provider member.</summary>
    public string ProviderName { get; } = providerName;

    /// <summary>On a list, refuses a pick that duplicates a value held by another element.</summary>
    public bool IsUniqueList { get; set; }

    /// <summary>On a list, hides values held by other elements from each element's options.</summary>
    public bool ExcludeExistingValuesInList { get; set; }

    /// <summary>
    /// On a list, whether each element draws its own dropdown. When false, elements draw as plain fields and the
    /// list's add control picks the new element from the options.
    /// </summary>
    public bool DrawDropdownForListElements { get; set; } = true;

    /// <summary>Shows the popup as a tree when option labels contain '/'; true keeps a flat list of full paths.</summary>
    public bool FlattenTreeView { get; set; }

    /// <summary>Starts every tree group expanded.</summary>
    public bool ExpandAllMenuItems { get; set; }

    /// <summary>A popup header; a <c>$member</c> reference reads the owner member's text.</summary>
    public string? DropdownTitle { get; set; }

    /// <summary>Sorts the options by label, ordinal and ignoring case, keeping the provider's order on ties.</summary>
    public bool SortDropdownItems { get; set; }

    /// <summary>The option count from which the popup shows a search box.</summary>
    public int NumberOfItemsBeforeEnablingSearch { get; set; } = 10;

    /// <summary>The popup width in pixels; 0 matches the field.</summary>
    public int DropdownWidth { get; set; }

    /// <summary>The popup height in pixels; 0 fits the options.</summary>
    public int DropdownHeight { get; set; }

    /// <summary>A click only highlights an option; a double click or Enter confirms it.</summary>
    public bool DoubleClickToConfirm { get; set; }

    /// <summary>Accepted for Odin parity; the dropdown always writes the value when an option is confirmed.</summary>
    public bool OnlyChangeValueOnConfirm { get; set; }

    /// <summary>Does not draw the nested fields of a complex value picked from the dropdown.</summary>
    public bool HideChildProperties { get; set; }

    /// <summary>On a list, keeps the plain add button instead of adding by dropdown.</summary>
    public bool DisableListAddButtonBehaviour { get; set; }

    /// <summary>Assigns a shallow copy of a picked reference-type option instead of the option itself.</summary>
    public bool CopyValues { get; set; } = true;

    /// <summary>Draws the value's normal editor and appends the dropdown as a compact selector button.</summary>
    public bool AppendNextDrawer { get; set; }

    /// <summary>With <see cref="AppendNextDrawer"/>, makes the normal editor read-only.</summary>
    public bool DisableGUIInAppendedDrawer { get; set; }
}

/// <summary>Constrains the runtime types accepted by a host's nested-object editor.</summary>
[PublicAPI]
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class TypeFilterAttribute : Attribute
{
    /// <summary>Creates a filter from a fixed set of runtime types.</summary>
    /// <param name="allowedTypes">The runtime types allowed to expand as nested forms.</param>
    public TypeFilterAttribute(params Type[] allowedTypes) => AllowedTypes = allowedTypes;

    /// <summary>Creates a filter from a named owner member returning runtime types.</summary>
    /// <param name="providerName">The name of a field, property, or parameterless method returning types.</param>
    public TypeFilterAttribute(string providerName)
    {
        ProviderName = providerName;
        AllowedTypes = [];
    }

    /// <summary>The accepted assignable types.</summary>
    public IReadOnlyList<Type> AllowedTypes { get; }

    /// <summary>The named member that supplies accepted types, or null for a fixed type list.</summary>
    public string? ProviderName { get; private set; }

    /// <summary>Odin's name for <see cref="ProviderName"/>.</summary>
    public string? FilterGetter
    {
        get => ProviderName;
        set => ProviderName = value;
    }

    /// <summary>A header for the type picker popup; a <c>$member</c> reference reads the owner member's text.</summary>
    public string? DropdownTitle { get; set; }

    /// <summary>Draws the value's nested form as usual, with the type picker beside the label.</summary>
    public bool DrawValueNormally { get; set; }
}
