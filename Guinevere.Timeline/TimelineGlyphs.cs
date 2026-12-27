using System.Numerics;

namespace Guinevere.Timeline;

/// <summary>Draws the small timeline shapes as geometry, so they do not depend on font coverage.</summary>
static class TimelineGlyphs
{
    /// <summary>Draws a filled diamond around a center point; the color must be opaque.</summary>
    internal static void Diamond(Gui gui, Vector2 center, float radius, Color color)
    {
        var x = new Vector2(radius, 0);
        var y = new Vector2(0, radius);
        gui.DrawTriangleFilled(center - x, center - y, center + x, color);
        gui.DrawTriangleFilled(center - x, center + x, center + y, color);
        // Covers the antialiased seam between the two halves.
        gui.DrawLine(center - x * 0.8f, center + x * 0.8f, color);
    }

    /// <summary>Draws a hierarchy expander triangle pointing right when collapsed and down when expanded.</summary>
    internal static void Expander(Gui gui, Vector2 center, bool collapsed, Color color)
    {
        if (collapsed)
        {
            gui.DrawTriangleFilled(center + new Vector2(-3, -5), center + new Vector2(4, 0),
                center + new Vector2(-3, 5), color);
        }
        else
        {
            gui.DrawTriangleFilled(center + new Vector2(-5, -3), center + new Vector2(5, -3),
                center + new Vector2(0, 4), color);
        }
    }

    /// <summary>Draws the pentagon grip that hangs from the top of the playhead.</summary>
    internal static void PlayheadHandle(Gui gui, Vector2 top, Color color)
    {
        gui.DrawRect(new Rect(top.X - 6, top.Y, 12, 7), color);
        gui.DrawTriangleFilled(top + new Vector2(-6, 7), top + new Vector2(6, 7), top + new Vector2(0, 13), color);
    }

    /// <summary>Draws a padlock whose shackle hangs open unless closed.</summary>
    internal static void Padlock(Gui gui, Vector2 center, bool closed, Color color)
    {
        gui.DrawRect(new Rect(center.X - 5, center.Y - 1, 10, 7), color);
        var top = center.Y - 6;
        gui.DrawLine(new Vector2(center.X - 3, center.Y - 1), new Vector2(center.X - 3, top), color, 1.5f);
        gui.DrawLine(new Vector2(center.X - 3.75f, top), new Vector2(center.X + 3.75f, top), color, 1.5f);
        gui.DrawLine(new Vector2(center.X + 3, top), new Vector2(center.X + 3, closed ? center.Y - 1 : top + 2), color,
            1.5f);
    }
}
