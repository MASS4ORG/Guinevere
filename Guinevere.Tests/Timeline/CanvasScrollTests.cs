using Guinevere.Tests.Mocks;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks that timeline scrollbars map to the viewport and keep the ruler usable.</summary>
public sealed class CanvasScrollTests
{
    /// <summary>Wheel, middle drag, and vertical thumb movement stop at the final visible track.</summary>
    [Fact]
    public void VerticalScrollStopsAtLastTrack()
    {
        using var harness = new FrameHarness(800, 196);
        var document = ManyTracks();
        var canvas = new TimelineCanvas();
        void Draw(Gui gui) => canvas.Draw(gui, document, "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);

        harness.Input.MoveTo(new(80, 120));
        harness.Input.Scroll(-100);
        harness.Frame(Draw);
        Assert.Equal(268, canvas.Viewport.VerticalOffset, 8);
        Assert.Equal(4, canvas.VisibleClipCount);

        Drag(harness, Draw, new(440, 120), new(440, 92), MouseButton.Middle);
        Assert.Equal(268, canvas.Viewport.VerticalOffset, 8);

        canvas.Viewport.VerticalOffset = 0;
        harness.Frame(Draw);
        Drag(harness, Draw, new(796, 52), new(796, 195), MouseButton.Left);
        Assert.Equal(268, canvas.Viewport.VerticalOffset, 8);
        Assert.Equal(4, canvas.VisibleClipCount);
    }

    /// <summary>Collapsing tracks shrinks the vertical range and leaves the group in view.</summary>
    [Fact]
    public void CollapseReclampsTheScrollOffset()
    {
        using var harness = new FrameHarness(800, 196);
        var group = new TimelineTrack { Children = ManyTracks().Tracks };
        var document = new TimelineDocument { Tracks = [group] };
        var canvas = new TimelineCanvas();
        canvas.Viewport.VerticalOffset = 1000;
        void Draw(Gui gui) => canvas.Draw(gui, document, "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        Assert.True(canvas.Viewport.VerticalOffset > 0);

        canvas.CollapsedTracks.Add(group.Id);
        harness.Frame(Draw);
        Assert.Equal(0, canvas.Viewport.VerticalOffset, 8);
        Assert.Equal(0, canvas.VisibleClipCount);
    }

    /// <summary>Partial rows are clipped below the ruler, which still receives scrub clicks.</summary>
    [Fact]
    public void TrackBodyDoesNotInterceptRulerInput()
    {
        using var harness = new FrameHarness(800, 196);
        var document = ManyTracks();
        var canvas = new TimelineCanvas { History = new TimelineHistory(document) };
        canvas.Viewport.VerticalOffset = 12;
        var scrubs = new List<double>();
        canvas.ScrubRequested = scrubs.Add;
        void Draw(Gui gui) => canvas.Draw(gui, document, "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Click(Draw, new(340, 20));
        Assert.NotEmpty(scrubs);
        Assert.Empty(canvas.Selection);
        harness.Click(Draw, new(340, 46));
        Assert.Contains(document.Tracks[0].Clips[0].Id, canvas.Selection);
    }

    /// <summary>The playhead line remains visible over clip fills.</summary>
    [Fact]
    public void PlayheadDrawsAboveClips()
    {
        using var harness = new FrameHarness(800, 196);
        var canvas = new TimelineCanvas { Playhead = 1.2 };
        var document = ManyTracks();
        void Draw(Gui gui) => canvas.Draw(gui, document, "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        using var image = harness.Snapshot();
        using var pixels = SKBitmap.FromImage(image);
        Assert.Equal(new SKColor(255, 204, 102), pixels.GetPixel(320, 59));
    }

    /// <summary>A shared horizontal scrollbar pans the time viewport and can reach later key-only content.</summary>
    [Fact]
    public void SharedTimeScrollbarReachesKeysPastClips()
    {
        using var harness = new FrameHarness(800, 196);
        var document = ManyTracks();
        var canvas = new TimelineCanvas { ShowHorizontalScrollbar = false };
        var range = new TimelineRange(TimelineTime.Zero, TimelineTime.FromSeconds(20));
        void Draw(Gui gui)
        {
            using var root = gui.Node().Expand().Direction(Axis.Vertical).Enter();
            canvas.Draw(gui, document, "timeline");
            canvas.DrawHorizontalScrollbar(gui, "shared", range);
        }
        harness.Frame(Draw);
        harness.Frame(Draw);
        Drag(harness, Draw, new(215, 192), new(795, 192), MouseButton.Left);
        Assert.Equal(14.08, canvas.Viewport.Start, 7);
    }

    static TimelineDocument ManyTracks() => new()
    {
        Tracks = [.. Enumerable.Range(0, 12).Select(static index => new TimelineTrack
        {
            Name = $"Track {index}",
            Clips = [new TimelineClip { Duration = TimelineTime.FromSeconds(3) }]
        })]
    };

    static void Drag(FrameHarness harness, Action<Gui> draw, Vector2 start, Vector2 end, MouseButton button)
    {
        harness.Input.MoveTo(start);
        harness.Input.PressButton(button);
        harness.Frame(draw);
        harness.Input.MoveTo((start + end) / 2);
        harness.Frame(draw);
        harness.Input.MoveTo(end);
        harness.Frame(draw);
        harness.Input.ReleaseButton(button);
        harness.Frame(draw);
    }
}
