using Guinevere.Tests.Mocks;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks live curve feedback, exact frame placement and multi-key selection.</summary>
public sealed class CurveGestureRegressionTests
{
    /// <summary>The connecting curve follows a dragged key before the edit reaches history.</summary>
    [Fact]
    public void KeyDragPreviewsConnectingCurveWithoutCommitting()
    {
        using var harness = new FrameHarness(800, 300);
        var history = History(Key(0, 0), Key(2, 0));
        var editor = new TimelineCurveEditor(history) { PixelsPerValue = 50 };
        editor.Viewport.ShowFrameGrid = true;
        void Draw(Gui gui) => editor.Draw(gui, "curve");
        harness.Frame(Draw);
        harness.Frame(Draw);
        BeginDrag(harness, Draw, new(360, 150), new(410, 100));
        Assert.Equal(0, history.Channels[0].Curve.Evaluate(TimelineTime.FromSeconds(1)), 8);
        Assert.InRange(editor.PreviewChannels[0].Curve.Evaluate(TimelineTime.FromSeconds(1)), 0.39, 0.41);
        Assert.False(history.CanUndo);
        harness.Input.ReleaseButton();
        harness.Frame(Draw);
        Assert.Equal(editor.PreviewChannels, history.Channels);
        Assert.Equal(2.5, history.Channels[0].Curve.Keys[1].Time.TotalSeconds, 8);
        history.Undo();
        Assert.False(history.CanUndo);
        Assert.Equal(0, history.Channels[0].Curve.Keys[1].Value, 8);
    }

    /// <summary>A key dragged in the dope sheet updates the separate curve editor before release.</summary>
    [Fact]
    public void DopeSheetDragUpdatesSharedCurvePreview()
    {
        using var harness = new FrameHarness(800, 300);
        var history = History(Key(0, 0), Key(2, 2));
        var viewport = new TimelineViewport();
        var selection = new TimelineKeySelection();
        var sheet = new TimelineCurveEditor(history, viewport, selection) { DopeSheet = true };
        var curves = new TimelineCurveEditor(history, viewport, selection);
        void Draw(Gui gui) => sheet.Draw(gui, "sheet");
        harness.Frame(Draw);
        harness.Frame(Draw);
        BeginDrag(harness, Draw, new(360, 16), new(410, 16));
        Assert.Equal(1, history.Channels[0].Curve.Evaluate(TimelineTime.FromSeconds(1)), 8);
        Assert.Equal(0.8, curves.PreviewChannels[0].Curve.Evaluate(TimelineTime.FromSeconds(1)), 8);
        Assert.False(history.CanUndo);
        harness.Input.ReleaseButton();
        harness.Frame(Draw);
        Assert.Equal(history.Channels, curves.PreviewChannels);
    }

    /// <summary>Escape cancels a live key preview without an undo entry or a later release commit.</summary>
    [Fact]
    public void EscapeCancelsSharedPreview()
    {
        using var harness = new FrameHarness(800, 300);
        var history = History(Key(1, 1));
        var editor = new TimelineCurveEditor(history) { DopeSheet = true };
        void Draw(Gui gui) => editor.Draw(gui, "sheet");
        harness.Frame(Draw);
        harness.Frame(Draw);
        BeginDrag(harness, Draw, new(260, 16), new(310, 16));
        Assert.True(editor.IsEditing);
        harness.Input.PressKey(KeyboardKey.Escape);
        harness.Frame(Draw);
        harness.Input.ReleaseKey(KeyboardKey.Escape);
        harness.Input.ReleaseButton();
        harness.Frame(Draw);
        Assert.False(editor.IsEditing);
        Assert.Equal(history.Channels, editor.PreviewChannels);
        Assert.False(history.CanUndo);
    }

    /// <summary>Tangent previews change the sampled curve before one final undoable edit.</summary>
    [Fact]
    public void TangentDragUpdatesCurveBeforeRelease()
    {
        using var harness = new FrameHarness(800, 300);
        var history = History(Key(0, 0) with { Interpolation = TimelineInterpolation.CubicHermite }, Key(1, 1));
        var selection = new TimelineKeySelection { new(history.Channels[0].Id, TimelineTime.Zero) };
        var editor = new TimelineCurveEditor(history, selection: selection) { PixelsPerValue = 50 };
        void Draw(Gui gui) => editor.Draw(gui, "curve");
        harness.Frame(Draw);
        harness.Frame(Draw);
        BeginDrag(harness, Draw, new(200, 150), new(200, 130));
        Assert.Equal(0, history.Channels[0].Curve.Keys[0].OutTangent, 8);
        Assert.InRange(editor.PreviewChannels[0].Curve.Keys[0].OutTangent, 0.99, 1.01);
        Assert.False(history.CanUndo);
        harness.Input.ReleaseButton();
        harness.Frame(Draw);
        Assert.Equal(1, history.Channels[0].Curve.Keys[0].OutTangent, 8);
        history.Undo();
        Assert.False(history.CanUndo);
    }

    /// <summary>Rational frame rates stay exact when a key is placed with the pointer.</summary>
    [Fact]
    public void KeyDragSnapsToExactFractionalFrame()
    {
        using var harness = new FrameHarness(800, 300);
        var history = History(Key(1, 1));
        var editor = new TimelineCurveEditor(history) { DopeSheet = true };
        editor.Viewport.FrameRate = new TimelineFrameRate(30000, 1001);
        editor.Viewport.SnapToFrames = true;
        void Draw(Gui gui) => editor.Draw(gui, "curve");
        harness.Frame(Draw);
        harness.Frame(Draw);
        BeginDrag(harness, Draw, new(260, 16), new(267, 16));
        harness.Input.ReleaseButton();
        harness.Frame(Draw);
        Assert.Equal(editor.Viewport.FrameRate.AtFrame(32), history.Channels[0].Curve.Keys[0].Time);
    }

    /// <summary>Every selected key is placed on a frame when moving a selection from continuous time.</summary>
    [Fact]
    public void FixedDragSnapsEverySelectedKey()
    {
        using var harness = new FrameHarness(800, 300);
        var history = History(Key(0.12, 1), Key(0.36, 2));
        var channel = history.Channels[0];
        var selection = new TimelineKeySelection();
        selection.UnionWith(channel.Curve.Keys.Select(key => new TimelineKeyId(channel.Id, key.Time)));
        var editor = new TimelineCurveEditor(history, selection: selection) { DopeSheet = true };
        editor.Viewport.FrameRate = new TimelineFrameRate(24);
        editor.Viewport.SnapToFrames = true;
        void Draw(Gui gui) => editor.Draw(gui, "curve");
        harness.Frame(Draw);
        harness.Frame(Draw);
        BeginDrag(harness, Draw, new(196, 16), new(253, 16));
        harness.Input.ReleaseButton();
        harness.Frame(Draw);
        var keys = history.Channels[0].Curve.Keys;
        Assert.Equal(new(2, 3), keys[0].Time);
        Assert.Equal(new(11, 12), keys[1].Time);
        Assert.Equal([1d, 2d], keys.Select(static key => key.Value));
        history.Undo();
        Assert.Same(channel, history.Channels[0]);
    }

    /// <summary>Marquee selection reaches keys across lanes and Shift adds a contiguous key range.</summary>
    [Fact]
    public void MarqueeAndShiftSelectKeysAcrossLanes()
    {
        using var harness = new FrameHarness(800, 300);
        var history = History(Key(1, 1), Key(2, 1), Key(3, 1));
        var editor = new TimelineCurveEditor(history) { DopeSheet = true };
        void Draw(Gui gui) => editor.Draw(gui, "curve");
        harness.Frame(Draw);
        harness.Frame(Draw);
        BeginDrag(harness, Draw, new(240, 5), new(380, 28));
        harness.Input.ReleaseButton();
        harness.Frame(Draw);
        Assert.Equal(2, editor.Selection.Count);
        harness.Click(Draw, new(260, 16));
        harness.Input.PressKey(KeyboardKey.LeftShift);
        harness.Click(Draw, new(460, 16));
        harness.Input.ReleaseKey(KeyboardKey.LeftShift);
        Assert.Equal(3, editor.Selection.Count);
    }

    /// <summary>A minimum-time clamp preserves selected key spacing during a group drag.</summary>
    [Fact]
    public void DragCannotMoveSelectedKeysBeforeZero()
    {
        using var harness = new FrameHarness(800, 300);
        var history = History(Key(1, 1), Key(2, 1));
        var id = history.Channels[0].Id;
        var selection = new TimelineKeySelection { new(id, TimelineTime.FromSeconds(1)),
            new(id, TimelineTime.FromSeconds(2)) };
        var editor = new TimelineCurveEditor(history, selection: selection) { DopeSheet = true };
        void Draw(Gui gui) => editor.Draw(gui, "curve");
        harness.Frame(Draw);
        harness.Frame(Draw);
        BeginDrag(harness, Draw, new(360, 16), new(60, 16));
        harness.Input.ReleaseButton();
        harness.Frame(Draw);
        Assert.Equal(TimelineTime.Zero, history.Channels[0].Curve.Keys[0].Time);
        Assert.Equal(TimelineTime.FromSeconds(1), history.Channels[0].Curve.Keys[1].Time);
    }

    /// <summary>Disabling frame snapping permits continuous placement without changing the shared time clock.</summary>
    [Fact]
    public void FrameSnapToggleAllowsContinuousPlacement()
    {
        using var harness = new FrameHarness(800, 300);
        var history = History(Key(1, 1));
        var editor = new TimelineCurveEditor(history) { DopeSheet = true };
        editor.Viewport.SnapToFrames = false;
        void Draw(Gui gui) => editor.Draw(gui, "curve");
        harness.Frame(Draw);
        harness.Frame(Draw);
        BeginDrag(harness, Draw, new(260, 16), new(267, 16));
        harness.Input.ReleaseButton();
        harness.Frame(Draw);
        Assert.Equal(TimelineTime.FromSeconds(1.07), history.Channels[0].Curve.Keys[0].Time);
    }

    /// <summary>Scrolling key lanes leaves the timeline track offset and shared time origin unchanged.</summary>
    [Fact]
    public void LaneScrollingIsIndependentOfTrackScrolling()
    {
        using var harness = new FrameHarness(800, 80);
        var history = new TimelineCurveEditorHistory(Enumerable.Range(0, 10).Select(static index =>
            new TimelineCurveChannel(Guid.NewGuid(), $"Lane {index}", new([Key(1, 1)], TimelineSemantics.Scalar))));
        var viewport = new TimelineViewport { VerticalOffset = 42 };
        var editor = new TimelineCurveEditor(history, viewport) { DopeSheet = true };
        void Draw(Gui gui) => editor.Draw(gui, "sheet");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Input.MoveTo(new(400, 40));
        harness.Input.Scroll(-2);
        harness.Frame(Draw);
        Assert.Equal(64, editor.VerticalOffset, 8);
        Assert.Equal(42, viewport.VerticalOffset, 8);
        Assert.Equal(0, viewport.Start, 8);
    }

    static TimelineCurveEditorHistory History(params TimelineKeyframe<double>[] keys) =>
        new([new(Guid.NewGuid(), "Value", new(keys, TimelineSemantics.Scalar))]);

    static TimelineKeyframe<double> Key(double time, double value) =>
        new(TimelineTime.FromSeconds(time), value, 0, 0);

    static void BeginDrag(FrameHarness harness, Action<Gui> draw, Vector2 start, Vector2 end)
    {
        harness.Input.MoveTo(start);
        harness.Input.PressButton();
        harness.Frame(draw);
        harness.Input.MoveTo(end);
        harness.Frame(draw);
    }
}
