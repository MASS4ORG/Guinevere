namespace MASS4.Attributes;

/// <summary>Places a member in a region enabled by the named boolean field or property.</summary>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = true)]
public sealed class ToggleGroupAttribute(string name) : Attribute
{
    /// <summary>The controlling boolean member name.</summary>
    public string Name { get; } = string.IsNullOrWhiteSpace(name) ? throw new ArgumentException("A member name is required.", nameof(name)) : name;
}
