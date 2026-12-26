using System.Collections.Immutable;
using System.Numerics;

namespace MASS4.Timeline;

/// <summary>A clip active at a timeline position.</summary>
public readonly record struct TimelineSample(TimelineTrack Track, TimelineClip Clip, TimelineTime SourceTime,
    double Weight);

/// <summary>Evaluates timeline positions without dispatching events.</summary>
public static class TimelineEvaluator
{
    /// <summary>Returns active clips in document order for a seek or preview.</summary>
    public static ImmutableArray<TimelineSample> Sample(TimelineDocument document, TimelineTime time)
    {
        var result = ImmutableArray.CreateBuilder<TimelineSample>();
        foreach (var track in document.Tracks)
        {
            SampleTrack(track, time, result);
        }

        return result.ToImmutable();
    }
    static void SampleTrack(TimelineTrack track, TimelineTime time, ImmutableArray<TimelineSample>.Builder result)
    {
        if (track.IsMuted)
        {
            return;
        }

        foreach (var clip in track.Clips)
        {
            if (!clip.Range.Contains(time))
            {
                continue;
            }

            var elapsed = time - clip.Start;
            var envelope = clip.BlendEnvelope;
            var fadeElapsed = elapsed;
            var fadeDuration = clip.Duration;
            var fadeIn = clip.FadeIn;
            var fadeOut = clip.FadeOut;
            if (envelope is not null)
            {
                fadeElapsed += envelope.Offset;
                fadeDuration = envelope.Duration;
                fadeIn = envelope.FadeIn;
                fadeOut = envelope.FadeOut;
            }
            var weight = clip.Weight;
            if (fadeIn > TimelineTime.Zero)
            {
                weight *= Math.Clamp(fadeElapsed.TotalSeconds / fadeIn.TotalSeconds, 0, 1);
            }

            if (fadeOut > TimelineTime.Zero)
            {
                weight *= Math.Clamp((fadeDuration - fadeElapsed).TotalSeconds / fadeOut.TotalSeconds, 0, 1);
            }

            result.Add(new TimelineSample(track, clip, clip.MapSourceTime(time), weight));
        }
        foreach (var child in track.Children)
        {
            SampleTrack(child, time, result);
        }
    }
    /// <summary>Returns markers crossed in traversal order, excluding the origin and including the
    /// destination.</summary>
    public static ImmutableArray<TimelineMarker> TraverseMarkers(TimelineDocument document, TimelineTime from,
        TimelineTime to)
    {
        return to > from
            ? [.. document.Markers.Where(m => m.Time > from && m.Time <= to).OrderBy(m => m.Time)]
            : to < from ? [.. document.Markers.Where(m => m.Time < from && m.Time >= to).OrderByDescending(m
                => m.Time)] : [];
    }
}

/// <summary>An explicitly supplied host clock.</summary>
public interface ITimelineClock
{
    /// <summary>Gets the current timeline position.</summary>
    TimelineTime Position { get; }
}

/// <summary>An explicit destination for a sampled value.</summary>
public interface ITimelineBinding<in T>
{
    /// <summary>Applies a value to its host-owned target.</summary>
    void Apply(T value);
}

/// <summary>A scene-independent local transform value.</summary>
public readonly record struct TimelineTransform(Vector3 Position, Quaternion Rotation, Vector3 Scale);

/// <summary>Provides deterministic weighted blending of timeline values.</summary>
public static class TimelineBlend
{
    /// <summary>Blends scalar values using nonnegative weights.</summary>
    public static double Scalar(IEnumerable<(double Value, double Weight)> values)
    {
        var items = values.ToArray();
        var maximum = MaximumWeight(items.Select(static item => item.Weight));
        double average = 0, total = 0;
        foreach (var (value, weight) in items)
        {
            if (weight <= 0) { continue; }
            if (!double.IsFinite(value)) { throw new ArgumentException("Values must be finite."); }
            var normalized = weight / maximum;
            if (normalized <= 0) { continue; }
            var fraction = normalized / (total + normalized);
            average = average * (1 - fraction) + value * fraction;
            total += normalized;
        }
        return average;
    }
    /// <summary>Blends vectors using nonnegative weights.</summary>
    public static Vector3 Vector(IEnumerable<(Vector3 Value, double Weight)> values)
    {
        var items = values.ToArray();
        var maximum = MaximumWeight(items.Select(static item => item.Weight));
        double x = 0, y = 0, z = 0, total = 0;
        foreach (var (value, weight) in items)
        {
            if (weight <= 0) { continue; }
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z))
            {
                throw new ArgumentException("Vectors must be finite.");
            }
            var normalized = weight / maximum;
            if (normalized <= 0) { continue; }
            var fraction = normalized / (total + normalized);
            x = x * (1 - fraction) + value.X * fraction;
            y = y * (1 - fraction) + value.Y * fraction;
            z = z * (1 - fraction) + value.Z * fraction;
            total += normalized;
        }
        return new Vector3((float)x, (float)y, (float)z);
    }
    /// <summary>Blends rotations in a common quaternion hemisphere.</summary>
    public static Quaternion Rotation(IEnumerable<(Quaternion Value, double Weight)> values)
    {
        var items = values.ToArray();
        var maximum = MaximumWeight(items.Select(static item => item.Weight));
        var sum = Vector4.Zero; Quaternion reference = default; var found = false;
        foreach (var (Value, Weight) in items)
        {
            CheckWeight(Weight);
            if (Weight <= 0)
            {
                continue;
            }

            var q = NormalizeRotation(Value);
            if (!found) { reference = q; found = true; }
            sum += WeightedRotation(q, reference, Weight / maximum);
        }
        return !found || sum.LengthSquared() < 1e-12f
            ? throw new ArgumentException("A positive total weight is required.")
            : Quaternion.Normalize(new Quaternion(sum.X, sum.Y, sum.Z, sum.W));
    }
    static Quaternion NormalizeRotation(Quaternion value)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) ||
            !float.IsFinite(value.Z) || !float.IsFinite(value.W) ||
            !float.IsFinite(value.LengthSquared()) || value.LengthSquared() < 1e-12f)
        {
            throw new ArgumentException("A rotation must be finite and have a usable nonzero length.");
        }
        return Quaternion.Normalize(value);
    }
    static Vector4 WeightedRotation(Quaternion value, Quaternion reference, double weight)
    {
        var sign = Quaternion.Dot(reference, value) < 0 ? -1f : 1f;
        return new Vector4(value.X, value.Y, value.Z, value.W) * ((float)weight * sign);
    }
    /// <summary>Blends position, rotation, and scale independently.</summary>
    public static TimelineTransform Transform(IEnumerable<(TimelineTransform Value, double Weight)> values)
    {
        var items = values.ToArray();
        return new TimelineTransform(Vector(items.Select(static x => (x.Value.Position, x.Weight))),
            Rotation(items.Select(static x => (x.Value.Rotation, x.Weight))), Vector(items.Select(static x
                => (x.Value.Scale, x.Weight))));
    }
    /// <summary>Selects the highest-weight value, breaking ties by input order.</summary>
    public static T Discrete<T>(IEnumerable<(T Value, double Weight)> values)
    {
        var found = false; var best = 0d; T result = default!;
        foreach (var (Value, Weight) in values)
        {
            CheckWeight(Weight); if (Weight > best)
            {
                found = true; best =
            Weight; result = Value;
            }
        }
        return found ? result : throw new ArgumentException("A positive weight is required.");
    }
    static void CheckWeight(double weight)
    {
        if (!double.IsFinite(weight) || weight < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(weight));
        }
    }

    static double MaximumWeight(IEnumerable<double> weights)
    {
        var maximum = 0d;
        foreach (var weight in weights)
        {
            CheckWeight(weight);
            maximum = Math.Max(maximum, weight);
        }
        return maximum > 0 ? maximum : throw new ArgumentException("A positive total weight is required.");
    }
}
