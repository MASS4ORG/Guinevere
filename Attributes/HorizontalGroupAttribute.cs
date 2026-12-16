namespace MASS4.Attributes;

/// <summary>Places a member in a horizontal layout group drawn without a border or heading; members with no name share
/// one unnamed group.</summary>
/// <param name="name">The shared layout group name, or null or empty for an unnamed group.</param>
/// <param name="width">The group width: 0 fills the parent, 0 to 1 is a fraction of it, and larger is pixels.
/// </param>
/// <param name="marginLeft">The left margin, in the units of <paramref name="width"/>.</param>
/// <param name="marginRight">The right margin, in the units of <paramref name="width"/>.</param>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method, AllowMultiple = true)]
public sealed class HorizontalGroupAttribute(string? name = null, float width = 0f, float marginLeft = 0f,
    float marginRight = 0f) : PropertyGroupAttribute
{
    /// <summary>Creates an unnamed group sized by <paramref name="width"/>.</summary>
    /// <param name="width">The group width, in the units described on the primary constructor.</param>
    /// <param name="marginLeft">The left margin.</param>
    /// <param name="marginRight">The right margin.</param>
    public HorizontalGroupAttribute(float width, float marginLeft = 0f, float marginRight = 0f)
        : this(null, width, marginLeft, marginRight)
    {
    }

    /// <summary>The shared layout group name; null when unnamed.</summary>
    public string? Name { get; } = string.IsNullOrWhiteSpace(name) ? null : name;

    /// <summary>The group width: 0 fills the parent, 0 to 1 is a fraction of it, and larger is pixels.</summary>
    public float Width { get; set; } = width;

    /// <summary>The left margin, in the units of <see cref="Width"/>.</summary>
    public float MarginLeft { get; set; } = marginLeft;

    /// <summary>The right margin, in the units of <see cref="Width"/>.</summary>
    public float MarginRight { get; set; } = marginRight;

    /// <summary>The space in pixels between adjacent members; none by default.</summary>
    public float Gap { get; set; }

    /// <summary>The label column width of the members in pixels; 0 keeps the form's default label width.</summary>
    public float LabelWidth { get; set; }

    /// <summary>The left padding inside the group, in the units of <see cref="Width"/>; 0 adds none.</summary>
    public float PaddingLeft { get; set; }

    /// <summary>The right padding inside the group, in the units of <see cref="Width"/>; 0 adds none.</summary>
    public float PaddingRight { get; set; }

    /// <summary>The lower bound of the group width, in the units of <see cref="Width"/>; 0 sets none.</summary>
    public float MinWidth { get; set; }

    /// <summary>The upper bound of the group width, in the units of <see cref="Width"/>; 0 sets none.</summary>
    public float MaxWidth { get; set; }

    /// <summary>The heading drawn above the members; null draws no heading.</summary>
    public string? Title { get; set; }
}
