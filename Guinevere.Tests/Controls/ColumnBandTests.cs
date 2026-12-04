namespace Guinevere.Tests.Controls;

/// <summary>Covers column width resolution, pin groups, the visible window, hit testing and screen bounds.</summary>
public class ColumnBandTests
{
    const float Viewport = 300f;

    [Fact]
    public void FixedColumnsKeepTheirWidthWithinTheirLimits()
    {
        var band = Resolve(800f, Fixed(120f), Fixed(10f, min: 40f), Fixed(900f, max: 300f));

        Assert.Equal([120f, 40f, 300f], band.Widths);
        Assert.Equal([0f, 120f, 160f, 460f], band.Offsets);
        Assert.Equal(460f, band.Total);
    }

    [Fact]
    public void AMaximumBelowTheMinimumMeansTheMinimum()
    {
        var band = Resolve(800f, Fixed(10f, min: 50f, max: 20f));

        Assert.Equal([50f], band.Widths);
    }

    [Fact]
    public void StarColumnsShareTheFreeWidthByWeight()
    {
        var band = Resolve(700f, Fixed(100f), Star(1f), Star(2f));

        Assert.Equal([100f, 200f, 400f], band.Widths);
    }

    [Fact]
    public void AutoColumnsTakeTheirMeasuredWidthWithinTheirLimits()
    {
        var band = new ColumnBand();

        band.Resolve([Auto(), Auto(max: 90f), Star(1f)], 500f, [70f, 200f, 0f]);

        Assert.Equal([70f, 90f, 340f], band.Widths);
    }

    [Fact]
    public void AStarColumnBelowItsMinimumIsPinnedThereAndTheRestShareWhatRemains()
    {
        var band = Resolve(400f, Star(1f, min: 250f), Star(1f), Star(1f));

        Assert.Equal([250f, 75f, 75f], band.Widths);
    }

    [Fact]
    public void AStarColumnAboveItsMaximumIsPinnedThereAndTheRestShareWhatRemains()
    {
        var band = Resolve(600f, Star(1f, max: 100f), Star(1f), Star(1f));

        Assert.Equal([100f, 250f, 250f], band.Widths);
    }

    [Fact]
    public void WithNothingLeftStarColumnsTakeTheirMinimum()
    {
        var band = Resolve(100f, Fixed(90f), Star(1f, min: 60f), Star(3f, min: 80f));

        Assert.Equal([90f, 60f, 80f], band.Widths);
        Assert.Equal(230f, band.Total);
    }

    [Fact]
    public void AnEmptyBandHasNoWidthAndNoHit()
    {
        var band = Resolve(100f);

        Assert.Equal(0, band.Count);
        Assert.Equal(0f, band.Total);
        Assert.Equal(-1, band.IndexAt(10f, 0f, 100f));
    }

    [Fact]
    public void PinGroupsAreLeftOnlyRightOnlyBothOrNone()
    {
        var none = Resolve(300f, Fixed(100f), Fixed(100f));
        Assert.Equal((0, 2), (none.LeftCount, none.RightStart));

        var left = Resolve(300f, Fixed(50f, TablePin.Left), Fixed(100f), Fixed(100f));
        Assert.Equal((1, 3), (left.LeftCount, left.RightStart));
        Assert.Equal(50f, left.LeftWidth);
        Assert.Equal(0f, left.RightWidth);

        var right = Resolve(300f, Fixed(100f), Fixed(100f), Fixed(40f, TablePin.Right));
        Assert.Equal((0, 2), (right.LeftCount, right.RightStart));
        Assert.Equal(0f, right.LeftWidth);
        Assert.Equal(40f, right.RightWidth);

        var both = Pinned();
        Assert.Equal((1, 6), (both.LeftCount, both.RightStart));
        Assert.Equal(100f, both.LeftWidth);
        Assert.Equal(100f, both.RightWidth);
    }

    [Fact]
    public void TheWindowCoversTheColumnsTheViewportTouches()
    {
        var band = Resolve(1000f, Many(10));

        Assert.Equal((0, 3), band.Window(0f, 250f, 0));
        Assert.Equal((2, 5), band.Window(250f, 200f, 0));
        Assert.Equal((1, 6), band.Window(250f, 200f, 1));
        Assert.Equal((9, 10), band.Window(10_000f, 100f, 0));
    }

    [Fact]
    public void TheWindowCoversOnlyTheScrollingColumnsBetweenThePinnedGroups()
    {
        var band = Pinned();

        Assert.Equal((1, 2), band.Window(0f, Viewport, 0));
        Assert.Equal((3, 5), band.Window(250f, Viewport, 0));
        Assert.Equal((1, 3), band.Window(0f, Viewport, 1));
    }

    [Fact]
    public void LeftPinnedColumnsAreHitAtTheirOffsets()
    {
        var band = Resolve(Viewport, Fixed(30f, TablePin.Left), Fixed(20f, TablePin.Left), Fixed(100f), Fixed(100f));

        Assert.Equal(0, band.IndexAt(0f, 75f, Viewport));
        Assert.Equal(0, band.IndexAt(29.9f, 75f, Viewport));
        Assert.Equal(1, band.IndexAt(30f, 75f, Viewport));
        Assert.Equal(1, band.IndexAt(49.9f, 75f, Viewport));
    }

    [Fact]
    public void ScrollingColumnsAreHitAtTheirOffsetMinusTheScroll()
    {
        var band = Pinned();

        Assert.Equal(1, band.IndexAt(100f, 0f, Viewport));
        Assert.Equal(1, band.IndexAt(199f, 0f, Viewport));
        Assert.Equal(2, band.IndexAt(150f, 100f, Viewport));
        Assert.Equal(4, band.IndexAt(150f, 250f, Viewport));
    }

    [Fact]
    public void RightPinnedColumnsSitFlushAtTheRightEdge()
    {
        var band = Resolve(Viewport, Fixed(100f), Fixed(100f), Fixed(30f, TablePin.Right), Fixed(20f, TablePin.Right));

        Assert.Equal(2, band.IndexAt(250f, 40f, Viewport));
        Assert.Equal(2, band.IndexAt(279.9f, 40f, Viewport));
        Assert.Equal(3, band.IndexAt(280f, 40f, Viewport));
        Assert.Equal(3, band.IndexAt(299.9f, 40f, Viewport));
    }

    [Fact]
    public void PositionsOutsideAnyColumnHitNothing()
    {
        var band = Pinned();

        Assert.Equal(-1, band.IndexAt(-1f, 0f, Viewport));
        Assert.Equal(-1, band.IndexAt(Viewport, 0f, Viewport));
        Assert.Equal(-1, band.IndexAt(Viewport + 50f, 0f, Viewport));

        // Scrolled past the end of the scrolling columns the gap between the pinned groups is empty.
        var pinnedBand = Resolve(Viewport, Fixed(50f, TablePin.Left), Fixed(40f), Fixed(50f, TablePin.Right));
        Assert.Equal(-1, pinnedBand.IndexAt(120f, 0f, Viewport));
    }

    [Fact]
    public void BoundsFollowTheSamePlacementRulesForEachGroup()
    {
        var band = Pinned();

        Assert.Equal((0f, 100f), band.Bounds(0, 125f, Viewport));
        Assert.Equal((100f - 125f, 100f), band.Bounds(1, 125f, Viewport));
        Assert.Equal((300f - 125f, 100f), band.Bounds(3, 125f, Viewport));
        Assert.Equal((200f, 100f), band.Bounds(6, 125f, Viewport));
    }

    [Fact]
    public void ResolvingTheSameCountAgainReusesTheArraysAndADifferentCountReallocates()
    {
        var band = Resolve(500f, Fixed(100f), Star(1f));
        var widths = band.Widths;
        var offsets = band.Offsets;

        band.Resolve([Fixed(60f), Star(1f)], 400f, []);

        Assert.Same(widths, band.Widths);
        Assert.Same(offsets, band.Offsets);
        Assert.Equal([60f, 340f], band.Widths);
        Assert.Equal([0f, 60f, 400f], band.Offsets);

        band.Resolve([Fixed(60f), Star(1f), Fixed(10f)], 400f, []);

        Assert.NotSame(widths, band.Widths);
        Assert.Equal(3, band.Widths.Length);
        Assert.Equal(4, band.Offsets.Length);
    }

    [Fact]
    public void ReResolvingRecomputesThePinGroups()
    {
        var band = Resolve(Viewport, Fixed(50f, TablePin.Left), Fixed(50f));

        band.Resolve([Fixed(50f), Fixed(50f, TablePin.Right)], Viewport, []);

        Assert.Equal((0, 1), (band.LeftCount, band.RightStart));
    }

    static ColumnBand Pinned() =>
        Resolve(Viewport, [Fixed(100f, TablePin.Left), .. Many(5), Fixed(100f, TablePin.Right)]);

    static ColumnSpec[] Many(int count) => [.. Enumerable.Range(0, count).Select(static _ => Fixed(100f))];

    static ColumnSpec Fixed(float width, TablePin pin = TablePin.None, float min = 0f, float max = float.MaxValue) =>
        new(TableLength.Pixels(width), min, max, pin);

    static ColumnSpec Star(float weight, float min = 0f, float max = float.MaxValue) =>
        new(TableLength.Star(weight), min, max, TablePin.None);

    static ColumnSpec Auto(float min = 0f, float max = float.MaxValue) =>
        new(TableLength.Auto, min, max, TablePin.None);

    static ColumnBand Resolve(float viewport, params ColumnSpec[] specs)
    {
        var band = new ColumnBand();
        band.Resolve(specs, viewport, []);
        return band;
    }
}
