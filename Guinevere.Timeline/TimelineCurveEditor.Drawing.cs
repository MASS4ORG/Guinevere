using System.Numerics;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Provides timeline curve editor drawing behavior.</summary>
public sealed partial class TimelineCurveEditor
{
    // A child node, so the grid and curves paint over the lane rows and under the keys.
    void DrawBackdrop(Gui gui, LayoutNode canvas)
    {
        using var layer = gui.Node(PlotWidth, _size.Y).Absolute(0, 0).HitTestVisible(false).Enter();
        if (!DopeSheet) { DrawValueAxis(gui, canvas); }
        if (gui.Pass != Pass.Pass2Render) { return; }
        DrawFrameGrid(gui, canvas);
        if (!DopeSheet) { DrawCurves(gui, canvas); }
    }

    // Same steps and pixel alignment as the canvas grid.
    void DrawFrameGrid(Gui gui, LayoutNode canvas)
    {
        var rate = Viewport.FrameRate;
        if (!Viewport.ShowFrameGrid || rate.Numerator <= 0 || rate.Denominator <= 0) { return; }
        var scale = Viewport.PixelsPerSecond;
        var labelWidth = TimelineCanvas.RulerLabelWidth(TimeFormat, Viewport.Start,
            Viewport.ToTime(_size.X - HeaderWidth), rate, SampleRate);
        var major = TimelineCanvas.RulerStep(labelWidth / scale, Viewport.SnapToFrames ? rate : null);
        var frame = (double)rate.Denominator / rate.Numerator;
        DrawTimeGrid(gui, canvas, frame * scale >= 6 ? frame : TimelineCanvas.MinorStep(major, scale),
            gui.ResolvePart("timeline-grid"));
        DrawTimeGrid(gui, canvas, major.Seconds, gui.ResolvePart("timeline-grid", modifiers: ["major"]));
    }

    void DrawTimeGrid(Gui gui, LayoutNode canvas, double step, ResolvedStyle style)
    {
        var color = style.GetColor("stroke") ?? Color.Transparent;
        var width = style.GetLength("stroke-width") ?? 1;
        foreach (var (_, x) in TimelineCanvas.Positions(step, Viewport.Start, Viewport.PixelsPerSecond, PlotWidth))
        {
            var crisp = MathF.Floor(canvas.Rect.X + x) + 0.5f;
            gui.DrawLine(new Vector2(crisp, canvas.Rect.Y), new Vector2(crisp, canvas.Rect.Y + _size.Y), color, width);
        }
    }

    void DrawValueAxis(Gui gui, LayoutNode canvas)
    {
        var scale = Math.Max(0.000001, PixelsPerValue);
        var minimum = 28 / scale;
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(minimum)));
        var ratio = minimum / magnitude;
        var step = magnitude * (ratio <= 1 ? 1 : ratio <= 2 ? 2 : ratio <= 5 ? 5 : 10);
        var first = Math.Ceiling((ValueCenter - _size.Y / 2 / scale) / step);
        var label = gui.ResolvePart("timeline-axis-label");
        for (var i = 0; i < 200; i++)
        {
            var value = (first + i) * step;
            var y = KeyY(value);
            if (!(y >= 0)) { return; }
            var zero = Math.Abs(value) < step / 2;
            using var key = gui.ItemKey(i);
            using var node = gui.Node(60, 14).Absolute(4, y - 14).HitTestVisible(false).Enter();
            // A label that the top edge would cut is left out.
            if (y >= 14)
            {
                gui.DrawText(FormatValue(zero ? 0 : value), label.GetLength("font-size") ?? 10,
                    label.GetColor("color")).HitTestVisible(false);
            }
            if (gui.Pass != Pass.Pass2Render) { continue; }
            var style = gui.ResolvePart("timeline-grid", modifiers: zero ? ["major"] : []);
            var crisp = MathF.Floor(canvas.Rect.Y + y) + 0.5f;
            gui.DrawLine(new Vector2(canvas.Rect.X + HeaderWidth, crisp),
                new Vector2(canvas.Rect.X + HeaderWidth + PlotWidth, crisp),
                style.GetColor("stroke") ?? Color.Transparent, style.GetLength("stroke-width") ?? 1);
        }
    }

    void DrawOverlay(Gui gui, LayoutNode canvas)
    {
        using var overlay = gui.Node(_size.X, _size.Y).Absolute(0, 0).HitTestVisible(false).Enter();
        DrawDragReadout(gui);
        if (gui.Pass != Pass.Pass2Render) { return; }
        DrawPlayhead(gui, canvas);
        DrawMarquee(gui, canvas);
    }

    void DrawPlayhead(Gui gui, LayoutNode canvas)
    {
        if (PlayheadTime is not { } time) { return; }
        var x = (float)Viewport.ToPixel(time.TotalSeconds);
        if (x < 0 || x > PlotWidth) { return; }
        var style = gui.ResolvePart("timeline-playhead");
        var top = canvas.Rect.Position + new Vector2(HeaderWidth + x, 0);
        gui.DrawLine(top, top + new Vector2(0, _size.Y), style.GetColor("stroke") ?? Color.Transparent,
            style.GetLength("stroke-width") ?? 1);
    }

    void DrawCurves(Gui gui, LayoutNode canvas)
    {
        var end = Viewport.ToTime(PlotWidth);
        var channels = PreviewChannels;
        for (var index = 0; index < channels.Length; index++)
        {
            var channel = channels[index];
            if (IsHidden(channel)) { continue; }
            var (color, width) = CurveStroke(gui, channel, index);
            var keys = channel.Curve.Keys;
            var low = 0;
            var high = keys.Length;
            while (low < high)
            {
                var mid = low + (high - low) / 2;
                if (keys[mid].Time.TotalSeconds < Viewport.Start)
                {
                    low = mid + 1;
                }
                else
                {
                    high = mid;
                }
            }
            for (var i = Math.Max(0, low - 1); i + 1 < keys.Length && keys[i].Time.TotalSeconds < end; i++)
            {
                var a = Math.Max(Viewport.Start, keys[i].Time.TotalSeconds);
                var b = Math.Min(end, keys[i + 1].Time.TotalSeconds);
                if (b <= a)
                {
                    continue;
                }

                if (keys[i].Interpolation == TimelineInterpolation.Step)
                {
                    DrawSegment(gui, canvas, a, keys[i].Value, b, keys[i].Value, color, width);
                    if (keys[i + 1].Time.TotalSeconds <= end)
                    {
                        DrawSegment(gui, canvas, b, keys[i].Value, b, keys[i + 1].Value, color, width);
                    }
                }
                else
                {
                    var va = channel.Curve.Evaluate(TimelineTime.FromSeconds(a));
                    var vb = channel.Curve.Evaluate(TimelineTime.FromSeconds(b));
                    Sample(gui, canvas, channel.Curve, a, va, b, vb, color, width, 0);
                }
            }
        }
    }

    void Sample(Gui gui, LayoutNode canvas, TimelineCurve<double> curve, double a, double va, double b, double vb,
        Color color, float width, int depth)
    {
        var mid = (a + b) / 2;
        var value = curve.Evaluate(TimelineTime.FromSeconds(mid));
        if (depth < 8 && ((b - a) * Viewport.PixelsPerSecond > 16 ||
            Math.Abs(value - (va + vb) / 2) * PixelsPerValue > 0.75))
        {
            Sample(gui, canvas, curve, a, va, mid, value, color, width, depth + 1);
            Sample(gui, canvas, curve, mid, value, b, vb, color, width, depth + 1);
        }
        else
        {
            DrawSegment(gui, canvas, a, va, b, vb, color, width);
        }
    }

    void DrawSegment(Gui gui, LayoutNode canvas, double a, double va, double b, double vb, Color color, float width)
    {
        var p = canvas.Rect.Position;
        gui.DrawLine(p + new Vector2((float)(HeaderWidth + Viewport.ToPixel(a)), KeyY(va)),
            p + new Vector2((float)(HeaderWidth + Viewport.ToPixel(b)), KeyY(vb)), color, width);
    }
}
