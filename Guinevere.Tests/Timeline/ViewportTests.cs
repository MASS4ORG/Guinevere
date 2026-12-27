using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;
/// <summary>Tests viewport behavior.</summary>

public sealed class ViewportTests
{
    /// <summary>Exact snap candidates retain fractional frame and sample coordinates.</summary>
    [Fact]
    public void SnapPreservesRationalTarget()
    {
        var frame = new TimelineFrameRate(30000, 1001).AtFrame(17);
        Assert.Equal(frame, TimelineSnap.Nearest(frame + new TimelineTime(1, 10000), [frame], 100, 1));
        var third = new TimelineTime(1, 3);
        Assert.Equal(third, TimelineSnap.Nearest(TimelineTime.FromSeconds(0.334), [third], 100, 1));
        Assert.Equal(TimelineTime.Zero, TimelineSnap.Nearest(TimelineTime.Zero, [third], 100, 1));
    }
    /// <summary>Verifies that zoom Keeps Anchor Time At Large Origin.</summary>

    [Fact]
    public void ZoomKeepsAnchorTimeAtLargeOrigin()
    {
        var view = new TimelineViewport();
        view.SetView(1_000_000_000, 100);
        var time = view.ToTime(150);
        view.ZoomAt(150, 2);
        Assert.Equal(time, view.ToTime(150), 6);
        Assert.Equal(200, view.PixelsPerSecond);
    }
    /// <summary>Verifies that fit And Pan Use Logical Pixels.</summary>

    [Fact]
    public void FitAndPanUseLogicalPixels()
    {
        var view = new TimelineViewport();
        view.Fit(10, 20, 500);
        view.Pan(50);
        Assert.Equal(9, view.Start, 8);
        Assert.Equal(50, view.PixelsPerSecond, 8);
    }
    /// <summary>Frame quantization and the zero-time boundary remain shared viewport settings.</summary>
    [Fact]
    public void FrameQuantizationAndMinimumTimeAreConfigurable()
    {
        var view = new TimelineViewport { FrameRate = new TimelineFrameRate(30000, 1001), SnapToFrames = true };
        view.SetView(-2, 100);
        Assert.Equal(0, view.Start);
        var exact = view.Quantize(TimelineTime.FromSeconds(1.01));
        Assert.Equal(view.FrameRate.AtFrame(30), exact);
        view.AllowNegativeTime = true;
        view.SetView(-2, 100);
        Assert.Equal(-2, view.Start);
        view.SnapToFrames = false;
        Assert.Equal(TimelineTime.FromSeconds(1.01), view.Quantize(TimelineTime.FromSeconds(1.01)));
    }
    /// <summary>Verifies that snap Includes Either Tolerance Boundary.</summary>

    [Theory]
    [InlineData(1.5)]
    [InlineData(0.5)]
    public void SnapIncludesEitherToleranceBoundary(double candidate)
    {
        Assert.Equal(candidate, TimelineSnap.Nearest(1, [candidate], 10, 5), 8);
        Assert.Equal(1, TimelineSnap.Nearest(1, [candidate], 10, 5, true), 8);
    }
    /// <summary>Verifies that snap Resolves Ties Toward Earlier Candidate.</summary>

    [Fact]
    public void SnapResolvesTiesTowardEarlierCandidate() => Assert.Equal(0.5, TimelineSnap.Nearest(1, [1.5, 0.5], 10,
        5), 8);
}
