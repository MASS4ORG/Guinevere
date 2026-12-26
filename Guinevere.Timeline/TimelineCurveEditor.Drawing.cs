using System.Numerics;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Provides timeline curve editor drawing behavior.</summary>
public sealed partial class TimelineCurveEditor
{
    void DrawCurves(Gui gui, LayoutNode canvas)
    {
        var style = gui.ResolvePart("timeline-ruler");
        var color = style.GetColor("stroke") ?? Color.Transparent;
        var width = style.GetLength("stroke-width") ?? 1;
        var end = Viewport.ToTime(Math.Max(0, _size.X - HeaderWidth));
        foreach (var channel in History.Channels)
        {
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
        gui.DrawLine(p + new Vector2((float)(HeaderWidth + Viewport.ToPixel(a)), KeyY(0, va)),
            p + new Vector2((float)(HeaderWidth + Viewport.ToPixel(b)), KeyY(0, vb)), color, width);
    }
}
