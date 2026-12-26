using Guinevere.Tests.Mocks;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;
/// <summary>Tests interaction behavior.</summary>

public sealed class InteractionTests
{
    /// <summary>Verifies that multi Selection Moves In One Undo Transaction.</summary>
    [Fact]
    public void MultiSelectionMovesInOneUndoTransaction()
    {
        using var harness = new FrameHarness(800, 300);
        var first = Clip(1);
        var second = Clip(3);
        var history = new TimelineHistory(new TimelineDocument
        {
            Tracks = [new TimelineTrack { Clips = [first,
            second] }]
        });
        var canvas = new TimelineCanvas { History = history };
        void Draw(Gui gui)
        {
            canvas.Draw(gui, history.Document, id: "timeline");
        }

        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Click(Draw, new Vector2(300, 44));
        harness.Input.PressKey(KeyboardKey.LeftControl);
        harness.Click(Draw, new Vector2(500, 44));
        harness.Input.ReleaseKey(KeyboardKey.LeftControl);
        Assert.Equal(2, canvas.Selection.Count);
        harness.Input.PressKey(KeyboardKey.LeftAlt);
        Drag(harness, Draw, new Vector2(300, 44), new Vector2(350, 44));
        harness.Input.ReleaseKey(KeyboardKey.LeftAlt);
        Assert.InRange(history.Document.Tracks[0].Clips[0].Start.TotalSeconds, 1.499, 1.501);
        Assert.InRange(history.Document.Tracks[0].Clips[1].Start.TotalSeconds, 3.499, 3.501);
        Assert.True(history.Undo());
        Assert.False(history.CanUndo);
        Assert.Equal(first.Start, history.Document.Tracks[0].Clips[0].Start);
        Assert.Equal(second.Start, history.Document.Tracks[0].Clips[1].Start);
    }
    /// <summary>Verifies that locked Selection Rejects The Whole Move.</summary>

    [Fact]
    public void LockedSelectionRejectsTheWholeMove()
    {
        using var harness = new FrameHarness(800, 300);
        var first = Clip(1);
        var second = Clip(3);
        var document = new TimelineDocument
        {
            Tracks =
            [new TimelineTrack { Clips = [first] }, new TimelineTrack { IsLocked = true, Clips = [second] }]
        };
        var history = new TimelineHistory(document);
        var canvas = new TimelineCanvas { History = history };
        canvas.Selection.Add(first.Id);
        canvas.Selection.Add(second.Id);
        void Draw(Gui gui)
        {
            canvas.Draw(gui, history.Document, id: "timeline");
        }

        harness.Frame(Draw);
        harness.Frame(Draw);
        Drag(harness, Draw, new Vector2(300, 44), new Vector2(350, 44));
        Assert.Same(document, history.Document);
        Assert.False(history.CanUndo);
        Assert.NotNull(canvas.EditError);
    }
    /// <summary>Verifies that scrub Owns Playhead Until Captured Drag Ends.</summary>

    [Fact]
    public void ScrubOwnsPlayheadUntilCapturedDragEnds()
    {
        using var harness = new FrameHarness(800, 300);
        var canvas = new TimelineCanvas();
        void Draw(Gui gui)
        {
            canvas.Draw(gui, new TimelineDocument(), id: "timeline");
        }

        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Input.MoveTo(new Vector2(260, 10));
        harness.Input.PressButton();
        harness.Frame(Draw);
        Assert.True(canvas.IsScrubbing);
        canvas.Playhead = 99;
        Assert.InRange(canvas.Playhead, 0.999, 1.001);
        harness.Input.MoveTo(new Vector2(900, 10));
        harness.Frame(Draw);
        harness.Input.MoveTo(new Vector2(950, 10));
        harness.Frame(Draw);
        harness.Input.ReleaseButton();
        harness.Frame(Draw);
        Assert.False(canvas.IsScrubbing);
        Assert.InRange(canvas.Playhead, 7.899, 7.901);
    }
    /// <summary>Verifies that trimming End Clamps Fades And Can Be Undone.</summary>

    [Fact]
    public void TrimmingEndClampsFadesAndCanBeUndone()
    {
        using var harness = new FrameHarness(800, 300);
        var clip = Clip(1) with { FadeIn = TimelineTime.FromSeconds(0.8), FadeOut = TimelineTime.FromSeconds(0.7) };
        var history = new TimelineHistory(new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] });
        var canvas = new TimelineCanvas { History = history };
        void Draw(Gui gui)
        {
            canvas.Draw(gui, history.Document, id: "timeline");
        }

        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Input.PressKey(KeyboardKey.LeftAlt);
        Drag(harness, Draw, new Vector2(359, 44), new Vector2(309, 44));
        harness.Input.ReleaseKey(KeyboardKey.LeftAlt);
        var result = history.Document.Tracks[0].Clips[0];
        Assert.InRange(result.Duration.TotalSeconds, 0.499, 0.501);
        Assert.Equal(result.Duration, result.FadeIn);
        Assert.Equal(result.Duration, result.FadeOut);
        Assert.True(history.Undo());
        Assert.Equal(clip, history.Document.Tracks[0].Clips[0]);
    }
    /// <summary>Verifies that drag Snaps To Marker.</summary>

    [Fact]
    public void DragSnapsToMarker()
    {
        using var harness = new FrameHarness(800, 300);
        var clip = Clip(1);
        var history = new TimelineHistory(new TimelineDocument
        {
            Tracks = [new TimelineTrack { Clips = [clip] }],
            Markers = [new TimelineMarker { Time = TimelineTime.FromSeconds(2.5) }]
        });
        var canvas = new TimelineCanvas { History = history, FrameRate = new TimelineFrameRate(1), GridInterval = 0 };

        void Draw(Gui gui)
        {
            canvas.Draw(gui, history.Document, id: "timeline");
        }

        harness.Frame(Draw);
        harness.Frame(Draw);
        Drag(harness, Draw, new Vector2(300, 44), new Vector2(447, 44));
        Assert.InRange(history.Document.Tracks[0].Clips[0].Start.TotalSeconds, 2.499, 2.501);
    }

    /// <summary>Disabling overlap rejects a move that would create a new same-track intersection.</summary>
    [Fact]
    public void DisabledClipOverlapRejectsConflictingMove()
    {
        using var harness = new FrameHarness(800, 300);
        var first = Clip(1);
        var second = Clip(3);
        var history = new TimelineHistory(new TimelineDocument { Tracks = [new TimelineTrack { Clips = [first, second] }] });
        var canvas = new TimelineCanvas { History = history, AllowClipOverlap = false };
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, id: "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Input.PressKey(KeyboardKey.LeftAlt);
        Drag(harness, Draw, new Vector2(300, 44), new Vector2(440, 44));
        harness.Input.ReleaseKey(KeyboardKey.LeftAlt);
        Assert.Equal(first.Start, history.Document.Tracks[0].Clips[0].Start);
        Assert.NotNull(canvas.EditError);
    }

    /// <summary>Marquee selection adds clips whose visible bounds intersect the drag rectangle.</summary>
    [Fact]
    public void MarqueeSelectsIntersectedClips()
    {
        using var harness = new FrameHarness(800, 300);
        var clip = Clip(1);
        var history = new TimelineHistory(new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] });
        var canvas = new TimelineCanvas { History = history };
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, id: "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        Drag(harness, Draw, new Vector2(200, 35), new Vector2(360, 58));
        Assert.Contains(clip.Id, canvas.Selection);
    }

    /// <summary>Track headers collapse descendants and drag onto another header to reparent.</summary>
    [Fact]
    public void TrackHeadersCollapseAndReparentTracks()
    {
        using var harness = new FrameHarness(800, 300);
        var child = new TimelineTrack { Name = "Child" };
        var source = new TimelineTrack { Name = "Source", Children = [child] };
        var destination = new TimelineTrack { Name = "Destination" };
        var history = new TimelineHistory(new TimelineDocument { Tracks = [source, destination] });
        var canvas = new TimelineCanvas { History = history };
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, id: "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Click(Draw, new Vector2(8, 44));
        Assert.Contains(source.Id, canvas.CollapsedTracks);
        harness.Click(Draw, new Vector2(8, 44));
        Drag(harness, Draw, new Vector2(40, 76), new Vector2(40, 108));
        Assert.Empty(history.Document.Tracks[0].Children);
        Assert.Contains(child.Id, history.Document.Tracks[1].Children.Select(static track => track.Id));
    }

    /// <summary>Dragging the selected fade handle edits the clip envelope as one history entry.</summary>
    [Fact]
    public void FadeHandleEditsFadeIn()
    {
        using var harness = new FrameHarness(800, 300);
        var clip = Clip(1) with
        {
            FadeIn = TimelineTime.FromSeconds(0.2),
            FadeOut = TimelineTime.FromSeconds(0.2)
        };
        var history = new TimelineHistory(new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] });
        var canvas = new TimelineCanvas { History = history };
        canvas.Selection.Add(clip.Id);
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, id: "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Input.PressKey(KeyboardKey.LeftAlt);
        Drag(harness, Draw, new Vector2(280, 34), new Vector2(300, 34));
        harness.Input.ReleaseKey(KeyboardKey.LeftAlt);
        Assert.InRange(history.Document.Tracks[0].Clips[0].FadeIn.TotalSeconds, 0.399, 0.401);
        Assert.True(history.Undo());
        Assert.Equal(clip.FadeIn, history.Document.Tracks[0].Clips[0].FadeIn);
    }

    /// <summary>A selected zero-length fade handle can create a fade from the clip edge.</summary>
    [Fact]
    public void FadeHandleCreatesFadeFromZero()
    {
        using var harness = new FrameHarness(800, 300);
        var clip = Clip(1);
        var history = new TimelineHistory(new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] });
        var canvas = new TimelineCanvas { History = history };
        canvas.Selection.Add(clip.Id);
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, id: "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Input.PressKey(KeyboardKey.LeftAlt);
        Drag(harness, Draw, new Vector2(260, 34), new Vector2(280, 34));
        harness.Input.ReleaseKey(KeyboardKey.LeftAlt);
        Assert.InRange(history.Document.Tracks[0].Clips[0].FadeIn.TotalSeconds, 0.199, 0.201);
    }

    /// <summary>A vertical weight gesture previews a selected clip and commits one reversible edit.</summary>
    [Fact]
    public void BlendWeightHandleCommitsOneEdit()
    {
        using var harness = new FrameHarness(800, 300);
        var clip = Clip(1);
        var history = new TimelineHistory(new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] });
        var canvas = new TimelineCanvas { History = history };
        canvas.Selection.Add(clip.Id);
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, id: "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        Drag(harness, Draw, new Vector2(310, 48), new Vector2(310, 28));
        Assert.Equal(1.5, history.Document.Tracks[0].Clips[0].Weight, 8);
        Assert.True(history.Undo());
        Assert.False(history.CanUndo);
    }
    /// <summary>Verifies that trimming Start Preserves Source Mapping.</summary>

    [Fact]
    public void TrimmingStartPreservesSourceMapping()
    {
        using var harness = new FrameHarness(800, 300);
        var clip = Clip(1) with
        {
            SourceOffset = TimelineTime.FromSeconds(4),
            PlaybackRateNumerator = 2,
            FadeOut = TimelineTime.FromSeconds(0.8)
        };
        var history = new TimelineHistory(new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] });
        var canvas = new TimelineCanvas { History = history };
        void Draw(Gui gui)
        {
            canvas.Draw(gui, history.Document, id: "timeline");
        }

        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Input.PressKey(KeyboardKey.LeftAlt);
        Drag(harness, Draw, new Vector2(261, 44), new Vector2(311, 44));
        harness.Input.ReleaseKey(KeyboardKey.LeftAlt);
        var result = history.Document.Tracks[0].Clips[0];
        Assert.InRange(result.Start.TotalSeconds, 1.499, 1.501);
        Assert.InRange(result.SourceOffset.TotalSeconds, 4.999, 5.001);
        Assert.Equal(result.Duration, result.FadeOut);
    }

    static TimelineClip Clip(int start) => new()
    {
        Start = TimelineTime.FromSeconds(start),
        Duration = TimelineTime.FromSeconds(1)
    };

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
