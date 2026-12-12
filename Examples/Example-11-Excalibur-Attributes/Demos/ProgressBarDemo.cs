using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

/// <summary>Demonstrates progress tracks scaled to explicit value bounds.</summary>
public sealed class ProgressBarDemo
{
    /// <summary>Updates progress from zero to one hundred.</summary>
    [ProgressBar(0, 100)]
    public float ImportProgress { get; set; } = 42;

    /// <summary>Updates progress from a signed range.</summary>
    [ProgressBar(-1, 1)]
    public float SignalLevel { get; set; } = 0.2f;

    /// <summary>A range-limited progress value that can be scrubbed.</summary>
    [Range(0, 10), ProgressBar(0, 10)]
    public int CompletedSteps { get; set; } = 6;
}
