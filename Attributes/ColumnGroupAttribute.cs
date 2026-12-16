namespace MASS4.Attributes;

/// <summary>Places a member in a named column within a horizontal layout.</summary>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method, AllowMultiple = true)]
public sealed class ColumnGroupAttribute(string name) : PropertyGroupAttribute
{
    /// <summary>The shared column name.</summary>
    public string Name { get; } = string.IsNullOrWhiteSpace(name) ? throw new ArgumentException("A column name is required.", nameof(name)) : name;

    /// <inheritdoc />
    public override string GroupID => Name;
}
