using System.Numerics;
using Autoformers;
using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

/// <summary>Demonstrates one dual-thumb slider editing an interval, and delayed vector editing.</summary>
public sealed class MinMaxSliderDemo
{
    /// <summary>A Vector2 interval; the thumbs never cross.</summary>
    [MinMaxSlider(0, 100)]
    public Vector2 Window { get; set; } = new(20, 60);

    /// <summary>The same interval with number fields for both ends.</summary>
    [MinMaxSlider(-50, 50, showFields: true)]
    public Vector2 Offset { get; set; } = new(-10, 25);

    /// <summary>A NumericRange of integers, snapped to whole numbers.</summary>
    [MinMaxSlider(0, 24)]
    public NumericRange<int> Hours { get; set; } = new(9, 17);

    /// <summary>Limits read from a member that returns a Vector2.</summary>
    [MinMaxSlider(nameof(Limits), showFields: true)]
    public Vector2 Bounded { get; set; } = new(5, 15);

    /// <summary>The limits of <see cref="Bounded"/>.</summary>
    public Vector2 Limits => new(0, 30);

    /// <summary>A delayed vector writes an axis only when you press Enter or click away.</summary>
    [Delayed]
    public Vector3 Position { get; set; } = new(1, 2, 3);
}
