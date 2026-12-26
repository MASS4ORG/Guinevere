using System.Collections.Immutable;
using System.Numerics;

namespace MASS4.Timeline;

/// <summary>Interpolation used after a keyframe.</summary>
public enum TimelineInterpolation
{
    /// <summary>Holds the previous value.</summary>
    Step,
    /// <summary>Interpolates linearly.</summary>
    Linear,
    /// <summary>Uses value tangents in a cubic Hermite segment.</summary>
    CubicHermite
}

/// <summary>Remaps the normalized time within a curve segment.</summary>
public enum TimelineEasing
{
    /// <summary>Uses unmodified segment time.</summary>
    None,
    /// <summary>Starts slowly.</summary>
    EaseIn,
    /// <summary>Ends slowly.</summary>
    EaseOut,
    /// <summary>Starts and ends slowly.</summary>
    EaseInOut,
    /// <summary>Uses the keyframe's cubic Bezier time and value controls.</summary>
    CubicBezier
}

/// <summary>A typed keyframe with tangents measured in value units per second.</summary>
public sealed record TimelineKeyframe<T>(TimelineTime Time, T Value, T InTangent, T OutTangent,
    TimelineInterpolation Interpolation = TimelineInterpolation.Linear, TimelineEasing Easing = TimelineEasing.None)
{
    /// <summary>Gets the first normalized Bezier easing control point.</summary>
    public Vector2 BezierControl1 { get; init; } = new(0.25f, 0.25f);
    /// <summary>Gets the second normalized Bezier easing control point.</summary>
    public Vector2 BezierControl2 { get; init; } = new(0.75f, 0.75f);
}

/// <summary>Defines interpolation for a value type.</summary>
public interface ITimelineValueSemantics<T>
{
    /// <summary>Interpolates between values and tangents.</summary>
    T Interpolate(TimelineKeyframe<T> left, TimelineKeyframe<T> right, double amount, double seconds);
}

/// <summary>An immutable, ordered curve with host-supplied value semantics.</summary>
public sealed class TimelineCurve<T>
{
    readonly ITimelineValueSemantics<T> semantics;
    /// <summary>Gets the value interpolation policy retained when an editor rebuilds the curve.</summary>
    public ITimelineValueSemantics<T> ValueSemantics => semantics;
    /// <summary>Gets the ordered keyframes.</summary>
    public ImmutableArray<TimelineKeyframe<T>> Keys { get; }
    /// <summary>Creates a curve with unique key times.</summary>
    public TimelineCurve(IEnumerable<TimelineKeyframe<T>> keys, ITimelineValueSemantics<T> semantics)
    {
        this.semantics = semantics ?? throw new ArgumentNullException(nameof(semantics));
        Keys = [.. keys.OrderBy(static k => k.Time)];
        if (Keys.IsEmpty)
        {
            throw new ArgumentException("A curve needs at least one key.", nameof(keys));
        }

        for (var i = 1; i < Keys.Length; i++)
        {
            if (Keys[i - 1].Time == Keys[i].Time)
            {
                throw new ArgumentException("Key times must be unique.", nameof(keys));
            }
        }
    }
    /// <summary>Samples the curve, holding the first and last values outside its range.</summary>
    public T Evaluate(TimelineTime time)
    {
        if (time <= Keys[0].Time)
        {
            return Keys[0].Value;
        }

        if (time >= Keys[^1].Time)
        {
            return Keys[^1].Value;
        }

        var low = 1; var high = Keys.Length - 1;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (Keys[middle].Time < time)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }
        var right = Keys[low];
        if (time == right.Time)
        {
            return right.Value;
        }

        var left = Keys[low - 1];
        if (left.Interpolation == TimelineInterpolation.Step)
        {
            return left.Value;
        }

        var seconds = (right.Time - left.Time).TotalSeconds;
        var amount = (time - left.Time).TotalSeconds / seconds;
        amount = left.Easing switch
        {
            TimelineEasing.EaseIn => amount * amount,
            TimelineEasing.EaseOut => 1 - (1 - amount) * (1 - amount),
            TimelineEasing.EaseInOut => amount * amount * (3 - 2 * amount),
            TimelineEasing.CubicBezier => BezierEase(amount, left.BezierControl1, left.BezierControl2),
            _ => amount
        };
        return semantics.Interpolate(left, right, amount, seconds);
    }

    static double BezierEase(double x, Vector2 first, Vector2 second)
    {
        if (!float.IsFinite(first.X) || !float.IsFinite(first.Y) || !float.IsFinite(second.X) ||
            !float.IsFinite(second.Y))
        {
            throw new ArgumentException("Bezier easing controls must be finite.");
        }

        var x1 = Math.Clamp(first.X, 0, 1);
        var x2 = Math.Clamp(second.X, 0, 1);
        var low = 0d;
        var high = 1d;
        for (var i = 0; i < 32; i++)
        {
            var mid = (low + high) / 2;
            if (Bezier(mid, x1, x2) < x)
            {
                low = mid;
            }
            else
            {
                high = mid;
            }
        }
        return Bezier((low + high) / 2, first.Y, second.Y);
    }

    static double Bezier(double t, double a, double b) =>
        3 * (1 - t) * (1 - t) * t * a + 3 * (1 - t) * t * t * b + t * t * t;
}

/// <summary>Common typed curve interpolation semantics.</summary>
public static class TimelineSemantics
{
    /// <summary>Gets scalar linear and cubic Hermite semantics.</summary>
    public static ITimelineValueSemantics<double> Scalar { get; } = new ScalarSemantics();
    /// <summary>Gets vector linear and cubic Hermite semantics.</summary>
    public static ITimelineValueSemantics<Vector3> Vector3 { get; } = new VectorSemantics();
    /// <summary>Gets shortest-path quaternion interpolation semantics.</summary>
    public static ITimelineValueSemantics<Quaternion> Quaternion { get; } = new QuaternionSemantics();
    /// <summary>Creates semantics that hold values until the next key.</summary>
    public static ITimelineValueSemantics<T> Discrete<T>() => new DiscreteSemantics<T>();
    static (double A, double B, double C, double D) Coefficients(double t, double seconds)
    {
        var t2 = t * t; var t3 = t2 * t;
        return (2 * t3 - 3 * t2 + 1, (t3 - 2 * t2 + t) * seconds, -2 * t3 + 3 * t2, (t3 - t2) * seconds);
    }
    sealed class ScalarSemantics : ITimelineValueSemantics<double>
    {
        /// <summary>Implements the value semantics contract.</summary>
        public double Interpolate(TimelineKeyframe<double> l, TimelineKeyframe<double> r, double t, double seconds)
        {
            if (l.Interpolation != TimelineInterpolation.CubicHermite)
            {
                return l.Value + (r.Value - l.Value) * t;
            }

            var (a, b, c, d) = Coefficients(t, seconds);
            return a * l.Value + b * l.OutTangent + c * r.Value + d * r.InTangent;
        }
    }
    sealed class VectorSemantics : ITimelineValueSemantics<Vector3>
    {
        /// <summary>Implements the value semantics contract.</summary>
        public Vector3 Interpolate(TimelineKeyframe<Vector3> l, TimelineKeyframe<Vector3> r, double t, double seconds)
        {
            if (l.Interpolation != TimelineInterpolation.CubicHermite)
            {
                return System.Numerics.Vector3.Lerp(l.Value, r.Value, (float)t);
            }

            var (a, b, c, d) = Coefficients(t, seconds);
            return l.Value * (float)a + l.OutTangent * (float)b + r.Value * (float)c + r.InTangent * (float)d;
        }
    }
    sealed class QuaternionSemantics : ITimelineValueSemantics<Quaternion>
    {
        /// <summary>Implements the value semantics contract.</summary>
        public Quaternion Interpolate(TimelineKeyframe<Quaternion> l, TimelineKeyframe<Quaternion> r, double t,
            double seconds)
        {
            if (l.Interpolation == TimelineInterpolation.CubicHermite)
            {
                throw new NotSupportedException("Quaternion Hermite interpolation requires custom semantics.");
            }

            return System.Numerics.Quaternion.Normalize(System.Numerics.Quaternion.Slerp(l.Value, r.Value, (float)t));
        }
    }
    sealed class DiscreteSemantics<T> : ITimelineValueSemantics<T>
    {
        /// <summary>Implements the value semantics contract.</summary>
        public T Interpolate(TimelineKeyframe<T> l, TimelineKeyframe<T> r, double t, double seconds) => l.Value;
    }
}
