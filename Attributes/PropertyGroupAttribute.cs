namespace MASS4.Attributes;

/// <summary>The base of the attributes that place members in generated form groups; each group orders among its
/// siblings by <see cref="Order"/>. Declarations of one group path merge: a setting changed from its default on any
/// member's attribute applies to the whole group.</summary>
[PublicAPI]
public abstract class PropertyGroupAttribute : Attribute
{
    /// <summary>Creates a group attribute that sorts by <paramref name="order"/>.</summary>
    /// <param name="order">The group's position among its siblings, lower first; NaN keeps it at its first member.
    /// </param>
    protected PropertyGroupAttribute(float order = float.NaN) => Order = order;

    /// <summary>The group's position among its sibling groups and ungrouped members, lower first. NaN, the default,
    /// keeps the group at the place of its first member, so members ordered by <see cref="SetOrderAttribute"/> keep
    /// their group in place.</summary>
    public float Order { get; set; }

    /// <summary>The path that identifies the group, including every parent group separated by slashes.</summary>
    public virtual string GroupID => string.Empty;

    /// <summary>The last segment of <see cref="GroupID"/>.</summary>
    public string GroupName => GroupID[(GroupID.LastIndexOf('/') + 1)..];

    /// <summary>A bool member name, optionally prefixed with <c>$</c>, that decides whether the whole group is
    /// shown. The group is hidden while it is false, and also when the member cannot be read, which is reported as a
    /// form failure. Null always shows the group.</summary>
    public string? VisibleIf { get; set; }

    /// <summary>Whether a group whose members are all hidden is hidden too; when false its frame and heading are
    /// still drawn.</summary>
    public bool HideWhenChildrenAreInvisible { get; set; } = true;

    /// <summary>Whether the group animates when it appears or disappears, as in Odin. Accepted for source
    /// compatibility: Guinevere forms switch instantly, so the value has no visible effect.</summary>
    public bool AnimateVisibility { get; set; } = true;
}
