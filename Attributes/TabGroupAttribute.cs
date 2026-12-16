namespace MASS4.Attributes;

/// <summary>Places a member on a named tab of a tab group. Members of one group path share a tab strip; the group
/// path may start with parent groups (<c>Tabs/Split/Parameters</c>) and the last segment names the tab set. Several
/// <c>[TabGroup]</c> attributes on one member put it on each of those tabs, unless a later attribute's group path
/// lies inside the previous tab (<c>Set/Tab/SubSet</c>), which nests it as a sub tab group.</summary>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method, AllowMultiple = true)]
public sealed class TabGroupAttribute : PropertyGroupAttribute
{
    /// <summary>The group path used when no group is named.</summary>
    public const string DefaultGroup = "_DefaultTabGroup";

    /// <summary>Places a member on a tab of the default group, or of the set given as <c>Set/Tab</c>.</summary>
    /// <param name="tab">The tab name, or <c>Set/Tab</c> to name the set too.</param>
    /// <param name="useFixedHeight">Whether the content keeps the height of the tallest tab.</param>
    /// <param name="order">The group's position among its siblings, lower first; NaN keeps it at its first member.
    /// </param>
    public TabGroupAttribute(string tab, bool useFixedHeight = false, float order = float.NaN) : base(order)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tab);
        var slash = tab.IndexOf('/');
        (Group, TabName) = slash < 0 ? (DefaultGroup, tab) : (tab[..slash], tab[(slash + 1)..]);
        UseFixedHeight = useFixedHeight;
    }

    /// <summary>Places a member on a tab of a group path; a slash in <paramref name="group"/> separates parent groups.
    /// </summary>
    /// <param name="group">The group path; its last segment is the tab set.</param>
    /// <param name="tab">The tab name.</param>
    /// <param name="useFixedHeight">Whether the content keeps the height of the tallest tab.</param>
    /// <param name="order">The group's position among its siblings, lower first; NaN keeps it at its first member.
    /// </param>
    public TabGroupAttribute(string group, string tab, bool useFixedHeight = false, float order = float.NaN)
        : base(order)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(group);
        ArgumentException.ThrowIfNullOrWhiteSpace(tab);
        (Group, TabName, UseFixedHeight) = (group, tab, useFixedHeight);
    }

    /// <summary>Places a member on a tab that shows an icon glyph.</summary>
    /// <param name="group">The group path; its last segment is the tab set.</param>
    /// <param name="tab">The tab name.</param>
    /// <param name="icon">The glyph drawn before the tab name.</param>
    /// <param name="useFixedHeight">Whether the content keeps the height of the tallest tab.</param>
    /// <param name="order">The group's position among its siblings, lower first; NaN keeps it at its first member.
    /// </param>
    public TabGroupAttribute(string group, string tab, string icon, bool useFixedHeight = false,
        float order = float.NaN) : this(group, tab, useFixedHeight, order) => Icon = icon;

    /// <summary>The group path, including its parent groups; its last segment names the tab set.</summary>
    public string Group { get; }

    /// <summary>The name of the tab this member sits on.</summary>
    public string TabName { get; }

    /// <summary>The group path and tab name, separated by a slash.</summary>
    public string Name => $"{Group}/{TabName}";

    /// <inheritdoc />
    public override string GroupID => Group;

    /// <summary>The glyph drawn before the tab name; null draws none.</summary>
    public string? Icon { get; set; }

    /// <summary>The tab name's color as hex, <c>RGB(...)</c> or a color name; an invalid value is reported and the
    /// default color used.</summary>
    public string? TextColor { get; set; }

    /// <summary>How the tab buttons behave when they do not fit one row.</summary>
    public TabLayouting TabLayouting { get; set; }

    /// <summary>Whether the content area keeps the height of the tallest tab.</summary>
    public bool UseFixedHeight { get; set; }

    /// <summary>Whether the content is drawn without the padding around it.</summary>
    public bool Paddingless { get; set; }

    /// <summary>Whether a tab group with a single visible tab draws only that tab's content, without a strip.</summary>
    public bool HideTabGroupIfTabGroupOnlyHasOneTab { get; set; }
}
