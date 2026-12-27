using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Finds the nearest snap target within a pixel tolerance.</summary>
public static class TimelineSnap
{
    /// <summary>Snaps to an exact candidate without rounding frame or sample times through seconds.</summary>
    public static TimelineTime Nearest(TimelineTime time, IEnumerable<TimelineTime> candidates,
        double pixelsPerSecond, double tolerancePixels, bool bypass = false)
    {
        if (bypass || !ValidScale(pixelsPerSecond, tolerancePixels))
        {
            return time;
        }
        var best = time;
        TimelineTime? bestDistance = null;
        foreach (var candidate in candidates)
        {
            var delta = candidate >= time ? candidate - time : time - candidate;
            if (delta.TotalSeconds * pixelsPerSecond <= tolerancePixels &&
                (bestDistance is null || delta < bestDistance.Value ||
                 (delta == bestDistance.Value && candidate < best)))
            {
                best = candidate;
                bestDistance = delta;
            }
        }
        return best;
    }

    /// <summary>Returns the nearest candidate, resolving ties toward the earlier time.</summary>
    public static double Nearest(double time, IEnumerable<double> candidates, double pixelsPerSecond,
        double tolerancePixels, bool bypass = false)
    {
        if (bypass || !double.IsFinite(time) || !ValidScale(pixelsPerSecond, tolerancePixels))
        {
            return time;
        }
        var best = time;
        var distance = tolerancePixels / pixelsPerSecond;
        var found = false;
        foreach (var candidate in candidates)
        {
            var delta = Math.Abs(candidate - time);
            if (double.IsFinite(candidate) && delta <= distance && (!found || delta < distance || candidate < best))
            {
                best = candidate;
                distance = delta;
                found = true;
            }
        }
        return best;
    }

    static bool ValidScale(double pixelsPerSecond, double tolerancePixels) =>
        double.IsFinite(pixelsPerSecond) && pixelsPerSecond > 0 &&
        double.IsFinite(tolerancePixels) && tolerancePixels >= 0;
}
