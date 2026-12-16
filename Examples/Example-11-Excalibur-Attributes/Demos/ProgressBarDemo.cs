using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

/// <summary>Demonstrates draggable progress bars with colors, segments and custom value text.</summary>
public sealed class ProgressBarDemo
{
    /// <summary>Click or drag the bar to set the value.</summary>
    [ProgressBar(0, 100)]
    public float ImportProgress { get; set; } = 42;

    /// <summary>A signed range with its label at the left end.</summary>
    [ProgressBar(-1, 1, ValueLabelAlignment = ProgressBarAlignment.Left)]
    public float SignalLevel { get; set; } = 0.2f;

    /// <summary>An integer bar drawn as one segment per step, in a custom color.</summary>
    [ProgressBar(0, 10, 0.2f, 0.7f, 0.3f, Segmented = true, Height = 18)]
    public int CompletedSteps { get; set; } = 6;

    /// <summary>The fill color follows the value, and the label text comes from a method.</summary>
    [ProgressBar(0, 100, ColorGetter = nameof(HealthColor), CustomValueStringGetter = nameof(HealthText))]
    public int Health { get; set; } = 70;

    /// <summary>The upper bound is read from a member.</summary>
    [ProgressBar(0, nameof(Capacity), ValueLabelAlignment = ProgressBarAlignment.Right)]
    public int Load { get; set; } = 30;

    /// <summary>The bound of <see cref="Load"/>.</summary>
    [Range(10, 200)]
    public int Capacity { get; set; } = 120;

    /// <summary>A read-only bar only shows its value.</summary>
    [ProgressBar(0, 100, DrawValueLabel = false), ReadOnly]
    public float Download { get; set; } = 64;

    Guinevere.Color HealthColor(double value) => value switch
    {
        < 30 => Guinevere.Color.FromArgb(255, 200, 60, 50),
        < 60 => Guinevere.Color.FromArgb(255, 220, 160, 40),
        _ => Guinevere.Color.FromArgb(255, 70, 170, 90),
    };

    string HealthText(double value) => $"{value:0} / 100 HP";
}
