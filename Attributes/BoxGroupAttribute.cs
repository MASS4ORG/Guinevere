namespace MASS4.Attributes;

/// <summary>Places a member in a named bordered group in generated forms.</summary>
/// <param name="name">The shared group name and heading, or a member name prefixed with <c>$</c>.</param>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = true)]
public sealed class BoxGroupAttribute(string name) : Attribute
{
    /// <summary>The group name used to combine members and label the heading. A leading <c>$</c> reads a title from the owner.</summary>
    public string Name { get; } = string.IsNullOrWhiteSpace(name)
        ? throw new ArgumentException("A group name is required.", nameof(name))
        : name;
}
