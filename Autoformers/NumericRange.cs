using System.Numerics;

namespace Autoformers;

/// <summary>A closed numeric interval whose lower endpoint does not exceed its upper endpoint.</summary>
/// <typeparam name="T">The numeric type used by both endpoints.</typeparam>
[PublicAPI]
public readonly record struct NumericRange<T> where T : INumber<T>
{
    /// <summary>Creates an ordered range.</summary>
    [PublicAPI]
    public NumericRange(T minimum, T maximum)
    {
        if (minimum > maximum)
        {
            throw new ArgumentOutOfRangeException(nameof(maximum), "The maximum must not be below the minimum.");
        }

        Minimum = minimum;
        Maximum = maximum;
    }

    /// <summary>The inclusive lower endpoint.</summary>
    [PublicAPI]
    public T Minimum { get; }

    /// <summary>The inclusive upper endpoint.</summary>
    [PublicAPI]
    public T Maximum { get; }
}
