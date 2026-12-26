using Guinevere.Tests.Mocks;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks strict frame placement independently of magnets and continuous timing.</summary>
public sealed class FixedFrameEditingTests
{
    /// <summary>Frame conversion retains rational precision even beyond the integer precision of a double.</summary>
    [Fact]
    public void LargeExactFrameSurvivesQuantization()
    {
        var rate = new TimelineFrameRate(30000, 1001);
        var viewport = new TimelineViewport { FrameRate = rate, SnapToFrames = true };
        var frame = rate.AtFrame(9_007_199_254_740_993);
        Assert.Equal(frame, viewport.Quantize(frame));
        Assert.Equal(rate.AtFrame(2), viewport.Quantize(new TimelineTime(1001, 12000)));
        Assert.Equal(rate.AtFrame(-2), viewport.Quantize(new TimelineTime(-1001, 12000)));
    }

    /// <summary>Alt can bypass magnets but fixed timing still places the new clip boundaries on frames.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AltDragHonorsTheSelectedTimingMode(bool fixedFrames)
    {
        using var harness = new FrameHarness(800, 300);
        var clip = new TimelineClip { Start = new(103, 100), Duration = new(63, 100) };
        var history = new TimelineHistory(new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] });
        var canvas = new TimelineCanvas { History = history, GridInterval = 0, FrameRate = new(24) };
        canvas.Viewport.SnapToFrames = fixedFrames;
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Input.PressKey(KeyboardKey.LeftAlt);
        harness.Input.MoveTo(new(283, 44));
        harness.Input.PressButton();
        harness.Frame(Draw);
        harness.Input.MoveTo(new(315, 44));
        harness.Frame(Draw);
        harness.Input.ReleaseButton();
        harness.Frame(Draw);
        harness.Input.ReleaseKey(KeyboardKey.LeftAlt);
        var placed = history.Document.Tracks[0].Clips[0];
        Assert.Equal(fixedFrames ? new(4, 3) : new(27, 20), placed.Start);
        Assert.Equal(fixedFrames ? new(5, 8) : clip.Duration, placed.Duration);
        Assert.True(history.Undo());
        Assert.Equal(clip, history.Document.Tracks[0].Clips[0]);
    }

    /// <summary>Pasting a group snaps every new clip while preserving the original immutable source clips.</summary>
    [Fact]
    public void FixedPasteSnapsEveryNewClip()
    {
        var clip = new TimelineClip { Start = new(101, 100), Duration = new(51, 100) };
        var other = new TimelineClip { Start = new(171, 100), Duration = new(59, 100) };
        var history = new TimelineHistory(new TimelineDocument
        {
            Tracks = [new TimelineTrack { Clips = [clip, other] }]
        });
        var canvas = new TimelineCanvas { History = history, PlayheadTime = new(301, 100), FrameRate = new(24) };
        canvas.Viewport.SnapToFrames = true;
        canvas.Selection.UnionWith([clip.Id, other.Id]);
        Assert.True(canvas.CopySelection());
        Assert.True(canvas.PasteSelection());
        var placed = history.Document.Tracks[0].Clips;
        Assert.Equal(clip, placed[0]);
        Assert.Equal(other, placed[1]);
        Assert.Equal(new(3, 1), placed[2].Start);
        Assert.Equal(new(89, 24), placed[3].Start);
        Assert.All(placed.Skip(2), item =>
        {
            Assert.Equal(item.Start, canvas.Viewport.Quantize(item.Start));
            Assert.Equal(item.Range.End, canvas.Viewport.Quantize(item.Range.End));
        });
    }
}
