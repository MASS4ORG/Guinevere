namespace MASS4.Attributes;

/// <summary>Where a <see cref="TitleAttribute"/> places its title and subtitle.</summary>
public enum TitleAlignments
{
    /// <summary>Title and subtitle start at the left edge.</summary>
    Left,

    /// <summary>Title and subtitle are centered.</summary>
    Centered,

    /// <summary>Title and subtitle end at the right edge.</summary>
    Right,

    /// <summary>The title sits at the left edge and the subtitle on the same line at the right edge.</summary>
    Split,
}
