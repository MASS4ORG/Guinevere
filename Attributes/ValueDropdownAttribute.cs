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
    public string? ProviderName { get; }
}

/// <summary>Controls whether a reference value can be expanded as a nested form.</summary>
/// <param name="enabled">Whether inline editing is enabled for the member.</param>
[PublicAPI]
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class InlineEditorAttribute(bool enabled = true) : Attribute
{
    /// <summary>Whether the field should use the nested form editor.</summary>
    public bool Enabled { get; } = enabled;
}
