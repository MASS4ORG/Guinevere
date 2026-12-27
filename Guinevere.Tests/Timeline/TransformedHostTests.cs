using Guinevere.Tests.Mocks;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;
/// <summary>Tests transformed host behavior.</summary>

public sealed class TransformedHostTests
{
    /// <summary>Verifies that zoom Anchor And Captured Pan Use Host Logical Coordinates.</summary>
    [Theory]
    [InlineData(1f)]
    [InlineData(2f)]
    public void ZoomAnchorAndCapturedPanUseHostLogicalCoordinates(float density)
    {
        using var harness = new FrameHarness(800, 400);
        var canvas = new TimelineCanvas();
        canvas.Viewport.AllowNegativeTime = true;
        canvas.Viewport.SetView(2, 100);
        void Draw(Gui gui)
        {
            using var host = gui.Node(350, 250).Enter();
            gui.SetTransform(Matrix3x2.CreateScale(density));
            canvas.Draw(gui, new TimelineDocument(), id: "timeline");
        }

        harness.Frame(Draw);
        harness.Frame(Draw);
        var anchor = new Vector2(300, 10);
        var timeAtAnchor = canvas.Viewport.ToTime(anchor.X - 200);
        harness.Input.MoveTo(anchor * density);
        harness.Input.Scroll(1);
        harness.Frame(Draw);
        Assert.Equal(timeAtAnchor, canvas.Viewport.ToTime(anchor.X - 200), 7);
        Assert.Equal(115, canvas.Viewport.PixelsPerSecond, 6);

        var start = canvas.Viewport.Start;
        harness.Input.MoveTo(new Vector2(340, 112) * density);
        harness.Input.PressButton(MouseButton.Middle);
        harness.Frame(Draw);
        harness.Input.MoveTo(new Vector2(370, 112) * density);
        harness.Frame(Draw);
        Assert.Equal(start - 30 / canvas.Viewport.PixelsPerSecond, canvas.Viewport.Start, 6);
        harness.Input.MoveTo(new Vector2(740, 350) * density);
        harness.Frame(Draw);
        Assert.Equal(start - 400 / canvas.Viewport.PixelsPerSecond, canvas.Viewport.Start, 6);
        harness.Input.ReleaseButton(MouseButton.Middle);
        harness.Frame(Draw);
    }
    /// <summary>Verifies that clip Drag Keeps Rational Time And Header Does Not Select.</summary>

    [Theory]
    [InlineData(1f)]
    [InlineData(2f)]
    public void ClipDragKeepsRationalTimeAndHeaderDoesNotSelect(float density)
    {
        using var harness = new FrameHarness(800, 400);
        var clip = new TimelineClip
        {
            Start = new TimelineTime(1, 3),
            Duration = TimelineTime.FromSeconds(2),
            Name = "Move me"
        };
        var history = new TimelineHistory(new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] });
        var canvas = new TimelineCanvas { History = history, GridInterval = 0 };
        canvas.Viewport.SetView(0, 100);
        void Draw(Gui gui)
        {
            using var host = gui.Node(350, 250).Enter();
            gui.SetTransform(Matrix3x2.CreateScale(density));
            canvas.Draw(gui, history.Document, id: "timeline");
        }

        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Click(Draw, new Vector2(20, 56) * density);
        Assert.Empty(canvas.Selection);
        var start = new Vector2((float)(200 + clip.Start.TotalSeconds * 100 + 30), 44) * density;
        harness.Input.PressKey(KeyboardKey.LeftAlt);
        harness.Input.MoveTo(start);
        harness.Input.PressButton();
        harness.Frame(Draw);
        harness.Input.MoveTo(start + new Vector2(40, 0) * density);
        harness.Frame(Draw);
        harness.Input.ReleaseButton();
        harness.Frame(Draw);
        harness.Input.ReleaseKey(KeyboardKey.LeftAlt);
        Assert.InRange(history.Document.Tracks[0].Clips[0].Start.TotalSeconds,
            clip.Start.TotalSeconds + 0.4 - 1e-6, clip.Start.TotalSeconds + 0.4 + 1e-6);
    }
    /// <summary>Verifies that scrub Capture Continues Outside Transformed Host.</summary>

    [Theory]
    [InlineData(1f)]
    [InlineData(2f)]
    public void ScrubCaptureContinuesOutsideTransformedHost(float density)
    {
        using var harness = new FrameHarness(800, 400);
        var canvas = new TimelineCanvas();
        var scrubbed = new List<double>();
        canvas.ScrubRequested = scrubbed.Add;
        void Draw(Gui gui)
        {
            using var host = gui.Node(350, 250).Enter();
            gui.SetTransform(Matrix3x2.CreateScale(density));
            canvas.Draw(gui, new TimelineDocument(), id: "timeline");
        }

        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Input.MoveTo(new Vector2(300, 10) * density);
        harness.Input.PressButton();
        harness.Frame(Draw);
        harness.Input.MoveTo(new Vector2(440, 10) * density);
        harness.Frame(Draw);
        Assert.True(canvas.IsScrubbing);
        harness.Input.MoveTo(new Vector2(490, 10) * density);
        harness.Frame(Draw);
        harness.Input.ReleaseButton();
        harness.Frame(Draw);
        Assert.False(canvas.IsScrubbing);
        Assert.True(scrubbed.Count >= 2);
        Assert.InRange(scrubbed[^1], 2.899, 2.901);
    }
}
