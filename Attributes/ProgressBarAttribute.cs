namespace MASS4.Attributes;

/// <summary>Displays a numeric value as a progress bar using the supplied value bounds.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = true)]
public sealed class ProgressBarAttribute(float min = 0f, float max = 100f) : Attribute
{
    /// <summary>The value represented by an empty bar.</summary>
    public float Min { get; } = min;

    /// <summary>The value represented by a full bar.</summary>
    public float Max { get; } = max;

    /// <summary>Creates a progress bar whose lower bound comes from a member reference.</summary>
    public ProgressBarAttribute(string minGetter, float max) : this(0f, max) => MinGetter = minGetter;

    /// <summary>Creates a progress bar whose upper bound comes from a member reference.</summary>
    public ProgressBarAttribute(float min, string maxGetter) : this(min, 100f) => MaxGetter = maxGetter;

    /// <summary>Creates a progress bar whose bounds come from member references.</summary>
    public ProgressBarAttribute(string minGetter, string maxGetter) : this(0f, 100f)
    {
        MinGetter = minGetter;
        MaxGetter = maxGetter;
    }

    /// <summary>The optional member reference that supplies the lower bound.</summary>
    public string? MinGetter { get; }

    /// <summary>The optional member reference that supplies the upper bound.</summary>
    public string? MaxGetter { get; }
}
