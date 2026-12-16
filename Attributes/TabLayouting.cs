namespace MASS4.Attributes;

/// <summary>How a <see cref="TabGroupAttribute"/> lays out its tab buttons when they do not fit one row.</summary>
[PublicAPI]
public enum TabLayouting
{
    /// <summary>The tabs wrap onto further rows.</summary>
    MultiRow,

    /// <summary>The tabs stay on one row, which pages when it overflows.</summary>
    Shrink
}
