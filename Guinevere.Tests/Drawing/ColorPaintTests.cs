using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Drawing;

/// <summary>The checkerboard that shows through translucent colors.</summary>
public class ColorPaintTests
{
    static readonly Color Red = Color.FromArgb(255, 255, 0, 0);
    static readonly Color Blue = Color.FromArgb(255, 0, 0, 255);

    static SKColor Pixel(SKBitmap bitmap, int x, int y) => bitmap.GetPixel(x, y);

    [Fact]
    public void CheckerAlternatesTheTwoColorsPerCell()
    {
        using var harness = new FrameHarness(40, 40);

        harness.Frame(static gui => ColorPaint.FillChecker(gui, new Rect(0, 0, 8, 8), Red, Blue, cell: 4f));

        using var image = harness.Snapshot();
        using var bitmap = SKBitmap.FromImage(image);
        Assert.Equal(new SKColor(0, 0, 255), Pixel(bitmap, 1, 1));
        Assert.Equal(new SKColor(255, 0, 0), Pixel(bitmap, 6, 1));
        Assert.Equal(new SKColor(255, 0, 0), Pixel(bitmap, 1, 6));
        Assert.Equal(new SKColor(0, 0, 255), Pixel(bitmap, 6, 6));
    }

    [Fact]
    public void CheckerDrawsNothingForAnEmptyRectOrTheBuildPass()
    {
        using var harness = new FrameHarness(40, 40);

        harness.Frame(static gui =>
        {
            ColorPaint.FillChecker(gui, new Rect(0, 0, 0, 8), Red, Blue);
            ColorPaint.FillChecker(gui, new Rect(0, 0, 8, 0), Red, Blue);
        });

        using var image = harness.Snapshot();
        using var bitmap = SKBitmap.FromImage(image);
        Assert.NotEqual(new SKColor(255, 0, 0), Pixel(bitmap, 1, 1));
        Assert.NotEqual(new SKColor(0, 0, 255), Pixel(bitmap, 1, 1));
    }

    [Fact]
    public void TheHueWheelFillsItsCircleAndIgnoresAnEmptyOne()
    {
        using var harness = new FrameHarness(40, 40);

        harness.Frame(static gui =>
        {
            ColorPaint.FillHueWheel(gui, new Vector2(20, 20), 0f);
            ColorPaint.FillHueWheel(gui, new Vector2(20, 20), 10f);
        });

        using var image = harness.Snapshot();
        using var bitmap = SKBitmap.FromImage(image);
        var rim = Pixel(bitmap, 28, 20);
        Assert.True(rim.Red > 240 && rim.Blue < 5, rim.ToString());
        Assert.Equal(0, Pixel(bitmap, 2, 2).Alpha);
    }

    [Fact]
    public void TheStyledOverloadReadsTheCheckerPartAndDrawsInTheRenderPassOnly()
    {
        using var harness = new FrameHarness(40, 40);

        harness.Frame(static gui => ColorPaint.FillChecker(gui, new Rect(0, 0, 8, 8)));

        using var image = harness.Snapshot();
        using var bitmap = SKBitmap.FromImage(image);
        Assert.NotEqual(default, Pixel(bitmap, 1, 1));
    }
}
