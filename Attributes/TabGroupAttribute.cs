namespace MASS4.Attributes;

/// <summary>Places a member on a named tab. Members with the same tab-set name share a tab bar.</summary>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = true)]
public sealed class TabGroupAttribute(string name) : Attribute
{
    /// <summary>The tab-set name, followed by an optional <c>/Tab</c> label.</summary>
    public string Name { get; } = string.IsNullOrWhiteSpace(name)
        ? throw new ArgumentException("A tab group name is required.", nameof(name)) : name;
}
