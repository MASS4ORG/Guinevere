using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks fade windows retained by split clips.</summary>
public sealed class SplitFadeTests
{
    static TimelineTime T(long value) => new(value, 1);
    static TimelineDocument Document(TimelineClip clip) => new() { Tracks = [new TimelineTrack { Clips = [clip] }] };

    /// <summary>Splitting preserves both independent fades, including their overlap and repeated splits.</summary>
    [Theory]
    [InlineData(4, 0)]
    [InlineData(0, 4)]
    [InlineData(8, 8)]
    public void SplitPreservesSamples(int fadeIn, int fadeOut)
    {
        var clip = new TimelineClip
        {
            Duration = T(10),
            FadeIn = T(fadeIn),
            FadeOut = T(fadeOut),
            SourceOffset = T(3),
            PlaybackRateNumerator = 3,
            PlaybackRateDenominator = 2,
            Weight = 0.7
        };
        var original = Document(clip);
        var split = TimelineEdits.Split(original, [clip.Id], T(2));
        var right = split.Tracks[0].Clips[1];
        split = TimelineEdits.Split(split, [right.Id], T(7));
        TimelineValidation.Validate(split);
        for (var i = 0; i < 20; i++)
        {
            var time = new TimelineTime(i, 2);
            var expected = Assert.Single(TimelineEvaluator.Sample(original, time));
            var actual = Assert.Single(TimelineEvaluator.Sample(split, time));
            Assert.Equal(expected.Weight, actual.Weight);
            Assert.Equal(expected.SourceTime, actual.SourceTime);
        }
    }

    /// <summary>Moving and serializing split clips retain their local fade windows.</summary>
    [Fact]
    public void MoveAndRoundTripPreserveEnvelope()
    {
        var clip = new TimelineClip { Duration = T(10), FadeIn = T(4), FadeOut = T(6) };
        var original = Document(clip);
        var split = TimelineEdits.Split(original, [clip.Id], T(2));
        var right = split.Tracks[0].Clips[1];
        var moved = TimelineEdits.Move(split, [right.Id], T(20));
        var restored = TimelineJson.Deserialize(TimelineJson.Serialize(moved));
        Assert.Equal(moved.Tracks[0].Clips[1].BlendEnvelope, restored.Tracks[0].Clips[1].BlendEnvelope);
        for (var i = 2; i < 10; i++)
        {
            Assert.Equal(Assert.Single(TimelineEvaluator.Sample(original, T(i))).Weight,
                Assert.Single(TimelineEvaluator.Sample(restored, T(i + 20))).Weight);
        }
    }

    /// <summary>Rejects malformed fade windows and resets retained windows on trims.</summary>
    [Fact]
    public void ValidationAndTrimsHandleEnvelope()
    {
        var clip = new TimelineClip { Duration = T(10), FadeIn = T(4), FadeOut = T(4) };
        var split = TimelineEdits.Split(Document(clip), [clip.Id], T(2));
        var right = split.Tracks[0].Clips[1];
        Assert.Null(TimelineEdits.TrimEnd(split, [right.Id], T(3)).Tracks[0].Clips[1].BlendEnvelope);
        Assert.Null(TimelineEdits.TrimStart(split, [right.Id], T(3)).Tracks[0].Clips[1].BlendEnvelope);
        var invalid = new[]
        {
            new TimelineBlendEnvelope(T(-1), T(10), T(1), T(1)),
            new TimelineBlendEnvelope(T(3), T(10), T(1), T(1)),
            new TimelineBlendEnvelope(T(2), T(10), T(11), T(1)),
            new TimelineBlendEnvelope(T(2), T(10), T(1), T(-1))
        };
        foreach (var envelope in invalid)
        {
            Assert.Throws<ArgumentException>(() => TimelineValidation.Validate(Document(right with
            { BlendEnvelope = envelope })));
        }
    }

    /// <summary>A trim at the existing boundary retains fade samples and does not consume an undo entry.</summary>
    [Fact]
    public void NoOpTrimsRetainEnvelopeAndHistory()
    {
        var clip = new TimelineClip { Duration = T(10), FadeIn = T(4) };
        var split = TimelineEdits.Split(Document(clip), [clip.Id], T(2));
        var right = split.Tracks[0].Clips[1];
        var history = new TimelineHistory(split);
        history.Execute(document => TimelineEdits.TrimEnd(document, [right.Id], right.Duration));
        history.Execute(document => TimelineEdits.TrimStart(document, [right.Id], right.Start));
        Assert.Same(split, history.Document);
        Assert.False(history.CanUndo);
        Assert.Equal(0.5, Assert.Single(TimelineEvaluator.Sample(history.Document, T(2))).Weight);
    }

    /// <summary>Explicit fade edits replace a split envelope and can be undone.</summary>
    [Fact]
    public void SetFadesReplacesEnvelopeAtomically()
    {
        var clip = new TimelineClip { Duration = T(10), FadeIn = T(4) };
        var split = TimelineEdits.Split(Document(clip), [clip.Id], T(2));
        var right = split.Tracks[0].Clips[1];
        var history = new TimelineHistory(split);
        Assert.Throws<ArgumentOutOfRangeException>(() => history.Execute(document =>
            TimelineEdits.SetFades(document, [right.Id], T(9), T(0))));
        Assert.Same(split, history.Document);
        Assert.False(history.CanUndo);
        history.Execute(document => TimelineEdits.SetFades(document, [right.Id], T(0), T(0)));
        Assert.Null(history.Document.Tracks[0].Clips[1].BlendEnvelope);
        Assert.Equal(1, Assert.Single(TimelineEvaluator.Sample(history.Document, T(2))).Weight);
        Assert.True(history.Undo());
        Assert.Same(split, history.Document);
    }
}
