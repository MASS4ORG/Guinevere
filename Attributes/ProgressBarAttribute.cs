namespace MASS4.Attributes;

/// <summary>
/// Draws a numeric member as a progress bar that is also its editor: clicking or dragging the bar sets the value,
/// unless the member is read only. Bounds, colors and the value label can come from members of the owner.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = true)]
public sealed class ProgressBarAttribute(float min = 0f, float max = 100f, float r = 0.15f, float g = 0.47f,
    float b = 0.74f) : Attribute
{
    /// <summary>Creates a progress bar whose lower bound comes from a member reference.</summary>
    public ProgressBarAttribute(string minGetter, float max, float r = 0.15f, float g = 0.47f, float b = 0.74f)
        : this(0f, max, r, g, b) => MinGetter = minGetter;

    /// <summary>Creates a progress bar whose upper bound comes from a member reference.</summary>
    public ProgressBarAttribute(float min, string maxGetter, float r = 0.15f, float g = 0.47f, float b = 0.74f)
        : this(min, 100f, r, g, b) => MaxGetter = maxGetter;

    /// <summary>Creates a progress bar whose bounds come from member references.</summary>
    public ProgressBarAttribute(string minGetter, string maxGetter, float r = 0.15f, float g = 0.47f, float b = 0.74f)
        : this(0f, 100f, r, g, b)
    {
        MinGetter = minGetter;
        MaxGetter = maxGetter;
    }

    /// <summary>The value represented by an empty bar.</summary>
    public float Min { get; } = min;

    /// <summary>The value represented by a full bar.</summary>
    public float Max { get; } = max;

    /// <summary>The optional member reference that supplies the lower bound.</summary>
    public string? MinGetter { get; }

    /// <summary>The optional member reference that supplies the upper bound.</summary>
    public string? MaxGetter { get; }

    /// <summary>The red channel of the fill, 0–1.</summary>
    public float R { get; init; } = r;

    /// <summary>The green channel of the fill, 0–1.</summary>
    public float G { get; init; } = g;

    /// <summary>The blue channel of the fill, 0–1.</summary>
    public float B { get; init; } = b;

    /// <summary>The bar's height in pixels.</summary>
    public int Height { get; init; } = 12;

    /// <summary>Whether an integer member's bar is drawn as one segment per unit instead of a continuous fill.</summary>
    public bool Segmented { get; init; }

    /// <summary>
    /// A member of the owner that returns the fill color (<c>Color</c> or <c>System.Drawing.Color</c>), taking the
    /// current value as its only argument when it is a method with a parameter; overrides <see cref="R"/>,
    /// <see cref="G"/> and <see cref="B"/>.
    /// </summary>
    public string? ColorGetter { get; init; }

    /// <summary>A member that returns the track color, resolved like <see cref="ColorGetter"/>.</summary>
    public string? BackgroundColorGetter { get; init; }

    /// <summary>
    /// A member that returns the label text, taking the current value as its only argument when it is a method with
    /// a parameter; replaces the default value label.
    /// </summary>
    public string? CustomValueStringGetter { get; init; }

    /// <summary>Whether the value is written over the bar.</summary>
    public bool DrawValueLabel { get; init; } = true;

    /// <summary>Where the value label sits on the bar.</summary>
    public ProgressBarAlignment ValueLabelAlignment { get; init; } = ProgressBarAlignment.Center;
}
