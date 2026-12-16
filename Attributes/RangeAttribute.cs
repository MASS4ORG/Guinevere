namespace MASS4.Attributes;

/// <summary>
/// Limits the range of a numeric property and draws it as a slider with a number field. Either bound can instead
/// name a member of the owner that supplies it live; a fixed bound of a member-bounded range is a plain number.
/// </summary>
/// <remarks>
/// Limits the range of a numeric property
/// </remarks>
/// <param name="min"></param>
/// <param name="max"></param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = true)]
public sealed class RangeAttribute(float min, float max) : Attribute
{
    /// <summary>Creates a range with a fixed minimum and a maximum read from the owner's member.</summary>
    /// <param name="min">The fixed minimum.</param>
    /// <param name="maxGetter">A field, property or parameterless method of the owner that returns the maximum.</param>
    public RangeAttribute(float min, string maxGetter) : this(min, float.MaxValue) => MaxGetter = maxGetter;

    /// <summary>Creates a range with a minimum read from the owner's member and a fixed maximum.</summary>
    /// <param name="minGetter">A field, property or parameterless method of the owner that returns the minimum.</param>
    /// <param name="max">The fixed maximum.</param>
    public RangeAttribute(string minGetter, float max) : this(float.MinValue, max) => MinGetter = minGetter;

    /// <summary>Creates a range whose bounds are both read from the owner's members.</summary>
    /// <param name="minGetter">A field, property or parameterless method of the owner that returns the minimum.</param>
    /// <param name="maxGetter">A field, property or parameterless method of the owner that returns the maximum.</param>
    public RangeAttribute(string minGetter, string maxGetter) : this(float.MinValue, float.MaxValue)
    {
        MinGetter = minGetter;
        MaxGetter = maxGetter;
    }

    /// <summary>
    /// Minimum value possible
    /// </summary>
    public float Min { get; init; } = min;

    /// <summary>
    /// Maximum value possible
    /// </summary>
    public float Max { get; init; } = max;

    /// <summary>The member that supplies the minimum, read every frame; null when <see cref="Min"/> is fixed.</summary>
    public string? MinGetter { get; }

    /// <summary>The member that supplies the maximum, read every frame; null when <see cref="Max"/> is fixed.</summary>
    public string? MaxGetter { get; }
}
