namespace MASS4.Attributes;

/// <summary>Places a member in a named foldable group in generated forms.</summary>
/// <param name="name">The shared group name and heading, or a member name prefixed with <c>$</c>.</param>
/// <param name="expanded"></param>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method, AllowMultiple = true)]
public sealed class FoldoutGroupAttribute(string name, bool expanded = true) : PropertyGroupAttribute
{
    /// <summary>The group name used to combine members and label the heading. A leading <c>$</c> reads a title from the owner.</summary>
    public string Name { get; } = string.IsNullOrWhiteSpace(name)
        ? throw new ArgumentException("A group name is required.", nameof(name))
        : name;

    /// <summary>Whether the group starts expanded.</summary>
    public bool Expanded { get; } = expanded;
}
