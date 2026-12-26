namespace Guinevere.Timeline;

/// <summary>Maps timeline seconds to horizontal logical pixels using a double precision origin.</summary>
public sealed class TimelineViewport
{
    /// <summary>Gets the first visible time in seconds.</summary>
    public double Start { get; private set; }
    /// <summary>Gets the horizontal scale in logical pixels per second.</summary>
    public double PixelsPerSecond { get; private set; } = 100;
    /// <summary>Gets or sets the vertical track scroll offset in logical pixels.</summary>
    public double VerticalOffset { get; set; }

    /// <summary>Sets a finite origin and positive scale.</summary>
    public void SetView(double start, double pixelsPerSecond)
    {
        if (!double.IsFinite(start) || !double.IsFinite(pixelsPerSecond) || pixelsPerSecond <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pixelsPerSecond));
        }
        Start = start;
        PixelsPerSecond = Math.Clamp(pixelsPerSecond, 0.000001, 1000000);
    }

    /// <summary>Converts a time in seconds to a viewport-relative coordinate.</summary>
    public double ToPixel(double seconds) => (seconds - Start) * PixelsPerSecond;
    /// <summary>Converts a viewport-relative coordinate to seconds.</summary>
    public double ToTime(double pixel) => Start + pixel / PixelsPerSecond;
    /// <summary>Pans by a logical pixel delta.</summary>
    public void Pan(double pixels) => SetView(Start - pixels / PixelsPerSecond, PixelsPerSecond);
    /// <summary>Changes scale while keeping the time under the anchor fixed.</summary>
    public void ZoomAt(double anchor, double factor)
    {
        if (!double.IsFinite(anchor) || !double.IsFinite(factor) || factor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(factor));
        }
        var time = ToTime(anchor);
        var scale = Math.Clamp(PixelsPerSecond * factor, 0.000001, 1000000);
        SetView(time - anchor / scale, scale);
    }
    /// <summary>Fits a nonempty time range in the available width.</summary>
    public void Fit(double start, double end, double width)
    {
        if (!double.IsFinite(start) || !double.IsFinite(end) || !double.IsFinite(width) || end <= start || width <= 0)
        {
            return;
        }
        SetView(start, width / (end - start));
    }
}
