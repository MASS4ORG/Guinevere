using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

/// <summary>Demonstrates inclusive lower bounds on integer, decimal and ranged numeric fields.</summary>
public sealed class MinValueDemo
{
    /// <summary>Try typing or scrubbing below the lower bound; the value stays at ten or above.</summary>
    [MinValue(10)]
    public int RetryCount { get; set; } = 12;

    /// <summary>Fractional bounds on integer values round up to the next integer.</summary>
    [MinValue(2.5)]
    public int MinimumSeats { get; set; } = 4;

    /// <summary>The minimum combines with the existing range's lower bound.</summary>
    [Range(0, 100), MinValue(20)]
    public float Volume { get; set; } = 50;
}
