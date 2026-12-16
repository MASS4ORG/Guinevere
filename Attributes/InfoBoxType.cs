namespace MASS4.Attributes;

/// <summary>The visual severity of an informational form callout.</summary>
public enum InfoBoxType
{
    /// <summary>Neutral, helpful information.</summary>
    Info,

    /// <summary>A caution that does not block editing.</summary>
    Warning,

    /// <summary>An error message that does not block editing.</summary>
    Error,

    /// <summary>A plain box without severity color or default icon.</summary>
    None,
}
