using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

/// <summary>Weather states displayed by the enum editor.</summary>
public enum Weather
{
    /// <summary>Clear weather.</summary>
    [EnumLabel("Clear skies", Icon = "*")] Clear,
    /// <summary>Light rain.</summary>
    [EnumLabel("Light rain", Icon = "~")] Drizzle,
    /// <summary>A thunderstorm.</summary>
    [EnumLabel("Thunderstorm!", Icon = "!")] Storm,
}

// [EnumLabel] gives enum values friendlier names and optional icons in the dropdown.
/// <summary>Demonstrates friendly labels for enum choices.</summary>
public sealed class EnumLabelDemo
{
    /// <summary>Forecast selected for the example.</summary>
    public Weather Forecast { get; set; } = Weather.Drizzle;
}
