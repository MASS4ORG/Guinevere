using System.Runtime.CompilerServices;
using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Controls;

/// <summary>
/// Covers the dual-thumb slider: a press grabs the nearest thumb, thumbs never cross, dragging continues off the
/// widget, steps snap, the keyboard moves the last-used thumb, and the fill spans the interval.
/// </summary>
public class RangeSliderTests
{
    sealed class Bounds(float low, float high)
    {
        public float Low = low;
        public float High = high;
    }

    static Action<Gui> Draw(Bounds bounds, float step = 0f, bool enabled = true, StrongBox<bool>? changed = null) =>
        g =>
        {
            var node = g.RangeSlider(ref bounds.Low, ref bounds.High, 0, 10, step: step, enabled: enabled,
                id: "range").Width(200).Height(40);
            if (changed is not null && g.Pass == Pass.Pass2Render && node.Changed)
            {
                changed.Value = true;
            }
        };

    static void Drag(FrameHarness harness, Action<Gui> draw, float from, float to)
    {
        harness.Input.MoveTo(new Vector2(from, 20));
        harness.Input.PressButton();
        harness.Frame(draw);
        harness.Input.MoveTo(new Vector2(to, 20));
        harness.Frame(draw);
        harness.Input.ReleaseButton();
        harness.Frame(draw);
    }

    /// <summary>A press nearer the low thumb moves it and leaves the high thumb alone.</summary>
    [Fact]
    public void PressNearTheLowThumbMovesTheLowThumb()
    {
        using var harness = new FrameHarness(200, 40);
        var bounds = new Bounds(2, 8);

        harness.Click(Draw(bounds), new Vector2(60, 20));

        Assert.Equal(3f, bounds.Low, 3);
        Assert.Equal(8f, bounds.High, 3);
    }

    /// <summary>A press nearer the high thumb moves it and leaves the low thumb alone.</summary>
    [Fact]
    public void PressNearTheHighThumbMovesTheHighThumb()
    {
        using var harness = new FrameHarness(200, 40);
        var bounds = new Bounds(2, 8);

        harness.Click(Draw(bounds), new Vector2(180, 20));

        Assert.Equal(2f, bounds.Low, 3);
        Assert.Equal(9f, bounds.High, 3);
    }

    /// <summary>Dragging the low thumb past the high one stops at it, even far outside the widget.</summary>
    [Fact]
    public void ThumbsNeverCross()
    {
        using var harness = new FrameHarness(400, 40);
        var bounds = new Bounds(2, 8);

        Drag(harness, Draw(bounds), 40, 390);

        Assert.Equal(8f, bounds.Low, 3);
        Assert.Equal(8f, bounds.High, 3);
    }

    /// <summary>A pair parked at the maximum can still be separated by pressing left of it.</summary>
    [Fact]
    public void CoincidentThumbsAtTheMaximumSeparate()
    {
        using var harness = new FrameHarness(200, 40);
        var bounds = new Bounds(10, 10);

        Drag(harness, Draw(bounds), 190, 100);

        Assert.Equal(5f, bounds.Low, 3);
        Assert.Equal(10f, bounds.High, 3);
    }

    /// <summary>Pointer edits snap to the step.</summary>
    [Fact]
    public void StepSnapsThePointerValue()
    {
        using var harness = new FrameHarness(200, 40);
        var bounds = new Bounds(0, 10);

        harness.Click(Draw(bounds, step: 2f), new Vector2(190, 20));

        Assert.Equal(10f, bounds.High, 3);
        harness.Click(Draw(bounds, step: 2f), new Vector2(65, 20));
        Assert.Equal(4f, bounds.Low, 3);
    }

    /// <summary>The arrows move the last-used thumb; Home and End move the low and high thumbs to the limits.</summary>
    [Fact]
    public void KeyboardMovesTheLastUsedThumb()
    {
        using var harness = new FrameHarness(200, 40);
        var bounds = new Bounds(2, 8);
        var draw = Draw(bounds);
        harness.Click(draw, new Vector2(180, 20));
        harness.Frame(draw);
        Assert.Equal(9f, bounds.High, 3);

        harness.Input.PressKey(KeyboardKey.Left);
        harness.Frame(draw);
        Assert.Equal(8f, bounds.High, 3);
        Assert.Equal(2f, bounds.Low, 3);

        harness.Input.PressKey(KeyboardKey.Home);
        harness.Frame(draw);
        Assert.Equal(0f, bounds.Low, 3);

        harness.Input.PressKey(KeyboardKey.Right);
        harness.Frame(draw);
        Assert.Equal(1f, bounds.Low, 3);

        harness.Input.PressKey(KeyboardKey.End);
        harness.Frame(draw);
        Assert.Equal(10f, bounds.High, 3);
    }

    /// <summary>Arrow keys stop at the other thumb.</summary>
    [Fact]
    public void ArrowsStopAtTheOtherThumb()
    {
        using var harness = new FrameHarness(200, 40);
        var bounds = new Bounds(7.5f, 8);
        var draw = Draw(bounds);
        harness.Click(draw, new Vector2(150, 20));
        harness.Frame(draw);

        harness.Input.PressKey(KeyboardKey.Right);
        harness.Frame(draw);

        Assert.Equal(8f, bounds.Low, 3);
        Assert.Equal(8f, bounds.High, 3);
    }

    /// <summary>A disabled slider ignores pointer and keyboard.</summary>
    [Fact]
    public void DisabledSliderIgnoresInput()
    {
        using var harness = new FrameHarness(200, 40);
        var bounds = new Bounds(2, 8);
        var draw = Draw(bounds, enabled: false);

        harness.Click(draw, new Vector2(100, 20));
        harness.Input.PressKey(KeyboardKey.End);
        harness.Frame(draw);

        Assert.Equal((2f, 8f), (bounds.Low, bounds.High));
    }

    /// <summary>Values outside the limits or out of order are repaired before drawing.</summary>
    [Fact]
    public void ValuesAreClampedAndOrdered()
    {
        using var harness = new FrameHarness(200, 40);
        var bounds = new Bounds(12, -3);

        harness.Frame(Draw(bounds));

        Assert.Equal((0f, 10f), (bounds.Low, bounds.High));
    }

    /// <summary>The node reports a change only on a frame a value moved.</summary>
    [Fact]
    public void ReportsChangedOnlyWhenAValueMoves()
    {
        using var harness = new FrameHarness(200, 40);
        var bounds = new Bounds(2, 8);
        var changed = new StrongBox<bool>(false);
        var draw = Draw(bounds, changed: changed);

        harness.Frame(draw);
        Assert.False(changed.Value);

        harness.Click(draw, new Vector2(100, 20));
        Assert.True(changed.Value);
    }

    /// <summary>The fill covers exactly the interval between the thumbs and the thumbs follow the values.</summary>
    [Fact]
    public void FillSpansTheIntervalBetweenThumbs()
    {
        using var harness = new FrameHarness(200, 40);
        harness.Gui.StyleSheets.Add(StyleSheet.Parse("""
            slider.range > track { height = 10; background-color = #0000ff; }
            slider.range > fill { background-color = #ff0000; border-radius = 0; }
            slider.range > thumb { width = 10; height = 10; border-radius = 0; background-color = #00ff00; }
            """));
        var bounds = new Bounds(2, 8);
        harness.Frame(g =>
        {
            g.DrawBackgroundRect(Color.White);
            Draw(bounds)(g);
        });
        using var image = harness.Snapshot();
        using var pixels = SKBitmap.FromImage(image);

        Assert.Equal(SKColors.Blue, pixels.GetPixel(20, 20));
        Assert.Equal(SKColors.Red, pixels.GetPixel(100, 20));
        Assert.Equal(SKColors.Blue, pixels.GetPixel(180, 20));
        Assert.Equal(new SKColor(0, 255, 0), pixels.GetPixel(40, 20));
        Assert.Equal(new SKColor(0, 255, 0), pixels.GetPixel(160, 20));
    }

    /// <summary>The focused thumb takes the <c>:focus</c> thumb rule; the other thumb does not.</summary>
    [Fact]
    public void OnlyTheLastUsedThumbShowsFocus()
    {
        using var harness = new FrameHarness(200, 40);
        harness.Gui.StyleSheets.Add(StyleSheet.Parse("""
            slider.range > thumb { width = 10; height = 10; border-radius = 0; background-color = #00ff00; }
            slider.range:focus > thumb:focus { background-color = #ffff00; }
            """));
        var bounds = new Bounds(2, 8);
        var draw = Draw(bounds);
        harness.Click(draw, new Vector2(180, 20));
        harness.Frame(draw);
        using var image = harness.Snapshot();
        using var pixels = SKBitmap.FromImage(image);

        Assert.Equal(new SKColor(0, 255, 0), pixels.GetPixel(40, 20));
        Assert.Equal(SKColors.Yellow, pixels.GetPixel(180, 20));
    }
}
