using System.Globalization;

namespace MASS4.Attributes;

/// <summary>Sets the lowest value an editable numeric field accepts.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, Inherited = true)]
public sealed class MinValueAttribute : Attribute
{
    /// <summary>Creates a minimum from a floating point bound.</summary>
    /// <param name="minimum">The inclusive minimum.</param>
    public MinValueAttribute(double minimum)
    {
        if (!double.IsFinite(minimum))
        {
            throw new ArgumentOutOfRangeException(nameof(minimum), "The minimum must be finite.");
        }

        Minimum = minimum;
        ExactMinimum = decimal.TryParse(minimum.ToString("R", CultureInfo.InvariantCulture),
            NumberStyles.Float, CultureInfo.InvariantCulture, out var exact) ? exact : null;
    }

    /// <summary>Creates an exact minimum for signed integral field types.</summary>
    /// <param name="minimum">The inclusive minimum.</param>
    public MinValueAttribute(long minimum)
    {
        Minimum = minimum;
        ExactMinimum = minimum;
    }

    /// <summary>Creates an exact minimum for unsigned integral field types.</summary>
    /// <param name="minimum">The inclusive minimum.</param>
    public MinValueAttribute(ulong minimum)
    {
        Minimum = minimum;
        ExactMinimum = minimum;
    }

    /// <summary>The inclusive minimum value.</summary>
    public double Minimum { get; }

    /// <summary>The exact decimal representation when the minimum is within the decimal range.</summary>
    public decimal? ExactMinimum { get; }
}
