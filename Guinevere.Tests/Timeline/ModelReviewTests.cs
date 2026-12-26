using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks model edge cases found during review of timeline arithmetic and edits.</summary>
public sealed class ModelReviewTests
{
    /// <summary>Ripple moves clips on an existing selected track from the requested position.</summary>
    [Fact]
    public void RippleMovesClipsOnSelectedTrack()
    {
        var clip = new TimelineClip { Start = new TimelineTime(2, 1), Duration = new TimelineTime(1, 1) };
        var track = new TimelineTrack { Clips = [clip] };
        var document = new TimelineDocument { Tracks = [track] };

        var moved = TimelineEdits.Ripple(document, [track.Id], TimelineTime.Zero, new TimelineTime(3, 1));

        Assert.Equal(new TimelineTime(5, 1), moved.Tracks[0].Clips[0].Start);
        Assert.Equal(new TimelineTime(2, 1), document.Tracks[0].Clips[0].Start);
    }

    /// <summary>Ripple rejects selected track identities that do not exist in the document.</summary>
    [Fact]
    public void RippleRejectsMissingSelectedTrack()
    {
        var document = new TimelineDocument { Tracks = [new TimelineTrack()] };

        Assert.Throws<ArgumentException>(() => TimelineEdits.Ripple(
            document, [Guid.NewGuid()], TimelineTime.Zero, new TimelineTime(1, 1)));
    }

    /// <summary>Rotation blending rejects non-finite values instead of returning an invalid rotation.</summary>
    [Fact]
    public void RotationBlendRejectsNonFiniteQuaternion()
    {
        var invalid = new Quaternion(float.NaN, 0, 0, 1);

        Assert.Throws<ArgumentException>(() => TimelineBlend.Rotation([(invalid, 1)]));
    }

    /// <summary>Blending preserves relative weights without overflowing their sum.</summary>
    [Fact]
    public void FiniteLargeWeightsRemainUsableAcrossValueKinds()
    {
        Assert.Equal(3, TimelineBlend.Scalar([(2, double.MaxValue), (4, double.MaxValue)]), 8);
        var vector = TimelineBlend.Vector([(new Vector3(2), double.MaxValue), (new Vector3(4), double.MaxValue)]);
        Assert.InRange(Vector3.Distance(vector, new Vector3(3)), 0, 0.000001f);
        var rotation = TimelineBlend.Rotation([(Quaternion.Identity, double.MaxValue)]);
        Assert.InRange(Math.Abs(rotation.Length() - 1), 0, 0.000001f);
    }
}
