namespace MASS4.Attributes;

/// <summary>Displays a numeric interval as a pair of bounded sliders.</summary>
public sealed class MinMaxSliderAttribute : Attribute
{
    /// <summary>Creates a slider annotation with finite increasing bounds.</summary>
    public MinMaxSliderAttribute(float min, float max)
    {
        if (!float.IsFinite(min) || !float.IsFinite(max) || max <= min)
        {
            throw new ArgumentOutOfRangeException(nameof(max));
        }

        Min = min;
        Max = max;
    }

    /// <summary>The inclusive lower limit.</summary>
    public float Min { get; }
    /// <summary>The inclusive upper limit.</summary>
    public float Max { get; }
}
