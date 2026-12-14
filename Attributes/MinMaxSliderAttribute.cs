namespace MASS4.Attributes;

/// <summary>Displays a numeric interval as a pair of bounded sliders.</summary>
public sealed class MinMaxSliderAttribute : Attribute
{
    /// <summary>Creates a slider annotation with finite increasing bounds.</summary>
    public MinMaxSliderAttribute(float min, float max, bool showFields = false)
    {
        if (!float.IsFinite(min) || !float.IsFinite(max) || max <= min)
        {
            throw new ArgumentOutOfRangeException(nameof(max));
        }

        Min = min;
        Max = max;
        ShowFields = showFields;
    }

    /// <summary>Creates a slider with a fixed lower limit and a member-provided upper limit.</summary>
    public MinMaxSliderAttribute(float min, string maxGetter, bool showFields = false)
    {
        Min = min;
        MaxGetter = maxGetter;
        ShowFields = showFields;
    }

    /// <summary>Creates a slider with member-provided lower and fixed upper limits.</summary>
    public MinMaxSliderAttribute(string minGetter, float max, bool showFields = false)
    {
        MinGetter = minGetter;
        Max = max;
        ShowFields = showFields;
    }

    /// <summary>Creates a slider whose lower and upper limits come from member references.</summary>
    public MinMaxSliderAttribute(string minGetter, string maxGetter, bool showFields = false)
    {
        MinGetter = minGetter;
        MaxGetter = maxGetter;
        ShowFields = showFields;
    }

    /// <summary>Creates a slider whose limits come from a member returning a two-component vector or numeric range.</summary>
    public MinMaxSliderAttribute(string minMaxGetter, bool showFields = false)
    {
        MinMaxGetter = minMaxGetter;
        ShowFields = showFields;
    }

    /// <summary>The inclusive lower limit.</summary>
    public float Min { get; }
    /// <summary>The inclusive upper limit.</summary>
    public float Max { get; }

    /// <summary>The optional member reference that supplies the lower limit.</summary>
    public string? MinGetter { get; }

    /// <summary>The optional member reference that supplies the upper limit.</summary>
    public string? MaxGetter { get; }

    /// <summary>The optional member reference that supplies both limits as a two-component value.</summary>
    public string? MinMaxGetter { get; }

    /// <summary>Whether to show editable numeric fields for the range endpoints.</summary>
    public bool ShowFields { get; }
}
