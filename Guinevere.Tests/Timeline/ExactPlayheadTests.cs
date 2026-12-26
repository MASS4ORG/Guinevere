using Guinevere.Tests.Mocks;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks exact clock positions and selection validity after document history changes.</summary>
public sealed class ExactPlayheadTests
{
    /// <summary>Host toolbar commands prune deleted identities even before the next canvas preparation.</summary>
    [Fact]
    public void PublicCommandsPruneSelectionAfterExternalUndo()
    {
        var clip = new TimelineClip { Duration = new(1, 1) };
        var history = new TimelineHistory(new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] });
        var canvas = new TimelineCanvas { History = history, PlayheadTime = new(2, 1) };
        canvas.Selection.Add(clip.Id);
        Assert.True(canvas.CopySelection());
        Assert.True(canvas.PasteSelection());
        Assert.True(history.Undo());
        Assert.False(canvas.SplitSelection());
        Assert.Empty(canvas.Selection);
        Assert.Null(canvas.EditError);
        Assert.False(history.CanUndo);
        Assert.True(canvas.PasteSelection());
    }

    /// <summary>Pasting and splitting preserve the exact rational frame supplied by a host clock.</summary>
    [Fact]
    public void ClipCommandsUseExactHostPlayhead()
    {
        var clip = new TimelineClip { Duration = new TimelineTime(1, 1) };
        var history = new TimelineHistory(new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] });
        var frame = new TimelineFrameRate(30000, 1001).AtFrame(1);
        var canvas = new TimelineCanvas { History = history, PlayheadTime = frame };
        canvas.Selection.Add(clip.Id);
        Assert.True(canvas.CopySelection());
        Assert.True(canvas.PasteSelection());
        Assert.Equal(frame, history.Document.Tracks[0].Clips[1].Start);
        Assert.True(history.Undo());
        canvas.Selection.Clear();
        canvas.Selection.Add(clip.Id);
        Assert.True(canvas.SplitSelection());
        Assert.Equal(frame, history.Document.Tracks[0].Clips[1].Start);
        Assert.Equal(frame, history.Document.Tracks[0].Clips[1].SourceOffset);
    }

    /// <summary>Frame stepping emits exact requests without changing the externally owned clock.</summary>
    [Fact]
    public void KeyboardSteppingKeepsRationalFramePrecision()
    {
        using var harness = new FrameHarness(800, 300);
        var rate = new TimelineFrameRate(30000, 1001);
        var canvas = new TimelineCanvas { FrameRate = rate, PlayheadTime = rate.AtFrame(100) };
        var requests = new List<TimelineTime>();
        canvas.ExactScrubRequested = requests.Add;
        void Draw(Gui gui) => canvas.Draw(gui, new TimelineDocument(), id: "timeline");
        harness.Frame(Draw);
        harness.Gui.Focus.RequestFocus("timeline");
        harness.Frame(Draw);
        Key(harness, Draw, KeyboardKey.Right);
        Key(harness, Draw, KeyboardKey.Left);
        Assert.Equal([rate.AtFrame(101), rate.AtFrame(99)], requests);
        Assert.Equal(rate.AtFrame(100), canvas.PlayheadTime);
    }

    /// <summary>External undo and keyboard redo remove identities no longer present in the document.</summary>
    [Fact]
    public void HistoryChangesPruneStaleSelection()
    {
        using var harness = new FrameHarness(800, 300);
        var clip = new TimelineClip { Start = new(1, 1), Duration = new(1, 1) };
        var history = new TimelineHistory(new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] });
        var canvas = new TimelineCanvas { History = history, PlayheadTime = new(3, 1) };
        canvas.Selection.Add(clip.Id);
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, id: "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Click(Draw, new Vector2(300, 44));
        harness.Input.PressKey(KeyboardKey.LeftControl);
        Key(harness, Draw, KeyboardKey.C);
        Key(harness, Draw, KeyboardKey.V);
        var pasted = Assert.Single(canvas.Selection);
        Key(harness, Draw, KeyboardKey.Z);
        Assert.Empty(canvas.Selection);
        Key(harness, Draw, KeyboardKey.Y);
        canvas.Selection.Add(pasted);
        Key(harness, Draw, KeyboardKey.X);
        Assert.Empty(canvas.Selection);
        Key(harness, Draw, KeyboardKey.Z);
        canvas.Selection.Add(pasted);
        Key(harness, Draw, KeyboardKey.Y);
        Assert.Empty(canvas.Selection);
        harness.Input.ReleaseKey(KeyboardKey.LeftControl);
        canvas.Selection.Add(clip.Id);
        history.Execute(document => TimelineEdits.Delete(document, [clip.Id]));
        harness.Frame(Draw);
        Assert.Empty(canvas.Selection);
    }

    static void Key(FrameHarness harness, Action<Gui> draw, KeyboardKey key)
    {
        harness.Input.PressKey(key);
        harness.Frame(draw);
        harness.Input.ReleaseKey(key);
        harness.Frame(draw);
    }
}
