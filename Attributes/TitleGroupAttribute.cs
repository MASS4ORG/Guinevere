namespace MASS4.Attributes;

/// <summary>Places a member in a named titled region.</summary>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method, AllowMultiple = true)]
public sealed class TitleGroupAttribute(string name) : PropertyGroupAttribute
{
    /// <summary>The heading text or a member reference prefixed with <c>$</c>.</summary>
    public string Name { get; } = string.IsNullOrWhiteSpace(name) ? throw new ArgumentException("A title is required.", nameof(name)) : name;
}
