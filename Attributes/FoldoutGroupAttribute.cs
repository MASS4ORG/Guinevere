namespace MASS4.Attributes;

/// <summary>Places a member in a named foldable group in generated forms.</summary>
/// <param name="name">The shared group name and heading.</param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class FoldoutGroupAttribute(string name) : Attribute
{
    /// <summary>The group name used to combine members and label the heading.</summary>
    public string Name { get; } = string.IsNullOrWhiteSpace(name)
        ? throw new ArgumentException("A group name is required.", nameof(name))
        : name;
}
