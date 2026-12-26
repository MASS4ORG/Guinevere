using Guinevere.Tests.Mocks;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks pointer and keyboard editing in the curve editor.</summary>
public sealed class CurveInteractionTests
{
    /// <summary>Checks that a pointer key move commits once on release and supports undo.</summary>
    [Fact]
    public void PointerMoveCommitsOnceOnReleaseAndCanBeUndone()
    {
        using var harness = new FrameHarness(800, 300);
        var id = Guid.NewGuid();
        var history = History(id, Key(0, 0), Key(1, 1));
        var selection = new TimelineKeySelection();
        var editor = new TimelineCurveEditor(history, selection: selection) { DopeSheet = true };
        void Draw(Gui gui) => editor.Draw(gui, "curve");
        harness.Frame(Draw);
        harness.Frame(Draw);
        Drag(harness, Draw, new Vector2(260, 16), new Vector2(310, 16));
        Assert.Contains(new TimelineKeyId(id, TimelineTime.FromSeconds(1.5)), selection);
        Assert.Equal(TimelineTime.FromSeconds(1.5), history.Channels[0].Curve.Keys[1].Time);
        Assert.True(history.CanUndo);
        history.Undo();
        Assert.False(history.CanUndo);
        Assert.Equal(TimelineTime.FromSeconds(1), history.Channels[0].Curve.Keys[1].Time);
    }

    /// <summary>Checks copy, paste, and delete through focused keyboard input.</summary>
    [Fact]
    public void KeyboardCommandsCopyPasteDeleteScaleAndSetInterpolation()
    {
        using var harness = new FrameHarness(800, 300);
        var id = Guid.NewGuid();
        var history = History(id, Key(0, 0), Key(1, 1));
        var selection = new TimelineKeySelection();
        var editor = new TimelineCurveEditor(history, selection: selection) { DopeSheet = true };
        void Draw(Gui gui) => editor.Draw(gui, "curve");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Click(Draw, new Vector2(260, 16));
        Key(harness, Draw, KeyboardKey.C, KeyboardKey.LeftControl);
        editor.Viewport.SetView(2, 100);
        Key(harness, Draw, KeyboardKey.V, KeyboardKey.LeftControl);
        Assert.Contains(new TimelineKeyId(id, TimelineTime.FromSeconds(2)), selection);
        Assert.Equal(3, history.Channels[0].Curve.Keys.Length);
        Key(harness, Draw, KeyboardKey.Delete);
        Assert.Equal(2, history.Channels[0].Curve.Keys.Length);
        Assert.True(history.CanUndo);
        history.Undo();
        history.Undo();
        Assert.Equal(2, history.Channels[0].Curve.Keys.Length);
    }

    /// <summary>Checks keyboard time scaling and interpolation changes.</summary>
    [Fact]
    public void KeyboardScaleAndInterpolationChangeSelectedKey()
    {
        using var harness = new FrameHarness(800, 300);
        var id = Guid.NewGuid();
        var history = History(id, Key(1, 0), Key(2, 1));
        var selection = new TimelineKeySelection();
        var editor = new TimelineCurveEditor(history, selection: selection) { DopeSheet = true };
        void Draw(Gui gui) => editor.Draw(gui, "curve");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Click(Draw, new Vector2(260, 16));
        harness.Input.PressKey(KeyboardKey.LeftControl);
        harness.Click(Draw, new Vector2(360, 16));
        harness.Input.ReleaseKey(KeyboardKey.LeftControl);
        Key(harness, Draw, KeyboardKey.Equal);
        Assert.InRange(history.Channels[0].Curve.Keys[1].Time.TotalSeconds, 2.099, 2.101);
        Key(harness, Draw, KeyboardKey.D1);
        Assert.Equal(TimelineInterpolation.Step, history.Channels[0].Curve.Keys[0].Interpolation);
        Key(harness, Draw, KeyboardKey.D2);
        Assert.Equal(TimelineInterpolation.Linear, history.Channels[0].Curve.Keys[0].Interpolation);
        Key(harness, Draw, KeyboardKey.D3);
        Assert.Equal(TimelineInterpolation.CubicHermite, history.Channels[0].Curve.Keys[0].Interpolation);
    }

    /// <summary>Checks that tangent dragging changes evaluation in one undo step.</summary>
    [Fact]
    public void TangentDragChangesEvaluationInOneUndoStep()
    {
        using var harness = new FrameHarness(800, 300);
        var id = Guid.NewGuid();
        var start = Key(0, 0) with { Interpolation = TimelineInterpolation.CubicHermite };
        var end = Key(1, 1);
        var history = History(id, start, end);
        var selection = new TimelineKeySelection { new(id, start.Time) };
        var editor = new TimelineCurveEditor(history, selection: selection)
        {
            ValueCenter = 0,
            PixelsPerValue = 50
        };
        void Draw(Gui gui) => editor.Draw(gui, "curve");
        harness.Frame(Draw);
        harness.Frame(Draw);
        var before = history.Channels[0].Curve.Evaluate(TimelineTime.FromSeconds(0.5));
        Drag(harness, Draw, new Vector2(200, 150), new Vector2(200, 130));
        var after = history.Channels[0].Curve.Evaluate(TimelineTime.FromSeconds(0.5));
        Assert.True(after > before + 0.05);
        Assert.True(history.CanUndo);
        history.Undo();
        Assert.False(history.CanUndo);
        Assert.Equal(0, history.Channels[0].Curve.Keys[0].OutTangent, 8);
    }

    /// <summary>Checks shared view state and selection across rebuilt editor instances.</summary>
    [Fact]
    public void TwoEditorsShareSelectionViewportAndRetainStateOnRebuild()
    {
        using var harness = new FrameHarness(800, 300);
        var id = Guid.NewGuid();
        var history = History(id, Key(0, 0), Key(1, 1));
        var selection = new TimelineKeySelection();
        var viewport = new TimelineViewport();
        var first = new TimelineCurveEditor(history, viewport, selection) { DopeSheet = true };
        var second = new TimelineCurveEditor(history, viewport, selection) { DopeSheet = true };
        void DrawFirst(Gui gui) => first.Draw(gui, "first");
        void DrawSecond(Gui gui) => second.Draw(gui, "second");
        harness.Frame(DrawFirst);
        harness.Frame(DrawFirst);
        harness.Click(DrawFirst, new Vector2(260, 16));
        Assert.Contains(new TimelineKeyId(id, TimelineTime.FromSeconds(1)), second.Selection);
        first.Frame();
        Assert.InRange(first.Viewport.Start, -0.101, -0.099);
        viewport.SetView(2, 80);
        second.ValueCenter = 3;
        second.PixelsPerValue = 25;
        second.FormatValue = value => $"v{value:0}";
        harness.Frame(DrawSecond);
        Assert.Equal(2, first.Viewport.Start, 8);
        Assert.Equal(80, first.Viewport.PixelsPerSecond, 8);
        Assert.Equal(3, second.ValueCenter, 8);
        Assert.Equal(25, second.PixelsPerValue, 8);
        Assert.Equal("v3", second.FormatValue(3));
    }

    static TimelineCurveEditorHistory History(Guid id, params TimelineKeyframe<double>[] keys) =>
        new([new(id, "Value", new TimelineCurve<double>(keys, TimelineSemantics.Scalar))]);

    static TimelineKeyframe<double> Key(double time, double value) =>
        new(TimelineTime.FromSeconds(time), value, 0, 0);

    static void Key(FrameHarness harness, Action<Gui> draw, KeyboardKey key, KeyboardKey? modifier = null)
    {
        if (modifier is { } held)
        {
            harness.Input.PressKey(held);
        }
        harness.Input.PressKey(key);
        harness.Frame(draw);
        harness.Input.ReleaseKey(key);
        if (modifier is { } released)
        {
            harness.Input.ReleaseKey(released);
        }
        harness.Frame(draw);
    }

    static void Drag(FrameHarness harness, Action<Gui> draw, Vector2 start, Vector2 end)
    {
        harness.Input.MoveTo(start);
        harness.Input.PressButton();
        harness.Frame(draw);
        harness.Input.MoveTo(end);
        harness.Frame(draw);
        harness.Input.ReleaseButton();
        harness.Frame(draw);
    }
}
