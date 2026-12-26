using System.Numerics;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Provides timeline curve editor tangent behavior.</summary>
public sealed partial class TimelineCurveEditor
{
    void DrawTangent(Gui gui, LayoutNode canvas, TimelineKeyId id, TimelineKeyframe<double> key,
        double x, float y, bool incoming)
    {
        var direction = incoming ? -1 : 1;
        var seconds = 40 / Viewport.PixelsPerSecond;
        var slope = incoming ? key.InTangent : key.OutTangent;
        var handleX = x + direction * 40;
        var handleY = y - direction * seconds * slope * PixelsPerValue;
        if (!double.IsFinite(handleY) || Math.Abs(handleY) > 100000)
        {
            return;
        }

        if (gui.Pass == Pass.Pass2Render)
        {
            var style = gui.ResolvePart("timeline-ruler");
            gui.DrawLine(canvas.Rect.Position + new Vector2((float)x, y),
                canvas.Rect.Position + new Vector2((float)handleX, (float)handleY),
                style.GetColor("stroke") ?? Color.Transparent, style.GetLength("stroke-width") ?? 1);
        }
        using var item = gui.ItemKey(incoming ? "in" : "out");
        var node = gui.StyledNode("timeline-clip").Width(8).Height(8)
            .Absolute((float)handleX - 4, (float)handleY - 4).Cursor(PointerCursor.Move);
        node.On<DragStartEvent>(e =>
        {
            if (e.Button != MouseButton.Left) { return; }
            _tangentDrag = id;
            UpdateTangentDrag(gui, canvas, id, incoming, direction, e);
            e.StopPropagation();
        });
        node.On<DragMoveEvent>(e =>
        {
            if (e.Button != MouseButton.Left || _tangentDrag != id) { return; }
            UpdateTangentDrag(gui, canvas, id, incoming, direction, e);
            e.StopPropagation();
        });
        node.On<DragEndEvent>(e =>
        {
            if (e.Button != MouseButton.Left || _tangentDrag != id)
            {
                return;
            }

            var original = History.Channels.Single(channel => channel.Id == id.ChannelId).Curve.Keys
                .Single(value => value.Time == id.Time);
            var originalSlope = incoming ? original.InTangent : original.OutTangent;
            var delta = canvas.ScreenToLocal(e.Position) - canvas.ScreenToLocal(e.Origin);
            var dx = direction * 40 + delta.X;
            if (Math.Abs(dx) > 1)
            {
                var dy = -direction * seconds * originalSlope * PixelsPerValue + delta.Y;
                var tangent = -dy / Math.Max(0.000001, PixelsPerValue) * Viewport.PixelsPerSecond / dx;
                TryEdit(() => History.ChangeKey(id, k => incoming ? k with { InTangent = tangent } :
                    k with { OutTangent = tangent }));
            }
            _tangentDrag = null;
            History.ClearPreview(this);
            e.StopPropagation();
        });
    }

    void UpdateTangentDrag(Gui gui, LayoutNode canvas, TimelineKeyId id, bool incoming, int direction, DragEvent e)
    {
        var original = History.Channels.Single(channel => channel.Id == id.ChannelId).Curve.Keys
            .Single(value => value.Time == id.Time);
        var slope = incoming ? original.InTangent : original.OutTangent;
        var delta = canvas.ScreenToLocal(e.Position) - canvas.ScreenToLocal(e.Origin);
        var dx = direction * 40 + delta.X;
        if (Math.Abs(dx) > 1)
        {
            var dy = -direction * 40 / Viewport.PixelsPerSecond * slope * PixelsPerValue + delta.Y;
            UpdateTangentPreview(id, incoming,
                -dy / Math.Max(0.000001, PixelsPerValue) * Viewport.PixelsPerSecond / dx);
        }
        gui.RequestCursor(PointerCursor.Move);
        gui.RequestFrame();
    }
}
