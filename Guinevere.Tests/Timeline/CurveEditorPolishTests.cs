using Guinevere.Tests.Mocks;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks channel visibility, the value axis, the playhead, dope sheet scrolling and conforming.</summary>
public sealed class CurveEditorPolishTests
{
    /// <summary>A hidden channel is neither clicked, marqueed nor selected with Select All.</summary>
    [Fact]
    public void HiddenChannelsAreNotHitOrSelected()
    {
        using var harness = new FrameHarness(800, 300);
        var (editor, draw) = Editor(harness, Channel("A", Key(1, 1)), Channel("B", Key(2, -1)));
        editor.HiddenChannels.Add(editor.History.Channels[1].Id);
        harness.Frame(draw);
        harness.Click(draw, new(400, 200));
        Assert.Empty(editor.Selection);
        Drag(harness, draw, new(210, 5), new(700, 290));
        Assert.Equal(editor.History.Channels[0].Id, Assert.Single(editor.Selection).ChannelId);
        editor.Selection.Clear();
        Press(harness, draw, KeyboardKey.A, KeyboardKey.LeftControl);
        Assert.Equal(editor.History.Channels[0].Id, Assert.Single(editor.Selection).ChannelId);
    }

    /// <summary>A channel row toggles visibility, Alt solos it and a second Alt click shows everything.</summary>
    [Fact]
    public void ChannelRowsToggleAndSolo()
    {
        using var harness = new FrameHarness(800, 300);
        var (editor, draw) = Editor(harness, Channel("A", Key(1, 1)), Channel("B", Key(2, -1)));
        var ids = editor.History.Channels.Select(static channel => channel.Id).ToArray();
        editor.Selection.Add(new(ids[0], TimelineTime.FromSeconds(1)));
        harness.Click(draw, new(100, 12));
        Assert.Equal([ids[0]], editor.HiddenChannels);
        Assert.Empty(editor.Selection);
        harness.Click(draw, new(100, 12));
        Assert.Empty(editor.HiddenChannels);
        harness.Input.PressKey(KeyboardKey.LeftAlt);
        harness.Click(draw, new(100, 36));
        Assert.Equal([ids[0]], editor.HiddenChannels);
        harness.Click(draw, new(100, 36));
        Assert.Empty(editor.HiddenChannels);
    }

    /// <summary>Soloing a channel fits the value axis to it and leaves time alone.</summary>
    [Fact]
    public void SoloFitsTheValueAxisToTheShownChannel()
    {
        using var harness = new FrameHarness(800, 300);
        var (editor, draw) = Editor(harness, Channel("A", Key(1, -70), Key(2, 70)),
            Channel("B", Key(1, 0), Key(2, 3)));
        var start = editor.Viewport.Start;
        harness.Input.PressKey(KeyboardKey.LeftAlt);
        harness.Click(draw, new(100, 36));
        Assert.Equal(1.5, editor.ValueCenter, 8);
        Assert.Equal(260 / 3d, editor.PixelsPerValue, 8);
        Assert.Equal(start, editor.Viewport.Start, 8);
    }

    /// <summary>Shift and wheel changes the value scale about the pointer and leaves time alone.</summary>
    [Fact]
    public void ValueZoomKeepsTheValueUnderThePointer()
    {
        using var harness = new FrameHarness(800, 300);
        var (editor, draw) = Editor(harness, Channel("A", Key(1, 1)));
        harness.Input.PressKey(KeyboardKey.LeftShift);
        harness.Input.MoveTo(new(400, 50));
        harness.Input.Scroll(2);
        harness.Frame(draw);
        Assert.True(editor.PixelsPerValue > 50);
        Assert.Equal(2, editor.ValueCenter + 100 / editor.PixelsPerValue, 8);
        Assert.Equal(100, editor.Viewport.PixelsPerSecond, 8);
    }

    /// <summary>The playhead is drawn over the plot in both modes.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlayheadIsDrawn(bool dopeSheet)
    {
        using var harness = new FrameHarness(800, 300);
        var (editor, draw) = Editor(harness, Channel("A", Key(1, 1)));
        editor.DopeSheet = dopeSheet;
        editor.PlayheadTime = TimelineTime.FromSeconds(3);
        harness.Frame(draw);
        harness.Frame(draw);
        using var image = harness.Snapshot();
        using var pixels = SKBitmap.FromImage(image);
        var pixel = pixels.GetPixel(500, 250);
        Assert.True(pixel is { Red: > 200, Green: > 150, Blue: < 150 }, pixel.ToString());
    }

    /// <summary>Paste starts at the playhead.</summary>
    [Fact]
    public void PasteStartsAtThePlayhead()
    {
        using var harness = new FrameHarness(800, 300);
        var (editor, draw) = Editor(harness, Channel("A", Key(1, 1)));
        editor.PlayheadTime = TimelineTime.FromSeconds(3);
        harness.Click(draw, new(300, 100));
        Press(harness, draw, KeyboardKey.C, KeyboardKey.LeftControl);
        Press(harness, draw, KeyboardKey.V, KeyboardKey.LeftControl);
        Assert.Equal(TimelineTime.FromSeconds(3), editor.History.Channels[0].Curve.Keys[1].Time);
    }

    /// <summary>A double click on a curve adds one key on it, in one undo step.</summary>
    [Fact]
    public void DoubleClickInsertsAKeyOnTheCurve()
    {
        using var harness = new FrameHarness(800, 300);
        var (editor, draw) = Editor(harness, Channel("A", Key(0, 0), Key(2, 2)));
        harness.Click(draw, new(300, 101));
        harness.Click(draw, new(300, 101));
        var inserted = editor.History.Channels[0].Curve.Keys[1];
        Assert.Equal(TimelineTime.FromSeconds(1), inserted.Time);
        Assert.Equal(1, inserted.Value, 8);
        Assert.Single(editor.Selection);
        editor.History.Undo();
        Assert.False(editor.History.CanUndo);
    }

    /// <summary>Release commits the last valid preview, even when the pointer ends on another key.</summary>
    [Fact]
    public void ReleaseOnACollisionCommitsThePreview()
    {
        using var harness = new FrameHarness(800, 300);
        var (editor, draw) = Editor(harness, Channel("A", Key(1, 0), Key(2, 0)));
        harness.Input.MoveTo(new(300, 150));
        harness.Input.PressButton();
        harness.Frame(draw);
        harness.Input.MoveTo(new(350, 150));
        harness.Frame(draw);
        harness.Input.MoveTo(new(400, 150));
        harness.Frame(draw);
        var shown = editor.PreviewChannels;
        harness.Input.ReleaseButton();
        harness.Frame(draw);
        Assert.Equal(shown, editor.History.Channels);
        Assert.Equal(1.5, editor.History.Channels[0].Curve.Keys[0].Time.TotalSeconds, 8);
        Assert.Equal(TimelineTime.FromSeconds(1.5), Assert.Single(editor.Selection).Time);
    }

    /// <summary>Shift constrains a curve drag to its dominant axis.</summary>
    [Fact]
    public void ShiftDragMovesAlongOneAxis()
    {
        using var harness = new FrameHarness(800, 300);
        var (editor, draw) = Editor(harness, Channel("A", Key(1, 0)));
        harness.Click(draw, new(300, 150));
        harness.Input.PressKey(KeyboardKey.LeftShift);
        Drag(harness, draw, new(300, 150), new(310, 100));
        var key = editor.History.Channels[0].Curve.Keys[0];
        Assert.Equal(TimelineTime.FromSeconds(1), key.Time);
        Assert.Equal(1, key.Value, 8);
    }

    /// <summary>A key at the first visible time is grabbed by its right half, never over the header.</summary>
    [Fact]
    public void KeysAreClippedToThePlot()
    {
        using var harness = new FrameHarness(800, 300);
        var (editor, draw) = Editor(harness, Channel("A", Key(0, 0)));
        editor.DopeSheet = true;
        harness.Frame(draw);
        harness.Click(draw, new(197, 16));
        Assert.Empty(editor.Selection);
        harness.Click(draw, new(203, 16));
        Assert.Single(editor.Selection);
    }

    /// <summary>Overflowing lanes scroll with the scrollbar and stop one empty row past the last.</summary>
    [Fact]
    public void LaneScrollbarClampsToOneEmptyRow()
    {
        using var harness = new FrameHarness(800, 80);
        var (editor, draw) = Editor(harness,
            [.. Enumerable.Range(0, 5).Select(static i => Channel($"{i}", Key(1, 1)))]);
        editor.DopeSheet = true;
        harness.Frame(draw);
        harness.Frame(draw);
        Drag(harness, draw, new(796, 10), new(796, 79));
        Assert.Equal(6 * 32 - 80, editor.VerticalOffset, 8);
        editor.VerticalOffset = 1000;
        harness.Frame(draw);
        Assert.Equal(6 * 32 - 80, editor.VerticalOffset, 8);
    }

    /// <summary>Conforming snaps keys, keeps the nearest of colliding keys and undoes as one edit.</summary>
    [Fact]
    public void ConformSnapsKeysInOneUndoStep()
    {
        var history = new TimelineCurveEditorHistory(
            [Channel("A", Key(0.04, 1), Key(0.09, 2), Key(0.52, 3)), Channel("B", Key(1, 4))]);
        var viewport = new TimelineViewport { FrameRate = new(10) };
        Assert.False(history.ConformToFrames(viewport));
        viewport.SnapToFrames = true;
        var before = history.Channels;
        var stale = new TimelineKeySelection { new(before[0].Id, new(1, 25)) };
        Assert.True(history.ConformToFrames(viewport));
        var keys = history.Channels[0].Curve.Keys;
        Assert.Equal([new(0, 1), new(1, 10), new(1, 2)], keys.Select(static key => key.Time));
        Assert.Equal([1d, 2d, 3d], keys.Select(static key => key.Value));
        Assert.Same(before[1], history.Channels[1]);
        Assert.False(history.ConformToFrames(viewport));
        var conformed = history.Channels;
        history.Delete(stale);
        history.SetInterpolation(stale, TimelineInterpolation.Step);
        history.Transform(stale, TimelineTime.Zero, 2, TimelineTime.Zero);
        Assert.Equal(conformed, history.Channels);
        history.Undo();
        Assert.False(history.CanUndo);

        var colliding = new TimelineCurveEditorHistory([Channel("C", Key(0.07, 1), Key(0.11, 2))]);
        Assert.True(colliding.ConformToFrames(viewport));
        Assert.Equal(2, Assert.Single(colliding.Channels[0].Curve.Keys).Value);
    }

    static (TimelineCurveEditor Editor, Action<Gui> Draw) Editor(FrameHarness harness,
        params TimelineCurveChannel[] channels)
    {
        var editor = new TimelineCurveEditor(new TimelineCurveEditorHistory(channels));
        void Draw(Gui gui) => editor.Draw(gui, "curve");
        harness.Frame(Draw);
        harness.Frame(Draw);
        return (editor, Draw);
    }

    static TimelineCurveChannel Channel(string name, params TimelineKeyframe<double>[] keys) =>
        new(Guid.NewGuid(), name, new(keys, TimelineSemantics.Scalar));

    static TimelineKeyframe<double> Key(double time, double value) =>
        new(TimelineTime.FromSeconds(time), value, 0, 0);

    static void Press(FrameHarness harness, Action<Gui> draw, KeyboardKey key, KeyboardKey modifier)
    {
        harness.Input.PressKey(modifier);
        harness.Input.PressKey(key);
        harness.Frame(draw);
        harness.Input.ReleaseKey(key);
        harness.Input.ReleaseKey(modifier);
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
