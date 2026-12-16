namespace MASS4.Attributes;

/// <summary>Places a member in a vertical layout group drawn without a border or heading, as Odin does; it stacks its
/// members and can be sized as a column of a <see cref="HorizontalGroupAttribute"/>. Members with no name share one
/// unnamed group.</summary>
/// <param name="name">The shared layout group name, or null or empty for an unnamed group.</param>
/// <param name="order">The group's position among its siblings, lower first; NaN keeps it at its first member.</param>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method, AllowMultiple = true)]
public sealed class VerticalGroupAttribute(string? name = null, float order = float.NaN) : PropertyGroupAttribute(order)
{
    /// <summary>Creates an unnamed group that sorts by <paramref name="order"/>.</summary>
    /// <param name="order">The group's position among its siblings, lower first.</param>
    public VerticalGroupAttribute(float order) : this(null, order)
    {
    }

    /// <summary>The shared layout group name; null when unnamed.</summary>
    public string? Name { get; } = string.IsNullOrWhiteSpace(name) ? null : name;

    /// <inheritdoc />
    public override string GroupID => Name ?? string.Empty;

    /// <summary>The space in pixels above the members.</summary>
    public float PaddingTop { get; set; }

    /// <summary>The space in pixels below the members.</summary>
    public float PaddingBottom { get; set; }
}
