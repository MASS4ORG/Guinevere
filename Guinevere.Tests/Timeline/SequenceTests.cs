using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks nested sequence evaluation and typed value semantics.</summary>
public sealed class SequenceTests
{
    static TimelineTime T(long n, long d = 1) => new(n, d);

    /// <summary>Nested samples use mapped source time and inherit each parent's fade and weight.</summary>
    [Fact]
    public void NestedSamplingMapsTimeAndMultipliesWeights()
    {
        var leaf = new TimelineClip { Start = T(3), Duration = T(4), SourceOffset = T(10), Weight = 0.5 };
        var child = new TimelineDocument { Tracks = [new TimelineTrack { Clips = [leaf] }] };
        var parent = new TimelineClip
        {
            Start = T(1),
            Duration = T(8),
            SourceOffset = T(2),
            PlaybackRateNumerator = 2,
            FadeIn = T(4),
            Weight = 0.8,
            PayloadKey = "child"
        };
        var root = new TimelineDocument { Tracks = [new TimelineTrack { Clips = [parent] }] };
        var samples = TimelineSequence.Sample(root, T(2), new Resolver { ["child"] = child });
        Assert.Equal(2, samples.Length);
        Assert.Equal(parent.Id, samples[0].Clip.Id);
        Assert.Equal(T(4), samples[0].SourceTime);
        Assert.Equal(0.2, samples[0].Weight, 8);
        Assert.Equal(leaf.Id, samples[1].Clip.Id);
        Assert.Equal(T(11), samples[1].SourceTime);
        Assert.Equal(0.1, samples[1].Weight, 8);
    }

    /// <summary>Muted parents suppress their clips and child tracks without resolving their payloads.</summary>
    [Fact]
    public void MutedNestedTrackIsNotSampled()
    {
        var clip = new TimelineClip { Duration = T(5), PayloadKey = "missing" };
        var root = new TimelineDocument
        {
            Tracks = [new TimelineTrack { IsMuted = true,
            Clips = [clip], Children = [new TimelineTrack { Clips = [clip] }] }]
        };
        Assert.Empty(TimelineSequence.Sample(root, T(1), new Resolver()));
    }

    /// <summary>Cycles and depth limits fail while shared nonrecursive children remain valid.</summary>
    [Fact]
    public void SequenceRejectsCyclesAndExcessDepth()
    {
        var clip = new TimelineClip { Duration = T(5), PayloadKey = "next" };
        var root = new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] };
        var cyclic = new Resolver { ["next"] = root };
        Assert.Throws<InvalidOperationException>(() => TimelineSequence.Sample(root, T(1), cyclic));
        var child = new TimelineDocument
        {
            Tracks = [new TimelineTrack { Clips = [new TimelineClip { Duration =
            T(5) }] }]
        };
        var resolver = new Resolver { ["next"] = child };
        Assert.Throws<InvalidOperationException>(() => TimelineSequence.Sample(root, T(1), resolver, 0));
        Assert.Equal(2, TimelineSequence.Sample(root, T(1), resolver, 1).Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => TimelineSequence.Sample(root, T(1), resolver, 65));
        var siblings = new TimelineDocument
        {
            Tracks = [new TimelineTrack { Clips = [clip, clip with { Id =
            Guid.NewGuid() }] }]
        };
        Assert.Equal(4, TimelineSequence.Sample(siblings, T(1), resolver, 1).Length);
    }

    /// <summary>Hermite tangents are scaled by segment duration for scalar and vector curves.</summary>
    [Fact]
    public void HermiteUsesTimeScaledTangents()
    {
        var scalar = new TimelineCurve<double>(
            [new(T(0), 0, 0, 2, TimelineInterpolation.CubicHermite), new(T(2), 2, 0, 0)], TimelineSemantics.Scalar);
        var vector = new TimelineCurve<Vector3>(
            [new(T(0), Vector3.Zero, Vector3.Zero, new Vector3(2, 0, 0), TimelineInterpolation.CubicHermite),
                new(T(2), new Vector3(2, 4, 6), Vector3.Zero, Vector3.Zero)], TimelineSemantics.Vector3);
        Assert.Equal(1.5, scalar.Evaluate(T(1)), 8);
        var value = vector.Evaluate(T(1));
        Assert.Equal(1.5f, value.X, 5);
        Assert.Equal(2f, value.Y, 5);
        Assert.Equal(3f, value.Z, 5);
    }

    /// <summary>Quaternion interpolation follows the short arc and returns a unit rotation.</summary>
    [Fact]
    public void QuaternionInterpolationUsesShortestArc()
    {
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        var opposite = new Quaternion(-rotation.X, -rotation.Y, -rotation.Z, -rotation.W);
        var curve = new TimelineCurve<Quaternion>(
            [new(T(0), Quaternion.Identity, default, default), new(T(2), opposite, default, default)],
                TimelineSemantics.Quaternion);
        var middle = curve.Evaluate(T(1));
        var expected = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4);
        Assert.InRange(MathF.Abs(Quaternion.Dot(expected, middle)), 0.99999f, 1.00001f);
        Assert.InRange(middle.Length(), 0.99999f, 1.00001f);
    }

    /// <summary>Discrete enum and object values hold until the exact next key.</summary>
    [Fact]
    public void DiscreteValuesSwitchAtKeyTime()
    {
        var first = new object();
        var second = new object();
        var objects = new TimelineCurve<object>([new(T(0), first, first, first), new(T(2), second, second, second)],
            TimelineSemantics.Discrete<object>());
        var states = new TimelineCurve<DayOfWeek>(
            [new(T(0), DayOfWeek.Monday, default, default), new(T(2), DayOfWeek.Friday, default, default)],
            TimelineSemantics.Discrete<DayOfWeek>());
        Assert.Same(first, objects.Evaluate(T(199, 100)));
        Assert.Same(second, objects.Evaluate(T(2)));
        Assert.Equal(DayOfWeek.Monday, states.Evaluate(T(1)));
        Assert.Equal(DayOfWeek.Friday, states.Evaluate(T(2)));
    }

    /// <summary>Invalid weights and empty contributions are rejected instead of producing invalid output.</summary>
    [Fact]
    public void BlendRejectsInvalidWeightsAndEmptyInputs()
    {
        Assert.Throws<ArgumentException>(static () => TimelineBlend.Scalar([]));
        Assert.Throws<ArgumentException>(static () => TimelineBlend.Vector([(Vector3.One, 0)]));
        Assert.Throws<ArgumentException>(static () => TimelineBlend.Rotation([]));
        Assert.Throws<ArgumentException>(static () => TimelineBlend.Discrete<int>([]));
        Assert.Throws<ArgumentOutOfRangeException>(static () => TimelineBlend.Scalar([(1, -1)]));
        Assert.Throws<ArgumentOutOfRangeException>(static () => TimelineBlend.Vector([(Vector3.One, double.NaN)]));
        Assert.Throws<ArgumentOutOfRangeException>(static () => TimelineBlend.Rotation([(Quaternion.Identity,
            double.PositiveInfinity)]));
        Assert.Throws<ArgumentException>(static () => TimelineBlend.Rotation([(default, 1)]));
    }

    /// <summary>Large weights and opposite quaternion signs blend into finite, stable transforms.</summary>
    [Fact]
    public void BlendHandlesLargeWeightsAndQuaternionHemisphere()
    {
        Assert.Equal(5, TimelineBlend.Scalar([(2, double.MaxValue), (8, double.MaxValue)]), 8);
        var q = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);
        var negative = new Quaternion(-q.X, -q.Y, -q.Z, -q.W);
        var a = new TimelineTransform(Vector3.Zero, q, Vector3.One);
        var b = new TimelineTransform(new Vector3(4, 8, 12), negative, new Vector3(3));
        var blend = TimelineBlend.Transform([(a, double.MaxValue), (b, double.MaxValue)]);
        Assert.Equal(new Vector3(2, 4, 6), blend.Position);
        Assert.Equal(new Vector3(2), blend.Scale);
        Assert.InRange(MathF.Abs(Quaternion.Dot(q, blend.Rotation)), 0.99999f, 1.00001f);
        Assert.InRange(blend.Rotation.Length(), 0.99999f, 1.00001f);
        Assert.Equal("first", TimelineBlend.Discrete([("first", 2), ("second", 2)]));
    }

    sealed class Resolver : Dictionary<string, TimelineDocument>, ITimelineSequenceResolver
    {
        /// <summary>Gets or sets the test state.</summary>
        public TimelineDocument? Resolve(string payloadKey) => TryGetValue(payloadKey, out var value) ? value : null;
    }
}
