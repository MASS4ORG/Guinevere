using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;
/// <summary>Tests model foundation behavior.</summary>

public class ModelFoundationTests
{
    /// <summary>Verifies that frame Times And Split Preserve Rational Source Time.</summary>
    [Fact]
    public void FrameTimesAndSplitPreserveRationalSourceTime()
    {
        var fps = new TimelineFrameRate(30000, 1001);
        var clip = new TimelineClip { Duration = fps.AtFrame(1000), SourceOffset = fps.AtFrame(7) };
        var document = new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] };
        var at = fps.AtFrame(999);
        var sample = Assert.Single(TimelineEvaluator.Sample(document, at));
        Assert.Equal(fps.AtFrame(1006), sample.SourceTime);
        Assert.Equal(fps.AtFrame(2005), (clip with { PlaybackRateNumerator = 2 }).MapSourceTime(at));
        var split = TimelineEdits.Split(document, [clip.Id], at);
        Assert.Equal(sample.SourceTime, split.Tracks[0].Clips[1].SourceOffset);
        Assert.Equal(default, TimelineTime.Zero);
    }
    /// <summary>Verifies that ranges Are Half Open And Json Preserves Time.</summary>

    [Fact]
    public void RangesAreHalfOpenAndJsonPreservesTime()
    {
        var range = new TimelineRange(new TimelineTime(1, 3), new TimelineTime(2, 3));
        Assert.True(range.Contains(range.Start));
        Assert.False(range.Contains(range.End));
        Assert.False(range.Overlaps(new TimelineRange(range.End, new TimelineTime(1, 2))));
        var document = new TimelineDocument { Markers = [new TimelineMarker { Time = range.Start }] };
        Assert.Equal(range.Start, TimelineJson.Deserialize(TimelineJson.Serialize(document)).Markers[0].Time);
    }
}
