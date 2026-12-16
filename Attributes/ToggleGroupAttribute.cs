namespace MASS4.Attributes;

/// <summary>Places a member in a foldout whose header holds the checkbox of the named boolean field or property;
/// the members are disabled while it is off. The controller must be writable, so a method cannot be one.</summary>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method, AllowMultiple = true)]
public sealed class ToggleGroupAttribute : PropertyGroupAttribute
{
    /// <summary>Places a member in a toggle group.</summary>
    /// <param name="toggleMemberName">The controlling boolean member name.</param>
    /// <param name="order">The group's position among its siblings, lower first; NaN keeps it at its first member.
    /// </param>
    /// <param name="groupTitle">The heading text, or an owner member name prefixed with <c>$</c>.</param>
    public ToggleGroupAttribute(string toggleMemberName, float order = float.NaN, string? groupTitle = null)
        : base(order)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toggleMemberName);
        Name = toggleMemberName;
        Title = string.IsNullOrWhiteSpace(groupTitle) ? null : groupTitle;
    }

    /// <summary>Places a member in a toggle group with a heading.</summary>
    /// <param name="name">The controlling boolean member name.</param>
    /// <param name="title">The heading text, or an owner member name prefixed with <c>$</c>.</param>
    public ToggleGroupAttribute(string name, string? title) : this(name, float.NaN, title)
    {
    }

    /// <summary>The controlling boolean member name.</summary>
    public string Name { get; }

    /// <inheritdoc />
    public override string GroupID => Name;

    /// <summary>The optional heading text or owner member reference, prefixed with <c>$</c>.</summary>
    public string? Title { get; set; }

    /// <summary>The same value as <see cref="Title"/>, under Odin's name.</summary>
    public string? ToggleGroupTitle
    {
        get => Title;
        set => Title = value;
    }

    /// <summary>Whether expanding this group collapses the other toggle groups beside it.</summary>
    public bool CollapseOthersOnExpand { get; set; } = true;
}
