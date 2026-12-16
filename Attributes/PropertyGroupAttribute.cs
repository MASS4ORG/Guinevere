namespace MASS4.Attributes;

/// <summary>The base of the attributes that place members in generated form groups; each group orders among its
/// siblings by <see cref="Order"/>.</summary>
[PublicAPI]
public abstract class PropertyGroupAttribute : Attribute
{
    /// <summary>The group's position among its sibling groups and ungrouped members, lower first. NaN, the default,
    /// keeps the group at the place of its first member, so members ordered by <see cref="SetOrderAttribute"/> keep
    /// their group in place.</summary>
    public float Order { get; set; } = float.NaN;
}
