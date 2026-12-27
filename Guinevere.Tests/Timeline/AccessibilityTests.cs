using Guinevere.Tests.Mocks;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks timeline descriptions and accessible bounds in transformed hosts.</summary>
public sealed class AccessibilityTests
{
    /// <summary>Visible clip metadata follows its drawn bounds and the configured time units.</summary>
    [Theory]
    [InlineData(1f, TimelineTimeFormat.Seconds, "1s")]
    [InlineData(2f, TimelineTimeFormat.Seconds, "1s")]
    [InlineData(1f, TimelineTimeFormat.Frames, "30f")]
    [InlineData(2f, TimelineTimeFormat.Frames, "30f")]
    [InlineData(1f, TimelineTimeFormat.Samples, "48000smp")]
    [InlineData(2f, TimelineTimeFormat.Samples, "48000smp")]
    [InlineData(1f, TimelineTimeFormat.Timecode, "00:00:01:00")]
    [InlineData(2f, TimelineTimeFormat.Timecode, "00:00:01:00")]
    [InlineData(1f, TimelineTimeFormat.DropFrameTimecode, "00:00:01;00")]
    [InlineData(2f, TimelineTimeFormat.DropFrameTimecode, "00:00:01;00")]
    public void AccessibleGeometryAndTimeMatchTheView(float density, TimelineTimeFormat format, string time)
    {
        using var harness = new FrameHarness(800, 600);
        var sink = new Sink();
        harness.Gui.Platform.Register<IAccessibilityTreeSink>(sink);
        var clip = new TimelineClip { Name = "Clip", Duration = TimelineTime.FromSeconds(3) };
        var document = new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] };
        var canvas = new TimelineCanvas
        {
            Playhead = 1,
            TimeFormat = format,
            FrameRate = format == TimelineTimeFormat.DropFrameTimecode ? new(30000, 1001) : new(30)
        };
        canvas.Selection.Add(clip.Id);
        void Draw(Gui gui)
        {
            using var host = gui.Node(350, 250).Enter();
            gui.SetTransform(Matrix3x2.CreateScale(density));
            canvas.Draw(gui, document, "timeline");
        }
        harness.Frame(Draw);
        harness.Frame(Draw);
        var parent = sink.Elements.Last(static element => element.Name == "Timeline");
        var item = sink.Elements.Last(static element => element.Name == "Clip");
        Assert.Equal("Playhead " + time, parent.Description);
        Assert.Equal(350 * density, parent.Bounds.W, 4);
        Assert.Equal(200 * density, item.Bounds.X, 4);
        Assert.Equal(41 * density, item.Bounds.Y, 4);
        Assert.Equal(150 * density, item.Bounds.W, 4);
        Assert.Equal(30 * density, item.Bounds.H, 4);
        Assert.Equal(ControlVisualState.Selected, item.State);
        harness.Click(Draw, new Vector2(300, 10) * density);
        Assert.Contains("Playhead " + time, sink.Announcements);
    }

    sealed class Sink : IAccessibilityTreeSink
    {
        /// <summary>Gets the metadata published by the view.</summary>
        public List<AccessibilityElement> Elements { get; } = [];
        /// <summary>Gets completed time announcements.</summary>
        public List<string> Announcements { get; } = [];
        /// <summary>Records a visible accessible element.</summary>
        public void PublishElement(AccessibilityElement element) => Elements.Add(element);
        /// <summary>Records a completed operation announcement.</summary>
        public void Announce(string scopeId, string message, string? elementId = null) => Announcements.Add(message);
    }
}
