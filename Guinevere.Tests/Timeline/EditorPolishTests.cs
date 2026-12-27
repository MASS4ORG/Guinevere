using Guinevere.Tests.Mocks;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks clip limits, navigation bounds, frame conform and track toggles.</summary>
public sealed class EditorPolishTests
{
    // With the default view a time t sits at x = 200 + 100 t, and row r is centred at y = 56 + 32 r.

    /// <summary>The nearest free delta skips merged intervals, keeps flush fits and honours the minimum.</summary>
    [Theory]
    [InlineData(1.5, 1)]
    [InlineData(2.5, 3)]
    [InlineData(3, 3)]
    [InlineData(4.5, 5)]
    [InlineData(-9, -2)]
    public void NearestFreeDeltaLeavesForbiddenIntervals(double requested, double expected)
    {
        var delta = TimelineClipLimits.NearestFree(At(requested),
            [(At(1), At(3)), (At(3), At(4)), (At(3.5), At(5)), (At(-3), At(-2))], At(-2.5));
        Assert.Equal(At(expected), delta);
    }

    /// <summary>A moved clip stops flush at a neighbour and jumps over once the pointer passes it.</summary>
    [Theory]
    [InlineData(440, 2)]
    [InlineData(600, 4)]
    public void MoveStopsAtNeighbourAndJumpsOver(float release, double start)
    {
        var history = History(new TimelineTrack { Clips = [Clip(1), Clip(3)] });
        var canvas = Run(history, new(340, 56), new(release, 56));
        Assert.Equal(At(start), history.Document.Tracks[0].Clips[0].Start);
        Assert.Null(canvas.EditError);
    }

    /// <summary>A clip dropped onto an occupied row lands flush beside the clip already there.</summary>
    [Fact]
    public void CrossTrackMoveStopsAtNeighbour()
    {
        var history = History(new TimelineTrack { Clips = [Clip(1)] }, new TimelineTrack { Clips = [Clip(2)] });
        var canvas = Run(history, new(340, 56), new(420, 88));
        Assert.Empty(history.Document.Tracks[0].Clips);
        Assert.Equal(At(1), history.Document.Tracks[1].Clips[1].Start);
        Assert.Null(canvas.EditError);
    }

    /// <summary>A clip dropped onto a full row stays where it was instead of jumping to a distant gap.</summary>
    [Fact]
    public void CrossTrackMoveOntoAFullRowIsRejected()
    {
        var full = Clip(0) with { Duration = At(9) };
        var history = History(new TimelineTrack { Clips = [Clip(4)] }, new TimelineTrack { Clips = [full] });
        var before = history.Document;
        var canvas = Run(history, new(640, 56), new(640, 88));
        Assert.Same(before, history.Document);
        Assert.NotNull(canvas.EditError);
    }

    /// <summary>A trimmed end stops at the next clip.</summary>
    [Fact]
    public void TrimStopsAtNeighbour()
    {
        var history = History(new TimelineTrack { Clips = [Clip(1), Clip(3)] });
        var canvas = Run(history, new(399, 56), new(560, 56));
        Assert.Equal(At(2), history.Document.Tracks[0].Clips[0].Duration);
        Assert.Null(canvas.EditError);
    }

    /// <summary>Beside an off-grid neighbour a frame-snapped clip rounds away from the overlap.</summary>
    [Fact]
    public void FrameSnappedMoveStaysOnGridBesideAnOffGridNeighbour()
    {
        var neighbour = Clip(3) with { Start = new(301, 100) };
        var history = History(new TimelineTrack { Clips = [Clip(1), neighbour] });
        var canvas = Run(history, new(340, 56), new(480, 56), static item => item.Viewport.SnapToFrames = true);
        var moved = history.Document.Tracks[0].Clips[0];
        Assert.Equal(new TimelineTime(2, 1), moved.Start);
        Assert.False(moved.Range.Overlaps(neighbour.Range));
        Assert.Null(canvas.EditError);
    }

    /// <summary>The upper ruler band scrubs while the lower band selects markers.</summary>
    [Theory]
    [InlineData(10, false)]
    [InlineData(31, true)]
    public void RulerBandsSeparateScrubbingFromMarkers(float y, bool selects)
    {
        using var harness = new FrameHarness(800, 300);
        var marker = new TimelineMarker { Name = "Turn", Time = At(1) };
        var document = new TimelineDocument { Markers = [marker] };
        var canvas = new TimelineCanvas();
        void Draw(Gui gui) => canvas.Draw(gui, document, "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Click(Draw, new(300, y));
        Assert.Equal(selects ? marker.Id : null, canvas.SelectedMarker);
    }

    /// <summary>Fit leaves room to grab the last clip edge.</summary>
    [Fact]
    public void FitLeavesAMargin()
    {
        using var harness = new FrameHarness(800, 300);
        var clip = Clip(0) with { Duration = At(10) };
        var document = new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] };
        var canvas = new TimelineCanvas();
        void Draw(Gui gui) => canvas.Draw(gui, document, "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        canvas.Fit(document);
        Assert.Equal(58.4, canvas.Viewport.PixelsPerSecond, 6);
    }

    /// <summary>Fit selection frames the selected clips, or every clip when nothing is selected.</summary>
    [Fact]
    public void FitSelectionFramesTheSelectedClips()
    {
        using var harness = new FrameHarness(800, 300);
        var first = Clip(1);
        var last = Clip(5);
        var document = new TimelineDocument { Tracks = [new TimelineTrack { Clips = [first, last] }] };
        var canvas = new TimelineCanvas();
        void Draw(Gui gui) => canvas.Draw(gui, document, "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        canvas.FitSelection(document);
        Assert.Equal(1, canvas.Viewport.Start, 6);
        Assert.Equal(116.8, canvas.Viewport.PixelsPerSecond, 6);
        canvas.Selection.Add(last.Id);
        canvas.FitSelection(document);
        Assert.Equal(5, canvas.Viewport.Start, 6);
        Assert.Equal(584, canvas.Viewport.PixelsPerSecond, 6);
    }

    /// <summary>Ruler steps under a second divide the nominal frame rate evenly.</summary>
    [Theory]
    [InlineData(24, 1, new long[] { 1, 2, 3, 4, 6, 8, 12 })]
    [InlineData(30, 1, new long[] { 1, 2, 3, 5, 6, 10, 15 })]
    [InlineData(60, 1, new long[] { 1, 2, 3, 4, 5, 6, 10, 12, 15, 20, 30 })]
    [InlineData(30000, 1001, new long[] { 1, 2, 3, 5, 6, 10, 15 })]
    public void RulerStepsDivideTheFrameRate(int numerator, int denominator, long[] expected)
    {
        var rate = new TimelineFrameRate(numerator, denominator);
        var frame = (double)denominator / numerator;
        var nominal = (long)Math.Round(1 / frame);
        var steps = Enumerable.Range(1, (int)nominal - 1)
            .Select(count => TimelineCanvas.RulerStep(count * frame, rate))
            .Where(step => step.Frames < nominal).ToArray();
        Assert.Equal(expected, steps.Select(static step => step.Frames).Distinct());
        Assert.All(steps, step =>
        {
            var minor = TimelineCanvas.MinorStep(step, 1000) / frame;
            Assert.Equal(Math.Round(minor), minor, 6);
        });
    }

    /// <summary>Wheel navigation cannot push the content out of the view or zoom out without bound.</summary>
    [Fact]
    public void PointerNavigationKeepsTheProjectInView()
    {
        using var harness = new FrameHarness(800, 300);
        var document = new TimelineDocument { Tracks = [new TimelineTrack { Clips = [Clip(9)] }] };
        var canvas = new TimelineCanvas();
        void Draw(Gui gui) => canvas.Draw(gui, document, "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Input.MoveTo(new(300, 100));
        for (var i = 0; i < 4; i++)
        {
            harness.Input.Scroll(-30);
            harness.Frame(Draw);
        }
        Assert.Equal(15, canvas.Viewport.PixelsPerSecond, 6);
        harness.Input.PressKey(KeyboardKey.LeftShift);
        for (var i = 0; i < 9; i++)
        {
            harness.Input.Scroll(-30);
            harness.Frame(Draw);
        }
        Assert.Equal(10, canvas.Viewport.Start, 6);
    }

    /// <summary>Dragging the far grip of the time scrollbar zooms while the other end stays put.</summary>
    [Fact]
    public void ScrollbarGripZoomsAboutTheOppositeEnd()
    {
        using var harness = new FrameHarness(800, 196);
        var document = new TimelineDocument { Tracks = [new TimelineTrack { Clips = [Clip(1)] }] };
        var canvas = new TimelineCanvas();
        void Draw(Gui gui) => canvas.Draw(gui, document, "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        Drag(harness, Draw, new(796, 192), new(596, 192));
        Assert.Equal(0, canvas.Viewport.Start, 6);
        Assert.True(canvas.Viewport.PixelsPerSecond > 120);
    }

    /// <summary>Grid lines are drawn underneath clips.</summary>
    [Fact]
    public void GridStaysBelowClips()
    {
        using var harness = new FrameHarness(800, 196);
        var clip = Clip(0) with { Duration = At(3) };
        var document = new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] };
        var canvas = new TimelineCanvas();
        canvas.Viewport.ShowFrameGrid = true;
        void Draw(Gui gui) => canvas.Draw(gui, document, "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        using var image = harness.Snapshot();
        using var pixels = SKBitmap.FromImage(image);
        Assert.Equal(pixels.GetPixel(350, 47), pixels.GetPixel(400, 47));
    }

    /// <summary>Conforming snaps both edges, markers and regions in a single undo step.</summary>
    [Fact]
    public void ConformToFramesSnapsEverythingOnce()
    {
        var first = new TimelineClip { Start = new(1, 100), Duration = new(1, 1) };
        var second = new TimelineClip { Start = new(101, 100), Duration = new(1, 100) };
        var original = new TimelineDocument
        {
            Tracks = [new TimelineTrack { IsLocked = true, Clips = [first, second] }],
            Markers = [new TimelineMarker { Time = new(51, 100) }],
            Regions = [new TimelineRegion { Range = new(new(49, 100), new(1, 1)) }]
        };
        var history = new TimelineHistory(original);
        var canvas = new TimelineCanvas { History = history, FrameRate = new(10) };
        Assert.False(canvas.ConformToFrames());
        canvas.Viewport.SnapToFrames = true;
        Assert.True(canvas.ConformToFrames());
        var clips = history.Document.Tracks[0].Clips;
        Assert.Equal(TimelineTime.Zero, clips[0].Start);
        Assert.Equal(new TimelineTime(1, 1), clips[0].Range.End);
        Assert.Equal(new TimelineTime(1, 1), clips[1].Start);
        Assert.Equal(new TimelineTime(1, 10), clips[1].Duration);
        Assert.Equal(new TimelineTime(1, 2), history.Document.Markers[0].Time);
        Assert.Equal(new TimelineRange(new(1, 2), new(1, 1)), history.Document.Regions[0].Range);
        Assert.False(canvas.ConformToFrames());
        Assert.True(history.Undo());
        Assert.False(history.CanUndo);
        Assert.Same(original, history.Document);
    }

    /// <summary>Header toggles lock, unlock and mute a track through history without dragging it.</summary>
    [Fact]
    public void TrackTogglesEditFlagsThroughHistory()
    {
        using var harness = new FrameHarness(800, 300);
        var history = History(new TimelineTrack(), new TimelineTrack());
        var canvas = new TimelineCanvas { History = history };
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Click(Draw, new(187, 56));
        harness.Frame(Draw);
        Assert.True(history.Document.Tracks[0].IsLocked);
        harness.Click(Draw, new(187, 56));
        harness.Frame(Draw);
        Assert.False(history.Document.Tracks[0].IsLocked);
        Drag(harness, Draw, new(167, 56), new(60, 88));
        Assert.Equal(2, history.Document.Tracks.Length);
        harness.Click(Draw, new(167, 56));
        harness.Frame(Draw);
        Assert.True(history.Document.Tracks[0].IsMuted);
    }

    static TimelineTime At(double seconds) => TimelineTime.FromSeconds(seconds);

    static TimelineClip Clip(int start) => new() { Start = At(start), Duration = At(1) };

    static TimelineHistory History(params TimelineTrack[] tracks) =>
        new(new TimelineDocument { Tracks = [.. tracks] });

    static TimelineCanvas Run(TimelineHistory history, Vector2 from, Vector2 to,
        Action<TimelineCanvas>? configure = null)
    {
        using var harness = new FrameHarness(800, 300);
        var canvas = new TimelineCanvas { History = history, AllowClipOverlap = false, GridInterval = 0 };
        configure?.Invoke(canvas);
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        Drag(harness, Draw, from, to);
        return canvas;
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
