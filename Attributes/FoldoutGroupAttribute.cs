namespace MASS4.Attributes;

/// <summary>Places a member in a named foldable group in generated forms. If any member of the group sets
/// <see cref="Expanded"/>, that value applies to the whole group.</summary>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method, AllowMultiple = true)]
public sealed class FoldoutGroupAttribute : PropertyGroupAttribute
{
    bool _expanded = true;

    /// <summary>Places a member in a foldout that starts expanded.</summary>
    /// <param name="groupName">The shared group path and heading, or a member name prefixed with <c>$</c>.</param>
    /// <param name="order">The group's position among its siblings, lower first; NaN keeps it at its first member.
    /// </param>
    public FoldoutGroupAttribute(string groupName, float order = float.NaN) : base(order) =>
        Name = Required(groupName);

    /// <summary>Places a member in a foldout with an explicit start state.</summary>
    /// <param name="groupName">The shared group path and heading, or a member name prefixed with <c>$</c>.</param>
    /// <param name="expanded">Whether the group starts expanded.</param>
    /// <param name="order">The group's position among its siblings, lower first; NaN keeps it at its first member.
    /// </param>
    public FoldoutGroupAttribute(string groupName, bool expanded, float order = float.NaN) : base(order)
    {
        Name = Required(groupName);
        Expanded = expanded;
    }

    /// <summary>The group name used to combine members and label the heading. A leading <c>$</c> reads a title
    /// from the owner.</summary>
    public string Name { get; }

    /// <inheritdoc />
    public override string GroupID => Name;

    /// <summary>Whether the group starts expanded; true unless a member sets it.</summary>
    public bool Expanded
    {
        get => _expanded;
        set
        {
            _expanded = value;
            HasDefinedExpanded = true;
        }
    }

    /// <summary>Whether <see cref="Expanded"/> was set on this attribute.</summary>
    public bool HasDefinedExpanded { get; private set; }

    static string Required(string name) => string.IsNullOrWhiteSpace(name)
        ? throw new ArgumentException("A group name is required.", nameof(name))
        : name;
}
