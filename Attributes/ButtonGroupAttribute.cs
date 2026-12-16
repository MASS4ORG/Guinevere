namespace MASS4.Attributes;

/// <summary>Places a member in a named group rendered with compact action styling.</summary>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method, AllowMultiple = true)]
public sealed class ButtonGroupAttribute(string name = "Buttons") : PropertyGroupAttribute
{
    /// <summary>The shared action group name.</summary>
    public string Name { get; } = string.IsNullOrWhiteSpace(name) ? throw new ArgumentException("A group name is required.", nameof(name)) : name;
}
