using Guinevere.Tests.Mocks;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks timeline transport, viewport, and host media behavior.</summary>
public sealed class TransportTests
{
    /// <summary>Checks that a captured scrub owns the displayed playhead over external clock updates.</summary>
    [Fact]
    public void ExternalClockCannotReplacePlayheadDuringCapturedScrub()
    {
        using var harness = new FrameHarness(800, 300);
        var canvas = new TimelineCanvas();
        var requests = new List<double>();
        canvas.ScrubRequested = requests.Add;
        void Draw(Gui gui) => canvas.Draw(gui, new TimelineDocument(), "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Input.MoveTo(new Vector2(300, 10));
        harness.Input.PressButton();
        harness.Frame(Draw);
        Assert.True(canvas.IsScrubbing);
        canvas.Playhead = 25;
        Assert.InRange(canvas.Playhead, 0.999, 1.001);
        harness.Input.MoveTo(new Vector2(350, 10));
        harness.Frame(Draw);
        canvas.Playhead = 26;
        Assert.InRange(canvas.Playhead, 1.499, 1.501);
        harness.Input.ReleaseButton();
        harness.Frame(Draw);
        Assert.False(canvas.IsScrubbing);
        Assert.InRange(canvas.Playhead, 1.499, 1.501);
        Assert.Equal(2, requests.Count);
    }

    /// <summary>Checks host transport requests and frame stepping from keyboard input.</summary>
    [Fact]
    public void KeyboardTransportRequestsFrameStepsAndHomeUseHostClock()
    {
        using var harness = new FrameHarness(800, 300);
        var canvas = new TimelineCanvas { FrameRate = new TimelineFrameRate(24) };
        var transport = new List<TimelineTransportRequest>();
        var scrub = new List<double>();
        canvas.TransportRequested = transport.Add;
        canvas.ScrubRequested = scrub.Add;
        canvas.Playhead = 2;
        canvas.Viewport.SetView(8, 100);
        void Draw(Gui gui) => canvas.Draw(gui, new TimelineDocument(), "timeline");
        harness.Frame(Draw);
        harness.Gui.Focus.RequestFocus("timeline");
        harness.Frame(Draw);
        Key(harness, Draw, KeyboardKey.Space);
        Key(harness, Draw, KeyboardKey.S);
        Key(harness, Draw, KeyboardKey.Right);
        Key(harness, Draw, KeyboardKey.Home);
        Assert.Equal([TimelineTransportRequest.PlayPause, TimelineTransportRequest.Stop], transport);
        Assert.Single(scrub);
        Assert.Equal(2 + 1d / 24, scrub[0], 8);
        Assert.Equal(0, canvas.Viewport.Start, 8);
        Assert.Equal(2, canvas.Playhead, 8);
    }

    /// <summary>Checks that keyboard delete, undo, and fit update the timeline history and view.</summary>
    [Fact]
    public void KeyboardUndoDeleteAndFitOperateOnHistory()
    {
        using var harness = new FrameHarness(800, 300);
        var clip = new TimelineClip { Start = TimelineTime.FromSeconds(4), Duration = TimelineTime.FromSeconds(2) };
        var history = new TimelineHistory(new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] });
        var canvas = new TimelineCanvas { History = history };
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        canvas.Selection.Add(clip.Id);
        harness.Gui.Focus.RequestFocus("timeline");
        harness.Frame(Draw);
        Key(harness, Draw, KeyboardKey.Delete);
        Assert.Empty(history.Document.Tracks[0].Clips);
        Key(harness, Draw, KeyboardKey.Z, KeyboardKey.LeftControl);
        Assert.Equal(clip, Assert.Single(history.Document.Tracks[0].Clips));
        canvas.Viewport.SetView(20, 10);
        Key(harness, Draw, KeyboardKey.F);
        Assert.InRange(canvas.Viewport.Start, 3.9, 4.1);
        Assert.InRange(canvas.Viewport.PixelsPerSecond, 291, 293);
    }

    /// <summary>Checks follow mode lookahead and disabling follow behavior.</summary>
    [Fact]
    public void FollowModeRespectsLookaheadAndCanBeDisabled()
    {
        using var harness = new FrameHarness(800, 300);
        var canvas = new TimelineCanvas { FollowPlayhead = true, FollowLookahead = 0.25 };
        void Draw(Gui gui) => canvas.Draw(gui, new TimelineDocument(), "timeline");
        harness.Frame(Draw);
        canvas.Playhead = 5;
        harness.Frame(Draw);
        var widthSeconds = 600 / canvas.Viewport.PixelsPerSecond;
        Assert.Equal(5 - widthSeconds * 0.75, canvas.Viewport.Start, 6);
        canvas.FollowPlayhead = false;
        var start = canvas.Viewport.Start;
        canvas.Playhead = 20;
        harness.Frame(Draw);
        Assert.Equal(start, canvas.Viewport.Start, 8);
    }

    /// <summary>Checks that host media callbacks receive the visible clip interval.</summary>
    [Fact]
    public void MediaCallbackGetsVisibleIntersectionForCustomMedia()
    {
        using var harness = new FrameHarness(800, 300);
        var clip = new TimelineClip { Start = TimelineTime.Zero, Duration = TimelineTime.FromSeconds(5) };
        var document = new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] };
        var canvas = new TimelineCanvas();
        canvas.Viewport.SetView(1, 100);
        var ranges = new List<(double Start, double End)>();
        canvas.DrawMedia = (_, _, start, end) => ranges.Add((start, end));
        void Draw(Gui gui) => canvas.Draw(gui, document, "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        Assert.Equal(2, ranges.Count);
        Assert.All(ranges, range =>
        {
            Assert.Equal(1, range.Start, 6);
            Assert.Equal(5, range.End, 6);
        });
    }

    /// <summary>Checks nested row collapse and visibility of muted host content.</summary>
    [Fact]
    public void CollapsedNestedRowsHideChildrenAndMutedTracksRemainHostVisible()
    {
        using var harness = new FrameHarness(800, 300);
        var childClip = new TimelineClip { Start = TimelineTime.Zero, Duration = TimelineTime.FromSeconds(1) };
        var parentClip = new TimelineClip { Start = TimelineTime.Zero, Duration = TimelineTime.FromSeconds(1) };
        var child = new TimelineTrack { IsMuted = true, Clips = [childClip] };
        var parent = new TimelineTrack { Clips = [parentClip], Children = [child] };
        var document = new TimelineDocument { Tracks = [parent] };
        var canvas = new TimelineCanvas();
        void Draw(Gui gui) => canvas.Draw(gui, document, "timeline");
        canvas.CollapsedTracks.Add(parent.Id);
        harness.Frame(Draw);
        harness.Frame(Draw);
        Assert.Equal(1, canvas.VisibleClipCount);
        canvas.CollapsedTracks.Clear();
        harness.Frame(Draw);
        Assert.Equal(2, canvas.VisibleClipCount);
    }

    /// <summary>Checks that a locked track rejects keyboard deletion.</summary>
    [Fact]
    public void LockedTrackRejectsKeyboardDeleteWithoutChangingHistory()
    {
        using var harness = new FrameHarness(800, 300);
        var clip = new TimelineClip { Start = TimelineTime.Zero, Duration = TimelineTime.FromSeconds(1) };
        var track = new TimelineTrack { IsLocked = true, Clips = [clip] };
        var history = new TimelineHistory(new TimelineDocument { Tracks = [track] });
        var canvas = new TimelineCanvas { History = history };
        canvas.Selection.Add(clip.Id);
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Gui.Focus.RequestFocus("timeline");
        harness.Frame(Draw);
        Key(harness, Draw, KeyboardKey.Delete);
        Assert.Equal(clip, Assert.Single(history.Document.Tracks[0].Clips));
        Assert.False(history.CanUndo);
        Assert.NotNull(canvas.EditError);
    }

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
}
