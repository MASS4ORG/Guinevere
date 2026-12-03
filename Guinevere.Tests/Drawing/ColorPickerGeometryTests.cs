namespace Guinevere.Tests.Drawing;

/// <summary>The pointer-to-color mapping of picker areas, wheels and strips.</summary>
public class ColorPickerGeometryTests
{
    static readonly Rect Area = new(10, 20, 200, 100);

    [Fact]
    public void SaturationValueRoundTripsThroughThePointer()
    {
        var value = new Hsva(120f, 0.25f, 0.75f);

        var point = ColorPickerGeometry.SaturationValuePoint(Area, value);
        var picked = ColorPickerGeometry.PickSaturationValue(Area, point, value with { S = 0f, V = 0f });

        Assert.Equal(60f, point.X, 3);
        Assert.Equal(45f, point.Y, 3);
        Assert.Equal(0.25f, picked.S, 3);
        Assert.Equal(0.75f, picked.V, 3);
        Assert.Equal(120f, picked.H, 3);
    }

    [Fact]
    public void SaturationValueClampsToTheAreaAndKeepsValuesForAnEmptyOne()
    {
        var value = new Hsva(10f, 0.5f, 0.5f);

        var outside = ColorPickerGeometry.PickSaturationValue(Area, new Vector2(-50, 500), value);
        var empty = ColorPickerGeometry.PickSaturationValue(new Rect(0, 0, 0, 0), new Vector2(5, 5), value);

        Assert.Equal(0f, outside.S, 3);
        Assert.Equal(0f, outside.V, 3);
        Assert.Equal(0.5f, empty.S, 3);
        Assert.Equal(0.5f, empty.V, 3);
    }

    [Fact]
    public void WheelDiscIsTheLargestCircleCenteredInTheArea()
    {
        var (center, radius) = ColorPickerGeometry.WheelDisc(Area);

        Assert.Equal(110f, center.X, 3);
        Assert.Equal(70f, center.Y, 3);
        Assert.Equal(50f, radius, 3);
        Assert.Equal(0f, ColorPickerGeometry.WheelDisc(new Rect(0, 0, -4, 10)).Radius, 3);
    }

    [Fact]
    public void WheelRoundTripsHueAndSaturation()
    {
        var value = new Hsva(90f, 0.5f, 0.8f);

        var point = ColorPickerGeometry.WheelPoint(Area, value);
        var picked = ColorPickerGeometry.PickWheel(Area, point, value with { H = 0f, S = 0f });

        Assert.Equal(110f, point.X, 2);
        Assert.Equal(95f, point.Y, 2);
        Assert.Equal(90f, picked.H, 2);
        Assert.Equal(0.5f, picked.S, 3);
        Assert.Equal(0.8f, picked.V, 3);
    }

    [Fact]
    public void WheelPickHandlesNegativeAnglesTheCenterAndTheRim()
    {
        var value = new Hsva(200f, 0.4f, 0.6f);
        var (center, radius) = ColorPickerGeometry.WheelDisc(Area);

        var up = ColorPickerGeometry.PickWheel(Area, center + new Vector2(0, -radius * 3), value);
        var middle = ColorPickerGeometry.PickWheel(Area, center, value);
        var degenerate = ColorPickerGeometry.PickWheel(new Rect(0, 0, 0, 0), new Vector2(3, 3), value);

        Assert.Equal(270f, up.H, 2);
        Assert.Equal(1f, up.S, 3);
        Assert.Equal(0f, middle.S, 3);
        Assert.Equal(200f, middle.H, 3);
        Assert.Equal(value, degenerate);
    }

    [Theory]
    [InlineData(false, 10, 20, 0f)]
    [InlineData(false, 110, 20, 0.5f)]
    [InlineData(false, 210, 20, 1f)]
    [InlineData(true, 10, 20, 1f)]
    [InlineData(true, 10, 70, 0.5f)]
    [InlineData(true, 10, 120, 0f)]
    public void StripFractionRunsLeftToRightOrBottomToTop(bool vertical, float x, float y, float expected)
    {
        Assert.Equal(expected, ColorPickerGeometry.StripFraction(Area, new Vector2(x, y), vertical), 3);
    }

    [Fact]
    public void StripFractionOfAnEmptyStripIsZero()
    {
        var empty = new Rect(0, 0, 0, 0);

        Assert.Equal(0f, ColorPickerGeometry.StripFraction(empty, new Vector2(4, 4), vertical: false), 3);
        Assert.Equal(0f, ColorPickerGeometry.StripFraction(empty, new Vector2(4, 4), vertical: true), 3);
    }

    [Theory]
    [InlineData(HsvChannel.Hue, 0.5f)]
    [InlineData(HsvChannel.Saturation, 0.25f)]
    [InlineData(HsvChannel.Value, 0.75f)]
    [InlineData(HsvChannel.Alpha, 0.4f)]
    public void ChannelFractionReadsEachChannelInUnitRange(HsvChannel channel, float expected)
    {
        var value = new Hsva(180f, 0.25f, 0.75f, 0.4f);

        Assert.Equal(expected, ColorPickerGeometry.ChannelFraction(value, channel), 3);
    }

    [Fact]
    public void WithChannelSetsOneChannelClampedAndKeepsTheRest()
    {
        var value = new Hsva(180f, 0.25f, 0.75f, 0.4f);

        Assert.Equal(90f, ColorPickerGeometry.WithChannel(value, HsvChannel.Hue, 0.25f).H, 3);
        Assert.Equal(359.9f, ColorPickerGeometry.WithChannel(value, HsvChannel.Hue, 5f).H, 3);
        Assert.Equal(0.6f, ColorPickerGeometry.WithChannel(value, HsvChannel.Saturation, 0.6f).S, 3);
        Assert.Equal(0f, ColorPickerGeometry.WithChannel(value, HsvChannel.Value, -1f).V, 3);
        var alpha = ColorPickerGeometry.WithChannel(value, HsvChannel.Alpha, 0.9f);
        Assert.Equal(0.9f, alpha.A, 3);
        Assert.Equal(180f, alpha.H, 3);
    }
}
