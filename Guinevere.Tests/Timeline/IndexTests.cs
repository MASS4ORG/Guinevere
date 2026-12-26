using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;
/// <summary>Tests index behavior.</summary>

public sealed class IndexTests
{
    /// <summary>Verifies that query Finds Long Clip And Preserves Document Order.</summary>
    [Fact]
    public void QueryFindsLongClipAndPreservesDocumentOrder()
    {
        var late = Clip(10, 2);
        var longClip = Clip(0, 100);
        var middle = Clip(11, 1);
        var index = new TimelineClipIndex([late, longClip, middle]);

        Assert.Equal([late, longClip, middle], index.Query(new TimelineRange(Time(11), Time(1))));
        Assert.Equal([late, longClip, middle], index.Query(Time(11)));
    }
    /// <summary>Verifies that query Uses Exact Half Open Rational Bounds And Ignores Empty Clips.</summary>

    [Fact]
    public void QueryUsesExactHalfOpenRationalBoundsAndIgnoresEmptyClips()
    {
        var left = Clip(0, 1);
        var right = Clip(1, 1);
        var empty = Clip(1, 0);
        var index = new TimelineClipIndex([left, right, empty]);

        Assert.Equal([right], index.Query(Time(1)));
        Assert.Equal([left], index.Query(new TimelineRange(new TimelineTime(1, 3), new TimelineTime(2, 3))));
        Assert.Empty(index.Query(new TimelineRange(Time(1), TimelineTime.Zero)));
        Assert.Equal(2, index.Count);
    }
    /// <summary>Verifies that large Disjoint Index Returns Only The Visible Clip.</summary>

    [Fact]
    public void LargeDisjointIndexReturnsOnlyTheVisibleClip()
    {
        var clips = Enumerable.Range(0, 100_000).Select(static i => Clip(i * 2, 1)).ToArray();
        var expected = clips[75_000];
        var index = new TimelineClipIndex(clips);

        Assert.Equal([expected], index.Query(new TimelineRange(Time(150_000), Time(1))));
    }
    /// <summary>Verifies that constructor Rejects Null Collections And Negative Durations.</summary>

    [Fact]
    public void ConstructorRejectsNullCollectionsAndNegativeDurations()
    {
        Assert.Throws<ArgumentNullException>(static () => new TimelineClipIndex(null!));
        Assert.Throws<ArgumentOutOfRangeException>(static () => new TimelineClipIndex([Clip(0, -1)]));
        Assert.Throws<ArgumentNullException>(static () => new TimelineClipIndex([null!]));
        Assert.Throws<ArgumentOutOfRangeException>(static () => new TimelineRange(Time(2), Time(-1)));
    }

    static TimelineClip Clip(int start, int duration) => new()
    {
        Start = Time(start),
        Duration = Time(duration)
    };

    static TimelineTime Time(long seconds) => new(seconds, 1);
}
