using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

// [Range] draws a slider with a number field beside it; typing and label scrubbing stay between the bounds too.
/// <summary>Demonstrates bounded numeric property editors.</summary>
public sealed class RangeDemo
{
    /// <summary>Volume constrained to the normalized range.</summary>
    [Range(0, 1)] public float Volume { get; set; } = 0.5f;

    /// <summary>Level constrained to values from one through ninety-nine.</summary>
    [Range(1, 99)] public int Level { get; set; } = 1;

    /// <summary>The upper limit the members below read live; drag it and their sliders follow.</summary>
    [Range(1, 50)] public int Capacity { get; set; } = 20;

    /// <summary>Fixed minimum, maximum read from <see cref="Capacity"/>.</summary>
    [Range(0, nameof(Capacity))] public int Used { get; set; } = 5;

    /// <summary>Both limits read from members.</summary>
    [Range(nameof(Low), nameof(Capacity))] public int Reserve { get; set; } = 10;

    /// <summary>The lower limit of <see cref="Reserve"/>.</summary>
    public int Low => 2;
}
