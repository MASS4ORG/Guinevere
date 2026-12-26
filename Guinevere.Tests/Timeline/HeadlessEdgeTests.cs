using System.Text.Json;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Exercises exact timing, validation, editing, and serialization boundaries.</summary>
public sealed class HeadlessEdgeTests
{
    static TimelineTime T(long n, long d = 1) => new(n, d);

    /// <summary>Equivalent signed fractions and default zero compare and hash consistently.</summary>
    [Fact]
    public void RationalTimeNormalizesAndOrdersExactly()
    {
        Assert.Equal(T(-1, 2), T(3, -6));
        Assert.Equal(T(0, 9), default);
        Assert.Equal(T(-1, 2).GetHashCode(), T(3, -6).GetHashCode());
        Assert.True(T(long.MaxValue - 1, long.MaxValue) < T(1));
        Assert.True(T(-2, 3) < T(-1, 2));
        Assert.Equal(T(1, 6), T(2, 3) - T(1, 2));
        Assert.Throws<DivideByZeroException>(static () => T(1, 0));
        Assert.Throws<OverflowException>(static () => T(long.MaxValue) + T(1));
        Assert.Throws<OverflowException>(static () => T(long.MinValue, -1));
    }

    /// <summary>Seconds conversion rejects nonfinite values and rounds to nanoseconds.</summary>
    [Fact]
    public void SecondsConversionChecksBounds()
    {
        Assert.Equal(T(-123456789, 1000000000), TimelineTime.FromSeconds(-0.123456789));
        Assert.Throws<ArgumentOutOfRangeException>(static () => TimelineTime.FromSeconds(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(static () => TimelineTime.FromSeconds(double.PositiveInfinity));
        Assert.Throws<OverflowException>(static () => TimelineTime.FromSeconds(double.MaxValue));
    }

    /// <summary>Long frame and sample intervals retain exact rational positions.</summary>
    [Theory]
    [InlineData(30000, 1001, 10800000)]
    [InlineData(24000, 1001, 8640000)]
    [InlineData(44100, 1, 1587600000)]
    [InlineData(48000, 1, 1728000000)]
    public void LongRateIntervalsDoNotDrift(long rate, long denominator, long count)
    {
        var fps = new TimelineFrameRate(rate, denominator);
        Assert.Equal(T(count * denominator, rate), fps.AtFrame(count));
        Assert.Equal(fps.AtFrame(count), fps.AtFrame(count - 1) + fps.AtFrame(1));
        Assert.Equal(T(-denominator, rate), fps.AtFrame(-1));
        Assert.Throws<InvalidOperationException>(static () => default(TimelineFrameRate).AtFrame(1));
    }

    /// <summary>Invalid documents are rejected before entering history.</summary>
    [Fact]
    public void ValidationRejectsBadIdentitiesCollectionsAndTiming()
    {
        var id = Guid.NewGuid();
        var invalid = new TimelineDocument[]
        {
            new() { Tracks = default },
            new() { Markers = default },
            new() { Regions = default },
            new() { Tracks = [null!] },
            new() { Tracks = [new TimelineTrack { Clips = default }] },
            new() { Tracks = [new TimelineTrack { Children = default }] },
            new() { Markers = [new TimelineMarker { Id = Guid.Empty }] },
            new() { Markers = [new TimelineMarker { Id = id }], Tracks = [new TimelineTrack { Id = id }] },
            WithClip(new TimelineClip { Duration = T(-1) }),
            WithClip(new TimelineClip { Duration = T(1), FadeIn = T(2) }),
            WithClip(new TimelineClip { Duration = T(1), FadeOut = T(-1) }),
            WithClip(new TimelineClip { PlaybackRate = double.NaN }),
            WithClip(new TimelineClip { PlaybackRateDenominator = 0 }),
            WithClip(new TimelineClip { Weight = double.PositiveInfinity })
        };
        foreach (var document in invalid)
        {
            Assert.Throws<ArgumentException>(() => TimelineValidation.Validate(document));
            Assert.Throws<ArgumentException>(() => new TimelineHistory(document));
        }

        var track = new TimelineTrack();
        for (var i = 0; i < 65; i++)
        {
            track = new TimelineTrack { Children = [track] };
        }
        Assert.Throws<ArgumentException>(() => TimelineValidation.Validate(new TimelineDocument { Tracks = [track] }));
    }

    /// <summary>A rejected policy and a locked descendant preserve the current document and redo history.</summary>
    [Fact]
    public void FailedEditsPreserveRedoAndDoNotPartiallyMoveSelection()
    {
        var first = new TimelineClip { Duration = T(4) };
        var locked = new TimelineClip { Duration = T(4) };
        var original = new TimelineDocument
        {
            Tracks = [new TimelineTrack
        {
            Clips = [first], Children = [new TimelineTrack { IsLocked = true, Children = [new TimelineTrack { Clips =
                [locked] }] }]
        }]
        };
        var policy = new RejectPolicy();
        var history = new TimelineHistory(original, policy);
        history.Execute(d => TimelineEdits.Move(d, [first.Id], T(1)));
        Assert.True(history.Undo());
        policy.Reject = true;
        Assert.Throws<InvalidOperationException>(() => history.Execute(d => TimelineEdits.Move(d, [first.Id], T(2))));
        policy.Reject = false;
        Assert.Throws<InvalidOperationException>(() => history.Execute(d => TimelineEdits.Move(d, [first.Id,
            locked.Id], T(2))));
        Assert.Same(original, history.Document);
        Assert.True(history.CanRedo);
        Assert.True(history.Redo());
        Assert.Equal(T(1), history.Document.Tracks[0].Clips[0].Start);
        Assert.Equal(T(0), history.Document.Tracks[0].Children[0].Children[0].Clips[0].Start);
    }

    /// <summary>Trims, split, slip, duplication, deletion and ripple preserve their independent invariants.</summary>
    [Fact]
    public void EditsKeepSourceMappingAndSelectedTrackBoundaries()
    {
        var clip = new TimelineClip
        {
            Start = T(2),
            Duration = T(8),
            SourceOffset = T(3),
            PlaybackRateNumerator = 3,
            PlaybackRateDenominator = 2
        };
        var later = new TimelineClip { Start = T(12), Duration = T(2) };
        var track = new TimelineTrack { Clips = [clip, later] };
        var other = new TimelineTrack { Clips = [new TimelineClip { Start = T(12), Duration = T(1) }] };
        var document = new TimelineDocument { Tracks = [track, other] };
        var trimmed = TimelineEdits.TrimStart(document, [clip.Id], T(4)).Tracks[0].Clips[0];
        Assert.Equal(T(10), trimmed.Range.End);
        Assert.Equal(T(6), trimmed.SourceOffset);
        Assert.Equal(T(5), TimelineEdits.TrimEnd(document, [clip.Id], T(5)).Tracks[0].Clips[0].Duration);
        var split = TimelineEdits.Split(document, [clip.Id], T(6)).Tracks[0].Clips;
        Assert.Equal(T(9), split[1].SourceOffset);
        Assert.NotEqual(split[0].Id, split[1].Id);
        Assert.Equal(T(5), TimelineEdits.Slip(document, [clip.Id], T(2)).Tracks[0].Clips[0].SourceOffset);
        var duplicate = TimelineEdits.Duplicate(document, [clip.Id], T(10));
        Assert.NotEqual(clip.Id, duplicate.Tracks[0].Clips[1].Id);
        Assert.Equal(T(12), duplicate.Tracks[0].Clips[1].Start);
        Assert.Single(TimelineEdits.Delete(document, [clip.Id]).Tracks[0].Clips);
        var ripple = TimelineEdits.Ripple(document, [track.Id], T(10), T(-2));
        Assert.Equal(T(10), ripple.Tracks[0].Clips[1].Start);
        Assert.Equal(T(12), ripple.Tracks[1].Clips[0].Start);
        Assert.Throws<ArgumentException>(() => TimelineEdits.Ripple(document, [Guid.NewGuid()], T(0), T(1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => TimelineEdits.Split(document, [clip.Id], clip.Start));
    }

    /// <summary>Marker movement changes directional traversal boundaries.</summary>
    [Fact]
    public void MovingMarkerChangesTraversal()
    {
        var marker = new TimelineMarker { Time = T(1) };
        var document = new TimelineDocument { Markers = [marker] };
        var moved = TimelineEdits.MoveMarker(document, marker.Id, T(3));
        Assert.Empty(TimelineEvaluator.TraverseMarkers(moved, T(0), T(2)));
        Assert.Equal(marker.Id, Assert.Single(TimelineEvaluator.TraverseMarkers(moved, T(4), T(3))).Id);
        Assert.Throws<ArgumentException>(() => TimelineEdits.MoveMarker(document, Guid.NewGuid(), T(0)));
    }

    /// <summary>JSON preserves exact source mapping and rejects malformed, oversized and unsupported input.</summary>
    [Fact]
    public void JsonEnforcesEnvelopeAndExactTimes()
    {
        var clip = new TimelineClip
        {
            Start = T(-7, 3),
            Duration = T(1001, 30000),
            SourceOffset = T(13, 7),
            PlaybackRateNumerator = 24000,
            PlaybackRateDenominator = 1001
        };
        var json = TimelineJson.Serialize(WithClip(clip));
        var restored = TimelineJson.Deserialize(json, json.Length).Tracks[0].Clips[0];
        Assert.Equal(clip.Range, restored.Range);
        Assert.Equal(clip.MapSourceTime(clip.Range.End), restored.MapSourceTime(restored.Range.End));
        Assert.Throws<ArgumentException>(() => TimelineJson.Deserialize(json, json.Length - 1));
        Assert.Throws<JsonException>(() => TimelineJson.Deserialize("{\"Version\":2,\"Document\":{}}"));
        Assert.Throws<JsonException>(()
            => TimelineJson.Deserialize("{\"Version\":1,\"Document\":{\"Markers\":[{\"Time\":[1,0]}]}}"));
        Assert.Throws<JsonException>(()
            => TimelineJson.Deserialize("{\"Version\":1,\"Document\":{\"Markers\":[{\"Time\":[1,2,3]}]}}"));
    }

    static TimelineDocument WithClip(TimelineClip clip) => new() { Tracks = [new TimelineTrack { Clips = [clip] }] };

    sealed class RejectPolicy : ITimelineEditPolicy
    {
        /// <summary>Gets or sets the test state.</summary>
        public bool Reject { get; set; }
        /// <summary>Implements the test binding or validation contract.</summary>
        public void Validate(TimelineDocument before, TimelineDocument after)
        {
            if (Reject)
            {
                throw new InvalidOperationException();
            }
        }
    }
}
