using JetBrains.Annotations;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Maps timeline seconds to horizontal logical pixels using a double precision origin.</summary>
[PublicAPI]
public sealed class TimelineViewport
{
    double _minimumTime;
    bool _allowNegativeTime;
    /// <summary>Gets or sets the rational frame rate used for exact frame snapping.</summary>
    [PublicAPI]
    public TimelineFrameRate FrameRate { get; set; } = new(30);
    /// <summary>Gets or sets whether edits snap to exact frame boundaries.</summary>
    [PublicAPI]
    public bool SnapToFrames { get; set; }
    /// <summary>Gets or sets whether the ruler draws frame grid lines.</summary>
    [PublicAPI]
    public bool ShowFrameGrid { get; set; }
    /// <summary>Gets or sets the earliest visible time when negative time is disabled.</summary>
    [PublicAPI]
    public double MinimumTime
    {
        get => _minimumTime;
        set
        {
            if (!double.IsFinite(value)) { throw new ArgumentOutOfRangeException(nameof(value)); }
            _minimumTime = value;
            if (!_allowNegativeTime && Start < value) { Start = value; }
        }
    }
    /// <summary>Gets or sets whether the view may extend before zero.</summary>
    [PublicAPI]
    public bool AllowNegativeTime
    {
        get => _allowNegativeTime;
        set
        {
            _allowNegativeTime = value;
            if (!value && Start < MinimumTime) { Start = MinimumTime; }
        }
    }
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
        Start = AllowNegativeTime ? start : Math.Max(MinimumTime, start);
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

    /// <summary>Quantizes time to the nearest frame while retaining the rational frame clock.</summary>
    [PublicAPI]
    public TimelineTime Quantize(TimelineTime time)
    {
        if (!SnapToFrames || FrameRate.Numerator <= 0 || FrameRate.Denominator <= 0)
        {
            return time;
        }

        var (index, remainder, denominator) = DivideIntoFrames(time);
        var twiceRemainder = Int128.Abs(remainder) * 2;
        if (twiceRemainder > denominator || twiceRemainder == denominator && index % 2 != 0)
        {
            index += Int128.Sign(remainder);
        }
        return FrameRate.AtFrame(checked((long)index));
    }

    internal TimelineTime Place(TimelineTime time)
    {
        var result = Quantize(time);
        return AllowNegativeTime ? result : Max(result, SnapAtOrAfter(TimelineTime.FromSeconds(MinimumTime)));
    }

    internal TimelineTime SnapAtOrAfter(TimelineTime time)
    {
        if (!SnapToFrames || FrameRate.Numerator <= 0) { return time; }
        var (index, remainder, _) = DivideIntoFrames(time);
        return FrameRate.AtFrame(checked((long)(remainder > 0 ? index + 1 : index)));
    }

    internal TimelineTime SnapAtOrBefore(TimelineTime time)
    {
        if (!SnapToFrames || FrameRate.Numerator <= 0) { return time; }
        var (index, remainder, _) = DivideIntoFrames(time);
        return FrameRate.AtFrame(checked((long)(remainder < 0 ? index - 1 : index)));
    }

    internal TimelineTime PlacementDelta(TimelineTime earliest, TimelineTime delta) => AllowNegativeTime
        ? delta
        : Max(delta, SnapAtOrAfter(TimelineTime.FromSeconds(MinimumTime)) - earliest);

    (Int128 Index, Int128 Remainder, Int128 Denominator) DivideIntoFrames(TimelineTime time)
    {
        var numerator = (Int128)time.Numerator * FrameRate.Numerator;
        var denominator = (Int128)time.Denominator * FrameRate.Denominator;
        return (numerator / denominator, numerator % denominator, denominator);
    }

    static TimelineTime Max(TimelineTime left, TimelineTime right) => left >= right ? left : right;
}
