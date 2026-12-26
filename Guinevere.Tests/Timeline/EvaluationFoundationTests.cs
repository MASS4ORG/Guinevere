using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;
/// <summary>Tests evaluation foundation behavior.</summary>

public class EvaluationFoundationTests
{
    /// <summary>Verifies that markers Have Directional Boundaries.</summary>
    [Fact]
    public void MarkersHaveDirectionalBoundaries()
    {
        var first = new TimelineMarker { Time = new TimelineTime(1, 1) };
        var second = new TimelineMarker { Time = new TimelineTime(2, 1) };
        var document = new TimelineDocument { Markers = [first, second] };
        Assert.Equal(second, Assert.Single(TimelineEvaluator.TraverseMarkers(document, first.Time, second.Time)));
        Assert.Equal(first, Assert.Single(TimelineEvaluator.TraverseMarkers(document, second.Time, first.Time)));
        Assert.Empty(TimelineEvaluator.TraverseMarkers(document, first.Time, first.Time));
    }
    /// <summary>Verifies that hermite Uses Tangents And Discrete Switches At Key.</summary>

    [Fact]
    public void HermiteUsesTangentsAndDiscreteSwitchesAtKey()
    {
        var end = new TimelineTime(1, 1);
        var curve = new TimelineCurve<double>([new(TimelineTime.Zero, 0, 0, 2, TimelineInterpolation.CubicHermite),
            new(end, 1, 0, 0)], TimelineSemantics.Scalar);
        Assert.Equal(0.75, curve.Evaluate(new TimelineTime(1, 2)), 8);
        var state = new TimelineCurve<bool>([new(TimelineTime.Zero, false, false, false), new(end, true, false,
            false)], TimelineSemantics.Discrete<bool>());
        Assert.False(state.Evaluate(new TimelineTime(1, 2)));
        Assert.True(state.Evaluate(end));
        Assert.Equal(7.5, TimelineBlend.Scalar([(0, 1), (10, 3)]), 8);
    }
}
