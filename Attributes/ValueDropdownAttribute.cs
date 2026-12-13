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
}

/// <summary>Constrains the runtime types accepted by a host's nested-object editor.</summary>
/// <param name="allowedTypes">The runtime types allowed to expand as nested forms.</param>
[PublicAPI]
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class TypeFilterAttribute(params Type[] allowedTypes) : Attribute
{
    /// <summary>The accepted assignable types.</summary>
    public IReadOnlyList<Type> AllowedTypes { get; } = allowedTypes;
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
