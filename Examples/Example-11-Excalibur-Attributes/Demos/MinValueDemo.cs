using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

/// <summary>Demonstrates inclusive bounds on numeric fields, fixed or read from other members.</summary>
public sealed class MinValueDemo
{
    /// <summary>The lowest value <see cref="Level"/> accepts.</summary>
    public int Floor { get; set; } = 3;

    /// <summary>The highest value <see cref="Level"/> accepts.</summary>
    public int Ceiling { get; set; } = 8;

    /// <summary>Try typing or scrubbing below the lower bound; the value stays at ten or above.</summary>
    [MinValue(10)]
    public int RetryCount { get; set; } = 12;

    /// <summary>Fractional bounds on integer values round up to the next integer.</summary>
    [MinValue(2.5)]
    public int MinimumSeats { get; set; } = 4;

    /// <summary>The minimum combines with the existing range's lower bound.</summary>
    [Range(0, 100), MinValue(20)]
    public float Volume { get; set; } = 50;

    /// <summary>Both bounds follow the members above; change them and the clamp follows.</summary>
    [MinValue(nameof(Floor)), MaxValue(nameof(Ceiling))]
    public int Level { get; set; } = 5;
}
