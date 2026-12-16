namespace MASS4.Attributes;

/// <summary>Places a member in a named group rendered as one row of buttons.</summary>
/// <param name="group">The group path; the default group draws no heading.</param>
/// <param name="order">The group's position among its siblings, lower first; NaN keeps it at its first member.</param>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method, AllowMultiple = true)]
public sealed class ButtonGroupAttribute(string group = "_DefaultGroup", float order = float.NaN)
    : PropertyGroupAttribute(order)
{
    /// <summary>The shared action group name.</summary>
    public string Name { get; } = string.IsNullOrWhiteSpace(group)
        ? throw new ArgumentException("A group name is required.", nameof(group))
        : group;

    /// <inheritdoc />
    public override string GroupID => Name;

    /// <summary>The height in pixels of every button in the row; 0 keeps the default.</summary>
    public int ButtonHeight { get; set; }

    /// <summary>Where a row of buttons that do not stretch sits, from 0 (left) to 1 (right).</summary>
    public float ButtonAlignment { get; set; } = 0.5f;

    /// <summary>Whether the buttons share the row's full width; false sizes each to its content.</summary>
    public bool Stretch { get; set; } = true;

    /// <summary>Where a button's icon sits relative to its text.</summary>
    public IconAlignment IconAlignment { get; set; }
}
