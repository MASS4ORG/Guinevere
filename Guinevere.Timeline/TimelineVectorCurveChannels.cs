using System.Collections.Immutable;
using System.Numerics;
using JetBrains.Annotations;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Projects a vector curve into independently editable scalar component lanes.</summary>
[PublicAPI]
public sealed class TimelineVectorCurveChannels
{
    readonly Guid _x = Guid.NewGuid();
    readonly Guid _y = Guid.NewGuid();
    readonly Guid _z = Guid.NewGuid();

    /// <summary>Creates three component lanes, preserving key timing, tangents and easing.</summary>
    public TimelineVectorCurveChannels(string name, TimelineCurve<Vector3> curve)
    {
        ArgumentNullException.ThrowIfNull(curve);
        if (!ReferenceEquals(curve.ValueSemantics, TimelineSemantics.Vector3))
        {
            throw new ArgumentException("Component lanes require standard vector interpolation.", nameof(curve));
        }
        Channels = [Create(_x, name + ".X", curve, static value => value.X),
            Create(_y, name + ".Y", curve, static value => value.Y),
            Create(_z, name + ".Z", curve, static value => value.Z)];
    }

    /// <summary>Gets the initial lanes to register with the shared curve history.</summary>
    public ImmutableArray<TimelineCurveChannel> Channels { get; }

    /// <summary>Builds a vector source from current lane snapshots, including transient drag previews.</summary>
    public ITimelineCurve<Vector3> Resolve(IEnumerable<TimelineCurveChannel> channels)
    {
        var snapshot = channels.ToDictionary(static channel => channel.Id);
        return new Components(snapshot[_x].Curve, snapshot[_y].Curve, snapshot[_z].Curve);
    }

    static TimelineCurveChannel Create(Guid id, string name, TimelineCurve<Vector3> curve,
        Func<Vector3, double> component) => new(id, name, new TimelineCurve<double>(curve.Keys.Select(key =>
        new TimelineKeyframe<double>(key.Time, component(key.Value), component(key.InTangent),
            component(key.OutTangent), key.Interpolation, key.Easing)
        {
            BezierControl1 = key.BezierControl1,
            BezierControl2 = key.BezierControl2
        }), TimelineSemantics.Scalar));

    sealed class Components(TimelineCurve<double> x, TimelineCurve<double> y, TimelineCurve<double> z)
        : ITimelineCurve<Vector3>
    {
        /// <summary>Samples each component at the same exact source time.</summary>
        public Vector3 Evaluate(TimelineTime time) => new((float)x.Evaluate(time), (float)y.Evaluate(time),
            (float)z.Evaluate(time));
    }
}
