namespace MASS4.Attributes;

/// <summary>Places a member in a region enabled by the named boolean field or property.</summary>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method, AllowMultiple = true)]
public sealed class ToggleGroupAttribute(string name, string? title = null) : PropertyGroupAttribute
{
    /// <summary>The controlling boolean member name.</summary>
    public string Name { get; } = string.IsNullOrWhiteSpace(name)
        ? throw new ArgumentException("A member name is required.", nameof(name))
        : name;

    /// <summary>The optional heading text or owner member reference, prefixed with <c>$</c>.</summary>
    public string? Title { get; } = string.IsNullOrWhiteSpace(title) ? null : title;
}
