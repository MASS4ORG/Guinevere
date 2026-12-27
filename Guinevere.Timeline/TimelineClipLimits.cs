using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Exact geometry that stops dragged clips at their neighbours instead of letting them overlap.</summary>
static class TimelineClipLimits
{
    /// <summary>
    /// Returns the delta nearest to the request that lies in no forbidden open interval and is not below the minimum.
    /// </summary>
    internal static TimelineTime NearestFree(TimelineTime requested,
        IEnumerable<(TimelineTime From, TimelineTime To)> forbidden, TimelineTime? minimum)
    {
        var delta = minimum is { } floor && requested < floor ? floor : requested;
        foreach (var (from, to) in Merge(forbidden))
        {
            if (delta <= from || delta >= to) { continue; }
            var reachable = minimum is not { } lowest || from >= lowest;
            return reachable && delta - from < to - delta ? from : to;
        }

        return delta;
    }

    /// <summary>Clamps a time to optional bounds, or returns the fallback when the bounds leave no room.</summary>
    internal static TimelineTime Clamp(TimelineTime time, TimelineTime? lowest, TimelineTime? highest,
        TimelineTime fallback)
    {
        if (lowest is { } low && highest is { } high && low > high) { return fallback; }
        if (lowest is { } minimum && time < minimum) { return minimum; }
        return highest is { } maximum && time > maximum ? maximum : time;
    }

    static List<(TimelineTime From, TimelineTime To)> Merge(
        IEnumerable<(TimelineTime From, TimelineTime To)> intervals)
    {
        var merged = new List<(TimelineTime From, TimelineTime To)>();
        foreach (var next in intervals.OrderBy(static interval => interval.From))
        {
            // Intervals that only touch stay separate: the shared endpoint is a flush fit between two clips.
            if (merged.Count == 0 || next.From >= merged[^1].To) { merged.Add(next); }
            else if (next.To > merged[^1].To) { merged[^1] = (merged[^1].From, next.To); }
        }

        return merged;
    }
}
