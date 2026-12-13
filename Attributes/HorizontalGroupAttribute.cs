namespace MASS4.Attributes;

/// <summary>Places a member in a named horizontal layout group.</summary>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = true)]
public sealed class HorizontalGroupAttribute(string name) : Attribute
{
    /// <summary>The shared layout group name.</summary>
    public string Name { get; } = string.IsNullOrWhiteSpace(name) ? throw new ArgumentException("A group name is required.", nameof(name)) : name;
}
