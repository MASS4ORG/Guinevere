using System.Collections.Immutable;
using Guinevere.Tests.Mocks;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;
/// <summary>Tests canvas behavior.</summary>

public sealed class CanvasTests
{
    /// <summary>Verifies that builds Only Visible Clips In Both Passes.</summary>
    [Fact]
    public void BuildsOnlyVisibleClipsInBothPasses()
    {
        using var harness = new FrameHarness();
        var canvas = new TimelineCanvas();
        var clips = Enumerable.Range(0, 1000).Select(i => new TimelineClip
        {
            Name = $"Clip {i}",
            Start = TimelineTime.FromSeconds(i * 2),
            Duration = TimelineTime.FromSeconds(1)
        }).ToImmutableArray();
        var document = new TimelineDocument { Tracks = [new TimelineTrack { Clips = clips }] };
        var build = new List<Guid>();
        var render = new List<Guid>();
        canvas.DrawMedia = (gui, clip, _, _) => (gui.Pass == Pass.Pass1Build ? build : render).Add(clip.Id);

        void Draw(Gui gui)
        {
            canvas.Draw(gui, document, id: "timeline");
        }

        harness.Frame(Draw);
        harness.Frame(Draw);
        Assert.InRange(canvas.VisibleClipCount, 1, 5);
        Assert.Equal(build, render);
    }
}
