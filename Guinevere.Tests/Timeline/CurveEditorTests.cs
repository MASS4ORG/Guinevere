using Guinevere.Tests.Mocks;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;
/// <summary>Tests curve editor behavior.</summary>

public sealed class CurveEditorTests
{
    static TimelineKeyframe<double> Key(double time, double value) =>
        new(TimelineTime.FromSeconds(time), value, 0, 0);
    /// <summary>Verifies that transform Is Atomic And Undoable.</summary>

    [Fact]
    public void TransformIsAtomicAndUndoable()
    {
        var id = Guid.NewGuid();
        var history = new TimelineCurveEditorHistory([new(id, "Value", new([Key(0, 1), Key(1, 2)],
            TimelineSemantics.Scalar))]);
        var selection = new TimelineKeySelection { new(id, TimelineTime.Zero) };
        Assert.Throws<ArgumentException>(() => history.Transform(selection, TimelineTime.Zero, 1,
            TimelineTime.FromSeconds(1)));
        Assert.Single(selection);
        Assert.False(history.CanUndo);
        history.Transform(selection, TimelineTime.Zero, 1, TimelineTime.FromSeconds(2), 3);
        Assert.Contains(new TimelineKeyId(id, TimelineTime.FromSeconds(2)), selection);
        Assert.Equal(4, history.Channels[0].Curve.Keys[1].Value);
        history.Undo();
        Assert.Equal(1, history.Channels[0].Curve.Keys[0].Value);
        history.Redo();
        Assert.Equal(4, history.Channels[0].Curve.Keys[1].Value);
    }
    /// <summary>Verifies that copy Paste And Delete Use Shared Selection.</summary>

    [Fact]
    public void CopyPasteAndDeleteUseSharedSelection()
    {
        var id = Guid.NewGuid();
        var history = new TimelineCurveEditorHistory([new(id, "Value", new([Key(0, 1), Key(1, 2)],
            TimelineSemantics.Scalar))]);
        var selection = new TimelineKeySelection { new(id, TimelineTime.Zero) };
        history.Copy(selection);
        history.Paste(TimelineTime.FromSeconds(2), selection);
        Assert.Contains(new TimelineKeyId(id, TimelineTime.FromSeconds(2)), selection);
        history.Delete(selection);
        Assert.Equal(2, history.Channels[0].Curve.Keys.Length);
        history.Undo();
        Assert.Equal(3, history.Channels[0].Curve.Keys.Length);
    }
    /// <summary>Verifies that bezier Easing Uses Both Control Coordinates.</summary>

    [Fact]
    public void BezierEasingUsesBothControlCoordinates()
    {
        var first = Key(0, 0) with
        {
            Easing = TimelineEasing.CubicBezier,
            BezierControl1 = new Vector2(0.2f, 0),
            BezierControl2 = new Vector2(0.8f, 0)
        };
        var curve = new TimelineCurve<double>([first, Key(1, 1)], TimelineSemantics.Scalar);
        Assert.InRange(curve.Evaluate(TimelineTime.FromSeconds(0.5)), 0.12, 0.13);
    }
    /// <summary>Verifies that move Preserves Exact Time And Scale Adjusts Tangents.</summary>

    [Fact]
    public void MovePreservesExactTimeAndScaleAdjustsTangents()
    {
        var id = Guid.NewGuid();
        var time = new TimelineTime(1, 3);
        var key = Key(0, 2) with { Time = time, InTangent = 4, OutTangent = 6 };
        var history = new TimelineCurveEditorHistory([new(id, "Value", new([key], TimelineSemantics.Scalar))]);
        var selection = new TimelineKeySelection { new(id, time) };
        history.Transform(selection, TimelineTime.Zero, 1, new TimelineTime(1, 3));
        Assert.Equal(new TimelineTime(2, 3), history.Channels[0].Curve.Keys[0].Time);
        history.Transform(selection, TimelineTime.Zero, 2, TimelineTime.Zero);
        Assert.Equal(2, history.Channels[0].Curve.Keys[0].InTangent);
        Assert.Equal(3, history.Channels[0].Curve.Keys[0].OutTangent);
    }
    /// <summary>Verifies that builds Visible Keys Only.</summary>

    [Fact]
    public void BuildsVisibleKeysOnly()
    {
        using var harness = new FrameHarness();
        var channel = new TimelineCurveChannel(Guid.NewGuid(), "Value", new TimelineCurve<double>(
            Enumerable.Range(0, 1000).Select(i => Key(i, i)), TimelineSemantics.Scalar));
        var editor = new TimelineCurveEditor(new TimelineCurveEditorHistory([channel])) { DopeSheet = true };
        void Draw(Gui gui) => editor.Draw(gui, "curve");
        harness.Frame(Draw);
        harness.Frame(Draw);
        Assert.InRange(editor.VisibleKeyCount, 1, 4);
    }
    /// <summary>Verifies that clicking Lane Key Updates Shared Selection.</summary>

    [Fact]
    public void ClickingLaneKeyUpdatesSharedSelection()
    {
        using var harness = new FrameHarness();
        var id = Guid.NewGuid();
        var channel = new TimelineCurveChannel(id, "Value", new TimelineCurve<double>(
            [Key(0, 1), Key(1, 2)], TimelineSemantics.Scalar));
        var selection = new TimelineKeySelection();
        var editor = new TimelineCurveEditor(new TimelineCurveEditorHistory([channel]), selection:
            selection)
        { DopeSheet = true };
        void Draw(Gui gui) => editor.Draw(gui, "curve");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Click(Draw, new Vector2(260, 16));
        Assert.Contains(new TimelineKeyId(id, TimelineTime.FromSeconds(1)), selection);
    }
}
