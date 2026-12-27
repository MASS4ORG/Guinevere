using Guinevere.Tests.Mocks;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Protects interpolation and tangent behavior found during editor integration review.</summary>
public sealed class ReviewRegressionTests
{
    /// <summary>Headless end trims retain valid fades and preserve the original source mapping.</summary>
    [Fact]
    public void HeadlessEndTrimClampsFadesAndRejectsNegativeDuration()
    {
        var clip = new TimelineClip
        {
            Start = TimelineTime.FromSeconds(1),
            Duration = TimelineTime.FromSeconds(2),
            FadeIn = TimelineTime.FromSeconds(1.5),
            FadeOut = TimelineTime.FromSeconds(1),
            SourceOffset = TimelineTime.FromSeconds(4)
        };
        var document = new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] };
        var history = new TimelineHistory(document);
        var duration = TimelineTime.FromSeconds(0.5);
        history.Execute(value => TimelineEdits.TrimEnd(value, [clip.Id], duration));
        var result = history.Document.Tracks[0].Clips[0];
        Assert.Equal(duration, result.FadeIn);
        Assert.Equal(duration, result.FadeOut);
        Assert.Equal(clip.SourceOffset, result.SourceOffset);
        history.Undo();
        Assert.Throws<ArgumentOutOfRangeException>(() => history.Execute(value =>
            TimelineEdits.TrimEnd(value, [clip.Id], TimelineTime.FromSeconds(-1))));
        Assert.Same(document, history.Document);
        Assert.True(history.CanRedo);
    }

    /// <summary>Editing another channel preserves a custom channel's interpolation through rebuilds.</summary>
    [Fact]
    public void UnrelatedEditsRetainCustomValueSemantics()
    {
        var custom = new TimelineCurveChannel(Guid.NewGuid(), "Custom",
            new TimelineCurve<double>([Key(0, 10), Key(1, 20)], new CustomSemantics()));
        var editable = new TimelineCurveChannel(Guid.NewGuid(), "Editable",
            new TimelineCurve<double>([Key(0, 0), Key(1, 1)], TimelineSemantics.Scalar));
        var history = new TimelineCurveEditorHistory([custom, editable]);
        var selection = new TimelineKeySelection { new(editable.Id, TimelineTime.Zero) };
        history.Transform(selection, TimelineTime.Zero, 1, TimelineTime.FromSeconds(2));
        Assert.Equal(110, history.Channels[0].Curve.Evaluate(TimelineTime.FromSeconds(0.5)), 8);
        history.Copy(selection);
        history.Paste(TimelineTime.FromSeconds(3), selection);
        Assert.Equal(110, history.Channels[0].Curve.Evaluate(TimelineTime.FromSeconds(0.5)), 8);
        history.Delete(selection);
        Assert.Equal(110, history.Channels[0].Curve.Evaluate(TimelineTime.FromSeconds(0.5)), 8);
    }

    /// <summary>A cubic segment exposes its destination tangent even when the next segment is linear.</summary>
    [Fact]
    public void IncomingTangentCanBeEditedAtALinearDestinationKey()
    {
        using var harness = new FrameHarness(800, 300);
        var id = Guid.NewGuid();
        var start = Key(0, 0) with { Interpolation = TimelineInterpolation.CubicHermite };
        var end = Key(1, 1);
        var history = new TimelineCurveEditorHistory([new(id, "Value",
            new TimelineCurve<double>([start, end], TimelineSemantics.Scalar))]);
        var selection = new TimelineKeySelection { new(id, end.Time) };
        var editor = new TimelineCurveEditor(history, selection: selection) { PixelsPerValue = 50 };
        void Draw(Gui gui) => editor.Draw(gui, "curve");
        harness.Frame(Draw);
        harness.Frame(Draw);
        var before = history.Channels[0].Curve.Evaluate(TimelineTime.FromSeconds(0.5));
        harness.Input.MoveTo(new Vector2(260, 100));
        harness.Input.PressButton();
        harness.Frame(Draw);
        harness.Input.MoveTo(new Vector2(260, 80));
        harness.Frame(Draw);
        harness.Input.ReleaseButton();
        harness.Frame(Draw);
        Assert.True(history.Channels[0].Curve.Evaluate(TimelineTime.FromSeconds(0.5)) > before + 0.05);
        Assert.Equal(TimelineInterpolation.Linear, history.Channels[0].Curve.Keys[1].Interpolation);
        history.Undo();
        Assert.Equal(0, history.Channels[0].Curve.Keys[1].InTangent, 8);
    }

    static TimelineKeyframe<double> Key(double time, double value) =>
        new(TimelineTime.FromSeconds(time), value, 0, 0);

    sealed class CustomSemantics : ITimelineValueSemantics<double>
    {
        /// <summary>Applies a distinct custom policy so replacing it changes observable evaluation.</summary>
        public double Interpolate(TimelineKeyframe<double> left, TimelineKeyframe<double> right,
            double amount, double seconds) => left.Value + 100;
    }
}
