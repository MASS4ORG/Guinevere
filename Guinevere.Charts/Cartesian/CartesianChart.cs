using System.Numerics;

namespace Guinevere.Charts;

/// <summary>Records Cartesian chart primitives using caller-provided data and colors.</summary>
public static class CartesianChart
{
    /// <summary>Draws a line through all samples or the supplied decimated indices. Invalid samples break the line.</summary>
    public static void DrawLine(Gui gui, CartesianPlot plot, ReadOnlySpan<ChartPoint> points, Color color,
        float thickness = 1, ReadOnlySpan<int> indices = default)
        => DrawLineCore(gui, plot, points, color, thickness, indices, smooth: false);

    /// <summary>Draws smooth interpolated segments through the supplied samples without exceeding each segment's Y range.</summary>
    /// <remarks>Samples sharing an X coordinate are joined vertically. Invalid samples break the line.</remarks>
    public static void DrawSmoothLine(Gui gui, CartesianPlot plot, ReadOnlySpan<ChartPoint> points, Color color,
        float thickness = 1, ReadOnlySpan<int> indices = default)
        => DrawLineCore(gui, plot, points, color, thickness, indices, smooth: true);

    static void DrawLineCore(Gui gui, CartesianPlot plot, ReadOnlySpan<ChartPoint> points, Color color,
        float thickness, ReadOnlySpan<int> indices, bool smooth)
    {
        if (!CanDraw(gui, plot) || !float.IsFinite(thickness) || thickness <= 0)
        {
            return;
        }
        var previous = new ChartPoint(double.NaN, double.NaN);
        var count = CountOf(points.Length, indices);
        for (var i = 0; i < count; i++)
        {
            var current = Normalized(plot, points, SourceIndex(indices, i));
            if (smooth)
            {
                DrawSmoothSegment(gui, plot, previous, current, color, thickness);
            }
            else
            {
                DrawSegment(gui, plot, previous, current, color, thickness);
            }
            previous = current;
        }
    }

    static void DrawSmoothSegment(Gui gui, CartesianPlot plot, ChartPoint from, ChartPoint to, Color color,
        float thickness)
    {
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        if (!double.IsFinite(dx) || !double.IsFinite(dy) || Math.Max(from.X, to.X) < 0 ||
            Math.Min(from.X, to.X) > 1 || Math.Max(from.Y, to.Y) < 0 || Math.Min(from.Y, to.Y) > 1)
        {
            return;
        }
        var width = Math.Abs(dx) * plot.Area.W;
        var height = Math.Abs(dy) * plot.Area.H;
        var steps = (int)Math.Clamp(Math.Ceiling(Math.Min(width, height) / 4), 1, 24);
        var previous = from;
        for (var step = 1; step < steps; step++)
        {
            var t = (double)step / steps;
            var eased = t * t * (3 - 2 * t);
            var current = new ChartPoint(double.Lerp(from.X, to.X, t), double.Lerp(from.Y, to.Y, eased));
            DrawSegment(gui, plot, previous, current, color, thickness);
            previous = current;
        }
        DrawSegment(gui, plot, previous, to, color, thickness);
    }

    /// <summary>Returns the nearest visible line sample within a pixel radius, or -1.</summary>
    public static int HitLineSample(CartesianPlot plot, ReadOnlySpan<ChartPoint> points, Vector2 pointer,
        float radius = 6, ReadOnlySpan<int> indices = default)
    {
        if (!CanHitLine(plot, pointer, radius))
        {
            return -1;
        }
        var best = (double)radius * radius;
        var result = -1;
        var count = CountOf(points.Length, indices);
        for (var i = 0; i < count; i++)
        {
            var index = SourceIndex(indices, i);
            if (!TryProjectSample(plot, points, index, out var screen))
            {
                continue;
            }
            var distance = Vector2.DistanceSquared(pointer, screen);
            if (distance <= best)
            {
                result = index;
                best = distance;
            }
        }
        return result;
    }

    /// <summary>Draws point markers, optionally using a per-point radius in pixels for bubbles.</summary>
    public static void DrawPoints(Gui gui, CartesianPlot plot, ReadOnlySpan<ChartPoint> points, Color color,
        float radius = 3, ReadOnlySpan<float> radii = default)
    {
        if (!CanDraw(gui, plot) || !HasRadii(points, radii))
        {
            return;
        }
        for (var i = 0; i < points.Length; i++)
        {
            var size = RadiusAt(radii, radius, i);
            if (TryMarker(plot, points[i], size, out var center))
            {
                gui.DrawCircle(center, size, color);
            }
        }
    }

    /// <summary>Returns the topmost source index whose marker contains the pointer, or -1.</summary>
    public static int HitPoints(CartesianPlot plot, ReadOnlySpan<ChartPoint> points, Vector2 pointer,
        float radius = 3, ReadOnlySpan<float> radii = default)
    {
        if (!CanHitPoints(plot, points, pointer, radii))
        {
            return -1;
        }
        for (var i = points.Length - 1; i >= 0; i--)
        {
            var size = RadiusAt(radii, radius, i);
            if (TryMarker(plot, points[i], size, out var center) &&
                Vector2.DistanceSquared(pointer, center) <= (double)size * size)
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>Draws vertical bars, centered on each X value and bounded by the visible plot.</summary>
    public static void DrawBars(Gui gui, CartesianPlot plot, ReadOnlySpan<ChartPoint> points, Color color,
        float barWidth, double baseline = 0)
    {
        if (!CanDraw(gui, plot))
        {
            return;
        }
        for (var i = 0; i < points.Length; i++)
        {
            if (TryBar(plot, points[i], barWidth, baseline, out var rect))
            {
                gui.DrawRect(rect, color);
            }
        }
    }

    /// <summary>Returns the topmost source index whose visible bar contains the pointer, or -1.</summary>
    public static int HitBars(CartesianPlot plot, ReadOnlySpan<ChartPoint> points, Vector2 pointer,
        float barWidth, double baseline = 0)
    {
        if (!plot.IsValid || !ChartArea.Contains(plot.Area, pointer))
        {
            return -1;
        }
        for (var i = points.Length - 1; i >= 0; i--)
        {
            if (TryBar(plot, points[i], barWidth, baseline, out var rect) && ChartArea.Contains(rect, pointer))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>Draws plot bounds and grid lines for caller-supplied ticks.</summary>
    public static void DrawGrid(Gui gui, CartesianPlot plot, ReadOnlySpan<double> xTicks, ReadOnlySpan<double> yTicks,
        Color axisColor, Color gridColor)
    {
        if (!CanDraw(gui, plot))
        {
            return;
        }
        foreach (var tick in xTicks)
        {
            var x = plot.X.Normalize(tick);
            if (IsInterior(x))
            {
                gui.DrawLine(plot.Project(x, 0), plot.Project(x, 1), gridColor);
            }
        }
        foreach (var tick in yTicks)
        {
            var y = plot.Y.Normalize(tick);
            if (IsInterior(y))
            {
                gui.DrawLine(plot.Project(0, y), plot.Project(1, y), gridColor);
            }
        }
        gui.DrawRectBorder(plot.Area, axisColor);
    }

    /// <summary>Draws an edge scale and outward-facing marks at the supplied data values.</summary>
    public static void DrawScale(Gui gui, CartesianPlot plot, ChartAxisSide side, ReadOnlySpan<double> ticks,
        Color color, float tickLength = 4)
    {
        if (!CanDrawScale(gui, plot, tickLength))
        {
            return;
        }
        var (start, end) = ScaleEnds(plot, side);
        var direction = ScaleDirection(side);
        var range = IsHorizontalSide(side) ? plot.X : plot.Y;
        gui.DrawLine(start, end, color);
        if (tickLength <= 0)
        {
            return;
        }
        foreach (var tick in ticks)
        {
            var t = range.Normalize(tick);
            if (CartesianPlot.IsUnit(t))
            {
                var point = Vector2.Lerp(start, end, (float)t);
                gui.DrawLine(point, point + direction * tickLength, color);
            }
        }
    }

    static bool CanDraw(Gui gui, CartesianPlot plot) => gui.Pass == Pass.Pass2Render && plot.IsValid;

    static bool CanDrawScale(Gui gui, CartesianPlot plot, float tickLength) =>
        CanDraw(gui, plot) && float.IsFinite(tickLength) && tickLength >= 0;

    static bool CanHitLine(CartesianPlot plot, Vector2 pointer, float radius) =>
        plot.IsValid && ChartArea.Contains(plot.Area, pointer) && float.IsFinite(radius) && radius >= 0;

    static bool CanHitPoints(CartesianPlot plot, ReadOnlySpan<ChartPoint> points, Vector2 pointer,
        ReadOnlySpan<float> radii) =>
        plot.IsValid && ChartArea.Contains(plot.Area, pointer) && HasRadii(points, radii);

    static int CountOf(int pointCount, ReadOnlySpan<int> indices) => indices.IsEmpty ? pointCount : indices.Length;

    static int SourceIndex(ReadOnlySpan<int> indices, int i) => indices.IsEmpty ? i : indices[i];

    static ChartPoint Normalized(CartesianPlot plot, ReadOnlySpan<ChartPoint> points, int index) =>
        (uint)index < (uint)points.Length
            ? new ChartPoint(plot.X.Normalize(points[index].X), plot.Y.Normalize(points[index].Y))
            : new ChartPoint(double.NaN, double.NaN);

    static float RadiusAt(ReadOnlySpan<float> radii, float radius, int i) => radii.IsEmpty ? radius : radii[i];

    static bool TryMarker(CartesianPlot plot, ChartPoint point, float size, out Vector2 center)
    {
        center = default;
        return float.IsFinite(size) && size > 0 && plot.TryProjectVisible(point, out center);
    }

    static bool TryProjectSample(CartesianPlot plot, ReadOnlySpan<ChartPoint> points, int index, out Vector2 screen)
    {
        screen = default;
        return (uint)index < (uint)points.Length && plot.TryProjectVisible(points[index], out screen);
    }

    static bool IsInterior(double value) => value is > 0 and < 1;

    static (Vector2 Start, Vector2 End) ScaleEnds(CartesianPlot plot, ChartAxisSide side) => side switch
    {
        ChartAxisSide.Top => (plot.Project(0, 1), plot.Project(1, 1)),
        ChartAxisSide.Bottom => (plot.Project(0, 0), plot.Project(1, 0)),
        ChartAxisSide.Right => (plot.Project(1, 0), plot.Project(1, 1)),
        _ => (plot.Project(0, 0), plot.Project(0, 1)),
    };

    static Vector2 ScaleDirection(ChartAxisSide side) => side switch
    {
        ChartAxisSide.Top => -Vector2.UnitY,
        ChartAxisSide.Bottom => Vector2.UnitY,
        ChartAxisSide.Right => Vector2.UnitX,
        _ => -Vector2.UnitX,
    };

    static bool IsHorizontalSide(ChartAxisSide side) => side is ChartAxisSide.Top or ChartAxisSide.Bottom;

    static bool HasRadii(ReadOnlySpan<ChartPoint> points, ReadOnlySpan<float> radii) =>
        radii.IsEmpty || radii.Length == points.Length;

    static bool TryBar(CartesianPlot plot, ChartPoint point, float width, double baseline, out Rect rect)
    {
        rect = default;
        var x = plot.X.Normalize(point.X);
        if (!CartesianPlot.IsUnit(x) || !double.IsFinite(point.Y) || !double.IsFinite(baseline) ||
            !float.IsFinite(width) || width <= 0)
        {
            return false;
        }
        var y = plot.Y.Normalize(Math.Clamp(point.Y, plot.Y.Min, plot.Y.Max));
        var origin = plot.Y.Normalize(Math.Clamp(baseline, plot.Y.Min, plot.Y.Max));
        var top = plot.Project(x, Math.Max(y, origin));
        var bottom = plot.Project(x, Math.Min(y, origin));
        var left = Math.Max(top.X - width / 2, plot.Area.X);
        var right = Math.Min(top.X + width / 2, plot.Area.X + plot.Area.W);
        rect = new Rect(left, top.Y, right - left, bottom.Y - top.Y);
        return rect.W > 0 && rect.H > 0;
    }

    static void DrawSegment(Gui gui, CartesianPlot plot, ChartPoint from, ChartPoint to, Color color, float thickness)
    {
        if (IsInsideUnit(from) && IsInsideUnit(to))
        {
            gui.DrawLine(plot.Project(from.X, from.Y), plot.Project(to.X, to.Y), color, thickness);
            return;
        }
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        if (!BothFinite(dx, dy) || !TryClip(from, dx, dy, out var start, out var end))
        {
            return;
        }
        var a = plot.Project(Math.Clamp(from.X + dx * start, 0, 1), Math.Clamp(from.Y + dy * start, 0, 1));
        var b = plot.Project(Math.Clamp(from.X + dx * end, 0, 1), Math.Clamp(from.Y + dy * end, 0, 1));
        gui.DrawLine(a, b, color, thickness);
    }

    static bool IsInsideUnit(ChartPoint point) => CartesianPlot.IsUnit(point.X) && CartesianPlot.IsUnit(point.Y);

    static bool BothFinite(double a, double b) => double.IsFinite(a) && double.IsFinite(b);

    static bool TryClip(ChartPoint from, double dx, double dy, out double start, out double end)
    {
        start = 0;
        end = 1;
        return Clip(-dx, from.X, ref start, ref end) && Clip(dx, 1 - from.X, ref start, ref end) &&
               Clip(-dy, from.Y, ref start, ref end) && Clip(dy, 1 - from.Y, ref start, ref end);
    }

    static bool Clip(double direction, double distance, ref double start, ref double end)
    {
        if (direction is 0)
        {
            return distance >= 0;
        }
        var crossing = distance / direction;
        if (direction < 0)
        {
            start = Math.Max(start, crossing);
        }
        else
        {
            end = Math.Min(end, crossing);
        }
        return start <= end;
    }
}
