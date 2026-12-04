using System.Numerics;

namespace Guinevere.Charts;

/// <summary>Draws axes and projected series for a radar chart.</summary>
public static class RadarChart
{
    /// <summary>Draws labels around the radar axes. Labels that would overlap or leave the bounds are omitted.</summary>
    /// <remarks>Supply one label per axis. The caller buffer records the bounds of the labels drawn, in draw order.</remarks>
    public static int DrawAxisLabels(Gui gui, Rect area, Rect labelBounds, ReadOnlySpan<Vector2> axes,
        ReadOnlySpan<string> labels, Span<Rect> placed, Color color, float size = 0, float gap = 12, Font? font = null)
    {
        if (!CanDrawAxisLabels(gui, area, labelBounds, axes, labels, gap))
        {
            return 0;
        }
        var count = 0;
        var radius = Math.Min(area.W, area.H) / 2 + gap;
        var center = area.Center;
        for (var i = 0; i < axes.Length && count < placed.Length; i++)
        {
            if (DrawAxisLabel(gui, labelBounds, axes[i], labels[i], placed[..count], color, size, font,
                    center, radius, out var bounds))
            {
                placed[count++] = bounds;
            }
        }
        return count;
    }

    static bool CanDrawAxisLabels(Gui gui, Rect area, Rect labelBounds, ReadOnlySpan<Vector2> axes,
        ReadOnlySpan<string> labels, float gap) =>
        gui.Pass == Pass.Pass2Render && ChartArea.IsValid(area) && ChartArea.IsValid(labelBounds) &&
        axes.Length == labels.Length && float.IsFinite(gap) && gap >= 0;

    static bool DrawAxisLabel(Gui gui, Rect labelBounds, Vector2 axis, string label,
        ReadOnlySpan<Rect> placed, Color color, float size, Font? font, Vector2 center, float radius,
        out Rect bounds)
    {
        bounds = default;
        if (!IsFinite(axis) || string.IsNullOrEmpty(label))
        {
            return false;
        }

        var layout = gui.LayoutPlainText(label, size: size, font: font);
        var anchor = center + axis * radius;
        bounds = new Rect(anchor.X - layout.Width / 2, anchor.Y - layout.Height / 2, layout.Width, layout.Height);
        if (!CanPlaceLabel(labelBounds, bounds, placed))
        {
            return false;
        }

        gui.DrawTextLayout(layout, bounds.Position, color);
        return true;
    }

    static bool CanPlaceLabel(Rect available, Rect label, ReadOnlySpan<Rect> placed)
    {
        if (!ChartArea.IsValid(label) || LeavesArea(available, label))
        {
            return false;
        }
        foreach (var existing in placed)
        {
            if (Overlaps(label, existing))
            {
                return false;
            }
        }
        return true;
    }

    static bool LeavesArea(Rect area, Rect label) =>
        label.X < area.X || label.Y < area.Y || label.X + label.W > area.X + area.W || label.Y + label.H > area.Y + area.H;

    static bool Overlaps(Rect a, Rect b) =>
        a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H;

    /// <summary>Draws spokes and evenly spaced polygonal rings using unit axis vertices in dimension order.</summary>
    public static void DrawGrid(Gui gui, Rect area, ReadOnlySpan<Vector2> axes, int rings, Color color)
    {
        if (gui.Pass != Pass.Pass2Render || !ChartArea.IsValid(area) || axes.Length < 3)
        {
            return;
        }
        var center = area.Center;
        var radius = Math.Min(area.W, area.H) / 2;
        foreach (var axis in axes)
        {
            if (IsFinite(axis))
            {
                gui.DrawLine(center, center + axis * radius, color);
            }
        }
        rings = Math.Clamp(rings, 0, 32);
        for (var ring = 1; ring <= rings; ring++)
        {
            DrawOutline(gui, center, radius * ring / rings, axes, color, 1);
        }
    }

    /// <summary>Draws the outline of one projected series. Missing vertices leave a break at that dimension.</summary>
    public static void DrawSeries(Gui gui, Rect area, ReadOnlySpan<Vector2> vertices, Color color,
        float thickness = 1)
    {
        if (gui.Pass == Pass.Pass2Render && ChartArea.IsValid(area) && vertices.Length >= 3 &&
            float.IsFinite(thickness) && thickness > 0)
        {
            DrawOutline(gui, area.Center, Math.Min(area.W, area.H) / 2, vertices, color, thickness);
        }
    }

    /// <summary>Returns the nearest visible series vertex index within a pixel tolerance, or -1.</summary>
    public static int HitSeries(Rect area, ReadOnlySpan<Vector2> vertices, Vector2 pointer, float tolerance = 4)
    {
        if (!ChartArea.IsValid(area) || !ChartArea.Contains(area, pointer))
        {
            return -1;
        }
        var radius = Math.Min(area.W, area.H) / 2;
        return RadarProjection.HitTestVertex((pointer - area.Center) / radius, vertices, tolerance / radius);
    }

    static void DrawOutline(Gui gui, Vector2 center, float radius, ReadOnlySpan<Vector2> vertices, Color color,
        float thickness)
    {
        var previous = vertices[^1];
        foreach (var current in vertices)
        {
            if (IsFinite(previous) && IsFinite(current))
            {
                gui.DrawLine(center + previous * radius, center + current * radius, color, thickness);
            }
            previous = current;
        }
    }

    static bool IsFinite(Vector2 point) => float.IsFinite(point.X) && float.IsFinite(point.Y);
}
