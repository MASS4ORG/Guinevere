using System.Globalization;

namespace MASS4.Attributes;

/// <summary>Sets the highest value an editable numeric field accepts.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, Inherited = true)]
[PublicAPI]
public sealed class MaxValueAttribute : Attribute
{
    /// <summary>Creates a maximum from a floating point bound.</summary>
    /// <param name="maximum">The inclusive maximum.</param>
    public MaxValueAttribute(double maximum)
    {
        if (!double.IsFinite(maximum))
        {
            throw new ArgumentOutOfRangeException(nameof(maximum), "The maximum must be finite.");
        }
        Maximum = maximum;
        ExactMaximum = decimal.TryParse(maximum.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float,
            CultureInfo.InvariantCulture, out var exact) ? exact : null;
    }

    /// <summary>Creates an exact maximum for signed integral field types.</summary>
    /// <param name="maximum">The inclusive maximum.</param>
    public MaxValueAttribute(long maximum) { Maximum = maximum; ExactMaximum = maximum; }

    /// <summary>Creates an exact maximum for unsigned integral field types.</summary>
    /// <param name="maximum">The inclusive maximum.</param>
    public MaxValueAttribute(ulong maximum) { Maximum = maximum; ExactMaximum = maximum; }

    /// <summary>
    /// Creates a maximum read live from a member of the inspected object, resolved once per frame for each owner.
    /// </summary>
    /// <param name="expression">
    /// A field, property or parameterless method, instance or static, returning a number; <c>$</c> is optional.
    /// </param>
    public MaxValueAttribute(string expression)
    {
        Expression = string.IsNullOrWhiteSpace(expression)
            ? throw new ArgumentException("A member name is required.", nameof(expression))
            : expression;
        Maximum = double.PositiveInfinity;
    }

    /// <summary>The inclusive maximum; positive infinity while a member supplies it.</summary>
    public double Maximum { get; }

    /// <summary>The same value as <see cref="Maximum"/>, under Odin's name.</summary>
    public double MaxValue => Maximum;

    /// <summary>The member that supplies the maximum, or null for a fixed maximum.</summary>
    public string? Expression { get; }

    /// <summary>The exact decimal representation when the maximum is within the decimal range.</summary>
    public decimal? ExactMaximum { get; }
}
