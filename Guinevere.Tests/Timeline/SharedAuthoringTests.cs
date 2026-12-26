using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks shared document and curve history, and independent vector component authoring.</summary>
public sealed class SharedAuthoringTests
{
    /// <summary>Clip and key edits undo in chronological order from either editor.</summary>
    [Fact]
    public void ClipsAndKeysShareChronologicalUndoRedo()
    {
        var stack = new TimelineUndoStack();
        var clip = new TimelineClip { Duration = TimelineTime.FromSeconds(1) };
        var document = new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] };
        var clips = new TimelineHistory(document, undoStack: stack);
        var channel = new TimelineCurveChannel(Guid.NewGuid(), "Value", new([Key(0, 1)], TimelineSemantics.Scalar));
        var curves = new TimelineCurveEditorHistory([channel], stack);
        clips.Execute(value => TimelineEdits.Move(value, [clip.Id], TimelineTime.FromSeconds(2)));
        curves.ChangeKey(new(channel.Id, TimelineTime.Zero), static key => key with { Value = 4 });
        clips.Undo();
        Assert.Equal(1, curves.Channels[0].Curve.Keys[0].Value, 8);
        Assert.Equal(TimelineTime.FromSeconds(2), clips.Document.Tracks[0].Clips[0].Start);
        curves.Undo();
        Assert.Same(document, clips.Document);
        curves.Redo();
        clips.Redo();
        Assert.Equal(4, curves.Channels[0].Curve.Keys[0].Value, 8);
        Assert.Equal(TimelineTime.FromSeconds(2), clips.Document.Tracks[0].Clips[0].Start);
    }

    /// <summary>Vector components preserve interpolation and can receive independent time and value edits.</summary>
    [Fact]
    public void VectorComponentsRetainTangentsAndRecombineIndependentEdits()
    {
        var curve = new TimelineCurve<Vector3>([
            new(TimelineTime.Zero, new(1, 2, 3), Vector3.Zero, new(2, 4, 6),
                TimelineInterpolation.CubicHermite, TimelineEasing.CubicBezier)
            {
                BezierControl1 = new(0.2f, 0.1f), BezierControl2 = new(0.7f, 0.8f)
            },
            new(TimelineTime.FromSeconds(2), new(4, 7, 9), new(1, 2, 3), Vector3.Zero)
        ], TimelineSemantics.Vector3);
        var lanes = new TimelineVectorCurveChannels("Position", curve);
        var original = lanes.Resolve(lanes.Channels);
        for (var i = 0; i <= 20; i++)
        {
            var time = new TimelineTime(i, 10);
            Assert.InRange(Vector3.Distance(curve.Evaluate(time), original.Evaluate(time)), 0, 0.00001f);
        }
        var history = new TimelineCurveEditorHistory(lanes.Channels);
        var x = lanes.Channels[0];
        history.ChangeKey(new(x.Id, TimelineTime.Zero), static key => key with { Value = 8 });
        var edited = lanes.Resolve(history.Channels).Evaluate(TimelineTime.Zero);
        Assert.Equal(new Vector3(8, 2, 3), edited);
        history.Undo();
        Assert.Equal(new Vector3(1, 2, 3), lanes.Resolve(history.Channels).Evaluate(TimelineTime.Zero));
    }

    static TimelineKeyframe<double> Key(double time, double value) =>
        new(TimelineTime.FromSeconds(time), value, 0, 0);
}
