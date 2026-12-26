using Guinevere.Tests.Mocks;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks clip commands, clipboard selection, and captured source and track edits.</summary>
public sealed class ClipCommandTests
{
    /// <summary>Copy and repeated paste retain track placement, source data, and relative timing.</summary>
    [Fact]
    public void ClipboardPastesAtPlayheadAndSelectsCopies()
    {
        var first = Clip(1);
        var second = Clip(3);
        var history = new TimelineHistory(new TimelineDocument
        {
            Tracks = [new TimelineTrack { Clips = [first] }, new TimelineTrack { Clips = [second] }]
        });
        var canvas = new TimelineCanvas { History = history, Playhead = 5 };
        canvas.Selection.Add(first.Id);
        canvas.Selection.Add(second.Id);
        Assert.True(canvas.CopySelection());
        Assert.False(history.CanUndo);
        Assert.True(canvas.PasteSelection());
        Assert.Equal(new TimelineTime(5, 1), history.Document.Tracks[0].Clips[1].Start);
        Assert.Equal(new TimelineTime(7, 1), history.Document.Tracks[1].Clips[1].Start);
        Assert.DoesNotContain(first.Id, canvas.Selection);
        Assert.Equal(2, canvas.Selection.Count);
        Assert.True(canvas.PasteSelection());
        Assert.Equal(3, history.Document.Tracks[0].Clips.Length);
        Assert.True(history.Undo());
        Assert.True(history.Undo());
        Assert.False(history.CanUndo);
        Assert.Single(history.Document.Tracks[0].Clips);
    }

    /// <summary>A rejected cut preserves both the previous clipboard and the selected clips.</summary>
    [Fact]
    public void LockedCutPreservesClipboardAndHistory()
    {
        var first = Clip(1);
        var locked = Clip(3);
        var document = new TimelineDocument
        {
            Tracks = [new TimelineTrack { Clips = [first] },
                new TimelineTrack { IsLocked = true, Clips = [locked] }]
        };
        var history = new TimelineHistory(document);
        var canvas = new TimelineCanvas { History = history, Playhead = 5 };
        canvas.Selection.Add(first.Id);
        Assert.True(canvas.CopySelection());
        canvas.Selection.Clear();
        canvas.Selection.Add(locked.Id);
        Assert.False(canvas.CutSelection());
        Assert.NotNull(canvas.EditError);
        Assert.Same(document, history.Document);
        Assert.Contains(locked.Id, canvas.Selection);
        Assert.False(history.CanUndo);
        Assert.True(canvas.PasteSelection());
        Assert.Null(canvas.EditError);
        Assert.Equal(2, history.Document.Tracks[0].Clips.Length);
        Assert.Single(history.Document.Tracks[1].Clips);
    }

    /// <summary>Cut, duplicate, and split each create one reversible document edit.</summary>
    [Fact]
    public void CommandsAreAtomicAndUndoable()
    {
        var clip = Clip(1);
        var document = new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] };
        var history = new TimelineHistory(document);
        var canvas = new TimelineCanvas { History = history, Playhead = 1.5 };
        canvas.Selection.Add(clip.Id);
        Assert.True(canvas.CutSelection());
        Assert.Empty(canvas.Selection);
        Assert.Empty(history.Document.Tracks[0].Clips);
        Assert.True(history.Undo());
        canvas.Selection.Add(clip.Id);
        Assert.True(canvas.DuplicateSelection());
        Assert.Equal(new TimelineTime(2, 1), history.Document.Tracks[0].Clips[1].Start);
        Assert.DoesNotContain(clip.Id, canvas.Selection);
        Assert.True(history.Undo());
        canvas.Selection.Clear();
        canvas.Selection.Add(clip.Id);
        Assert.True(canvas.SplitSelection());
        Assert.Equal(2, history.Document.Tracks[0].Clips.Length);
        Assert.True(history.Undo());
        Assert.Same(document, history.Document);
        Assert.False(history.CanUndo);
        canvas.Playhead = 5;
        Assert.False(canvas.SplitSelection());
        Assert.Same(document, history.Document);
        Assert.False(history.CanUndo);
    }

    /// <summary>Commands without selection or history do not create edits or throw.</summary>
    [Fact]
    public void MissingSelectionAndHistoryAreNoOps()
    {
        var canvas = new TimelineCanvas();
        Assert.False(canvas.CopySelection());
        Assert.False(canvas.CutSelection());
        Assert.False(canvas.PasteSelection());
        Assert.False(canvas.DuplicateSelection());
        Assert.False(canvas.SplitSelection());
        canvas.History = new TimelineHistory(new TimelineDocument());
        Assert.False(canvas.CopySelection());
        Assert.False(canvas.CutSelection());
        Assert.False(canvas.DuplicateSelection());
        canvas.Selection.Add(Guid.NewGuid());
        Assert.False(canvas.CopySelection());
        Assert.False(canvas.DuplicateSelection());
        Assert.False(canvas.History.CanUndo);
    }

    /// <summary>Clipboard shortcuts share the same transactional commands as host controls.</summary>
    [Fact]
    public void KeyboardCommandsSelectDuplicateSplitAndPaste()
    {
        using var harness = new FrameHarness(800, 300);
        var clip = Clip(1);
        var history = new TimelineHistory(new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] });
        var canvas = new TimelineCanvas { History = history, PlayheadTime = new(3, 2) };
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, id: "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Click(Draw, new Vector2(300, 44));
        harness.Input.PressKey(KeyboardKey.LeftControl);
        Key(harness, Draw, KeyboardKey.A);
        Assert.Contains(clip.Id, canvas.Selection);
        Key(harness, Draw, KeyboardKey.D);
        Assert.Equal(2, history.Document.Tracks[0].Clips.Length);
        Key(harness, Draw, KeyboardKey.Z);
        Key(harness, Draw, KeyboardKey.A);
        Key(harness, Draw, KeyboardKey.B);
        Assert.Equal(2, history.Document.Tracks[0].Clips.Length);
        Assert.Equal(new TimelineTime(3, 2), history.Document.Tracks[0].Clips[1].Start);
        Key(harness, Draw, KeyboardKey.A);
        Key(harness, Draw, KeyboardKey.C);
        canvas.PlayheadTime = new(4, 1);
        Key(harness, Draw, KeyboardKey.V);
        Assert.Equal(4, history.Document.Tracks[0].Clips.Length);
        harness.Input.ReleaseKey(KeyboardKey.LeftControl);
    }

    /// <summary>Dragging between tracks preserves relative rows for a multi-track selection.</summary>
    [Fact]
    public void DragMovesSelectionAcrossTracksInOneTransaction()
    {
        using var harness = new FrameHarness(800, 300);
        var first = Clip(1);
        var second = Clip(3);
        var history = new TimelineHistory(new TimelineDocument
        {
            Tracks = [new TimelineTrack { Clips = [first] }, new TimelineTrack { Clips = [second] },
                new TimelineTrack()]
        });
        var canvas = new TimelineCanvas { History = history };
        canvas.Selection.Add(first.Id);
        canvas.Selection.Add(second.Id);
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, id: "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        Drag(harness, Draw, new Vector2(300, 44), new Vector2(350, 76));
        Assert.Empty(history.Document.Tracks[0].Clips);
        Assert.Equal(first.Id, Assert.Single(history.Document.Tracks[1].Clips).Id);
        Assert.Equal(second.Id, Assert.Single(history.Document.Tracks[2].Clips).Id);
        Assert.Equal(new TimelineTime(3, 2), history.Document.Tracks[1].Clips[0].Start);
        Assert.True(history.Undo());
        Assert.False(history.CanUndo);
        Assert.Equal(first, history.Document.Tracks[0].Clips[0]);
    }

    /// <summary>A vertical move to a locked track rejects every clip in the gesture.</summary>
    [Fact]
    public void LockedDestinationRejectsDrag()
    {
        using var harness = new FrameHarness(800, 300);
        var clip = Clip(1);
        var document = new TimelineDocument
        {
            Tracks = [new TimelineTrack { Clips = [clip] }, new TimelineTrack { IsLocked = true }]
        };
        var history = new TimelineHistory(document);
        var canvas = new TimelineCanvas { History = history };
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, id: "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        Drag(harness, Draw, new Vector2(300, 44), new Vector2(300, 76));
        Assert.Same(document, history.Document);
        Assert.False(history.CanUndo);
        Assert.NotNull(canvas.EditError);
    }

    /// <summary>Detaching history during a captured gesture cancels the pending document edit.</summary>
    [Fact]
    public void DetachingHistoryCancelsCapturedClipEdit()
    {
        using var harness = new FrameHarness(800, 300);
        var clip = Clip(1);
        var document = new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] };
        var history = new TimelineHistory(document);
        var canvas = new TimelineCanvas { History = history };
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, id: "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Input.MoveTo(new Vector2(300, 44));
        harness.Input.PressButton();
        harness.Frame(Draw);
        harness.Input.MoveTo(new Vector2(325, 44));
        harness.Frame(Draw);
        canvas.History = null;
        harness.Input.MoveTo(new Vector2(350, 44));
        harness.Frame(Draw);
        harness.Input.ReleaseButton();
        harness.Frame(Draw);
        Assert.Same(document, history.Document);
        Assert.False(history.CanUndo);
        Assert.Null(canvas.EditError);
    }

    /// <summary>The slip tool changes source time while retaining placement, duration, and track.</summary>
    [Fact]
    public void SlipDragChangesSourceWithoutMovingClip()
    {
        using var harness = new FrameHarness(800, 300);
        var clip = Clip(1) with { PlaybackRateNumerator = -2 };
        var history = new TimelineHistory(new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] });
        var canvas = new TimelineCanvas { History = history, ClipTool = TimelineClipTool.Slip };
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, id: "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        Drag(harness, Draw, new Vector2(300, 44), new Vector2(350, 76));
        var result = Assert.Single(history.Document.Tracks[0].Clips);
        Assert.Equal(clip.Start, result.Start);
        Assert.Equal(clip.Duration, result.Duration);
        Assert.Equal(new TimelineTime(1, 2), result.SourceOffset);
        Assert.True(history.Undo());
        Assert.Equal(clip, history.Document.Tracks[0].Clips[0]);
    }

    static TimelineClip Clip(int start) => new() { Start = new TimelineTime(start, 1), Duration = new(1, 1) };

    static void Key(FrameHarness harness, Action<Gui> draw, KeyboardKey key)
    {
        harness.Input.PressKey(key);
        harness.Frame(draw);
        harness.Input.ReleaseKey(key);
        harness.Frame(draw);
    }

    static void Drag(FrameHarness harness, Action<Gui> draw, Vector2 start, Vector2 end)
    {
        harness.Input.MoveTo(start);
        harness.Input.PressButton();
        harness.Frame(draw);
        harness.Input.MoveTo((start + end) / 2);
        harness.Frame(draw);
        harness.Input.MoveTo(end);
        harness.Frame(draw);
        harness.Input.ReleaseButton();
        harness.Frame(draw);
    }
}
