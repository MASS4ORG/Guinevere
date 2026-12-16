namespace MASS4.Attributes;

/// <summary>Places a member in a bordered group in generated forms; members with no name share one unnamed group.
/// </summary>
/// <param name="name">The shared group name and heading, or a member name prefixed with <c>$</c>; null or empty
/// for an unnamed group.</param>
/// <param name="showLabel">Whether the heading is drawn above the members.</param>
/// <param name="centerLabel">Whether the heading is centered instead of left aligned.</param>
/// <param name="order">The group's position among its siblings, lower first; NaN keeps it at its first member.</param>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method, AllowMultiple = true)]
public sealed class BoxGroupAttribute(string? name = null, bool showLabel = true, bool centerLabel = false,
    float order = float.NaN) : PropertyGroupAttribute(order)
{
    /// <summary>The group name that combines members and labels the heading; null when unnamed. A leading
    /// <c>$</c> reads a title from the owner.</summary>
    public string? Name { get; } = string.IsNullOrWhiteSpace(name) ? null : name;

    /// <inheritdoc />
    public override string GroupID => Name ?? string.Empty;

    /// <summary>Whether the heading is drawn; a hidden heading keeps the border and the members.</summary>
    public bool ShowLabel { get; set; } = showLabel;

    /// <summary>Whether the heading is centered within the border.</summary>
    public bool CenterLabel { get; set; } = centerLabel;

    /// <summary>The heading text used instead of the group name; null keeps the name.</summary>
    public string? LabelText { get; set; }
}
