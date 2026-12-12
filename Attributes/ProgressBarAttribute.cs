namespace MASS4.Attributes;

/// <summary>Displays a numeric value as a progress bar using the supplied value bounds.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = true)]
public sealed class ProgressBarAttribute(float min = 0f, float max = 100f) : Attribute
{
    /// <summary>The value represented by an empty bar.</summary>
    public float Min { get; } = min;

    /// <summary>The value represented by a full bar.</summary>
    public float Max { get; } = max;
}
