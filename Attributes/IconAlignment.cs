namespace MASS4.Attributes;

/// <summary>Where an icon sits in a button relative to its text.</summary>
[PublicAPI]
public enum IconAlignment
{
    /// <summary>The icon sits left of the text, both centered together.</summary>
    LeftOfText,

    /// <summary>The icon sits right of the text, both centered together.</summary>
    RightOfText,

    /// <summary>The icon sits at the left edge of the button and the text stays centered.</summary>
    LeftEdge,

    /// <summary>The icon sits at the right edge of the button and the text stays centered.</summary>
    RightEdge
}
