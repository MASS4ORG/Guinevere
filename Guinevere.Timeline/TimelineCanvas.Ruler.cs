using System.Numerics;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Draws the ruler, the time grid, the snap guide and the playhead.</summary>
public sealed partial class TimelineCanvas
{
    static readonly int[] SecondSteps = [1, 2, 5, 10, 30, 60, 120, 300, 600, 900, 1800, 3600];
    static readonly int[] Subdivisions = [10, 5, 4, 3, 2];

    bool HasFrameRate => FrameRate.Numerator > 0 && FrameRate.Denominator > 0;

    // The major interval in seconds, and in whole frames when frame placement is on (otherwise zero).
    (double Seconds, long Frames) RulerStep() =>
        RulerStep(RulerLabelWidth() / _frameScale, Viewport.SnapToFrames && HasFrameRate ? FrameRate : null);

    /// <summary>Gets the major grid interval that is at least as long as the given minimum.</summary>
    internal static (double Seconds, long Frames) RulerStep(double minimum, TimelineFrameRate? frameRate)
    {
        if (frameRate is { } rate) { return FrameRulerStep(minimum, rate); }
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(minimum)));
        var ratio = minimum / magnitude;
        return (magnitude * (ratio <= 1 ? 1 : ratio <= 2 ? 2 : ratio <= 5 ? 5 : 10), 0);
    }

    static (double Seconds, long Frames) FrameRulerStep(double minimum, TimelineFrameRate rate)
    {
        var frame = (double)rate.Denominator / rate.Numerator;
        var perSecond = Math.Round(1 / frame);
        // Sub-second steps divide the nominal rate, so labels stay on even fractions of a second.
        var steps = Enumerable.Range(1, Math.Max(0, (int)perSecond - 1)).Where(count => perSecond % count == 0)
            .Select(static count => (long)count)
            .Concat(SecondSteps.Select(seconds => Math.Max(1, (long)Math.Round(seconds / frame))));
        var frames = steps.FirstOrDefault(count => count * frame >= minimum);
        if (frames == 0) { frames = (long)Math.Ceiling(minimum / 3600) * (long)Math.Round(3600 / frame); }
        return (frames * frame, frames);
    }

    /// <summary>Gets the finest legible subdivision of a major grid interval.</summary>
    internal static double MinorStep((double Seconds, long Frames) major, double scale)
    {
        var count = Subdivisions.FirstOrDefault(count =>
            major.Seconds / count * scale >= 6 && major.Frames % count == 0);
        return count == 0 ? major.Seconds : major.Seconds / count;
    }

    // Visible multiples of a step, with their canvas-local horizontal positions.
    IEnumerable<(long Index, float X)> Positions(double step) => Positions(step, _frameStart, _frameScale, TimeWidth);

    /// <summary>Gets the visible multiples of a step with their horizontal positions right of the header.</summary>
    internal static IEnumerable<(long Index, float X)> Positions(double step, double start, double scale,
        double width)
    {
        var first = (long)Math.Ceiling(start / step - 1e-9);
        var count = (int)Math.Clamp(Math.Ceiling(width / (step * scale)) + 1, 0, 10000);
        for (var i = 0; i < count; i++)
        {
            var x = HeaderWidth + (float)(((first + i) * step - start) * scale);
            if (x > HeaderWidth + (float)width) { yield break; }
            yield return (first + i, x);
        }
    }

    void DrawPinnedRuler(Gui gui, LayoutNode canvas)
    {
        using (gui.StyledNode("timeline-ruler-background").Width(_size.X).Height(RulerHeight)
            .Absolute(0, 0).HitTestVisible(false).Enter())
        {
            if (gui.Pass == Pass.Pass2Render) { DrawRulerTicks(gui, canvas); }
            DrawRulerLabels(gui);
        }
        // Sits below the markers so their own cursor wins.
        using var scrubArea = gui.Node((float)TimeWidth, RulerHeight).Absolute(HeaderWidth, 0)
            .Cursor(PointerCursor.ResizeHorizontal).Enter();
    }

    // The current time fills the corner above the track headers.
    void DrawTimecode(Gui gui)
    {
        using var corner = gui.Node(HeaderWidth, RulerHeight).Absolute(0, 0).AlignContent(0.5f).HitTestVisible(false)
            .Enter();
        var style = gui.ResolvePart("timeline-timecode");
        gui.DrawText(FormatTime(Playhead), style.GetLength("font-size") ?? 17, style.GetColor("color"))
            .HitTestVisible(false);
    }

    void DrawRulerTicks(Gui gui, LayoutNode canvas)
    {
        var style = gui.ResolvePart("timeline-ruler");
        var color = style.GetColor("stroke") ?? Color.Transparent;
        var width = style.GetLength("stroke-width") ?? 1;
        var major = RulerStep();
        var minor = MinorStep(major, _frameScale);
        var ratio = (long)Math.Round(major.Seconds / minor);
        var origin = canvas.Rect.Position;
        foreach (var (index, x) in Positions(minor))
        {
            var top = index % ratio == 0 ? 8 : LabelBandHeight - 4;
            gui.DrawLine(origin + new Vector2(x, top), origin + new Vector2(x, LabelBandHeight), color, width);
        }
        gui.DrawLine(origin + new Vector2(HeaderWidth, RulerHeight - 0.5f),
            origin + new Vector2(TimeRight, RulerHeight - 0.5f), color, width);
    }

    void DrawRulerLabels(Gui gui)
    {
        var step = RulerStep().Seconds;
        foreach (var (index, x) in Positions(step))
        {
            using var label = gui.Node((float)RulerLabelWidth() - 4, LabelBandHeight).Absolute(x + 4, 0)
                .AlignContentY(0.5f).HitTestVisible(false).Enter();
            gui.DrawText(FormatTime(index * step)).HitTestVisible(false);
        }
    }

    void DrawGrid(Gui gui, LayoutNode canvas)
    {
        using var grid = gui.Node(TimeRight, BodyHeight).Absolute(0, 0).HitTestVisible(false).Enter();
        if (gui.Pass != Pass.Pass2Render || !Viewport.ShowFrameGrid || !HasFrameRate) { return; }
        var major = RulerStep();
        var frame = (double)FrameRate.Denominator / FrameRate.Numerator;
        DrawGridLines(gui, canvas, frame * _frameScale >= 6 ? frame : MinorStep(major, _frameScale),
            gui.ResolvePart("timeline-grid"));
        DrawGridLines(gui, canvas, major.Seconds, gui.ResolvePart("timeline-grid", modifiers: ["major"]));
    }

    void DrawGridLines(Gui gui, LayoutNode canvas, double step, ResolvedStyle style)
    {
        var color = style.GetColor("stroke") ?? Color.Transparent;
        var width = style.GetLength("stroke-width") ?? 1;
        foreach (var (_, x) in Positions(step))
        {
            var crisp = MathF.Floor(canvas.Rect.X + x) + 0.5f;
            gui.DrawLine(new Vector2(crisp, canvas.Rect.Y + RulerHeight),
                new Vector2(crisp, canvas.Rect.Y + RulerHeight + BodyHeight), color, width);
        }
    }

    void DrawSnapGuide(Gui gui, LayoutNode canvas)
    {
        if (gui.Pass != Pass.Pass2Render || _snapGuide is not { } guide) { return; }
        var style = gui.ResolvePart("timeline-snap-guide");
        DrawTimeLine(gui, canvas, guide, style.GetColor("stroke") ?? Color.Transparent,
            style.GetLength("stroke-width") ?? 1, RulerHeight + BodyHeight);
    }

    void DrawPlayhead(Gui gui, LayoutNode canvas)
    {
        if (gui.Pass != Pass.Pass2Render) { return; }
        var style = gui.ResolvePart("timeline-playhead");
        var color = style.GetColor("stroke") ?? Color.Transparent;
        var x = DrawTimeLine(gui, canvas, Playhead, color, style.GetLength("stroke-width") ?? 1, _size.Y);
        if (x is not { } position) { return; }
        TimelineGlyphs.PlayheadHandle(gui, canvas.Rect.Position + new Vector2(position, 0), color);
    }

    float? DrawTimeLine(Gui gui, LayoutNode canvas, double time, Color color, float width, float height)
    {
        var x = (float)(HeaderWidth + (time - _frameStart) * _frameScale);
        if (x < HeaderWidth || x > TimeRight) { return null; }
        gui.DrawLine(canvas.Rect.Position + new Vector2(x, 0), canvas.Rect.Position + new Vector2(x, height),
            color, width);
        return x;
    }
}
