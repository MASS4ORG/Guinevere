using System.Numerics;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Provides timeline curve editor input behavior.</summary>
public sealed partial class TimelineCurveEditor
{
    void AttachInput(Gui gui, LayoutNode canvas)
    {
        canvas.On<ScrollEvent>(e => Wheel(gui, canvas, e));
        canvas.On<ClickEvent>(e =>
        {
            if (e.Button != MouseButton.Left || e.ClickCount != 2 || e.TargetId != canvas.Id || DopeSheet) { return; }
            InsertKeyAt(canvas.ScreenToLocal(e.Position) - canvas.Rect.Position);
            gui.RequestFrame();
        });
        canvas.On<DragStartEvent>(e => Pan(gui, canvas, e));
        canvas.On<DragMoveEvent>(e => Pan(gui, canvas, e));
        canvas.On<KeyDownEvent>(e =>
        {
            if (e.TargetId != canvas.Id)
            {
                return;
            }

            var handled = HandleKeyCommand(e.Key, IsControlDown(gui), IsShiftDown(gui));
            if (handled) { e.PreventDefault(); e.StopPropagation(); gui.RequestFrame(); }
        });
    }

    void Pan(Gui gui, LayoutNode canvas, DragEvent e)
    {
        if (e.Button != MouseButton.Middle)
        {
            return;
        }

        var delta = canvas.ScreenToLocal(e.Position) - canvas.ScreenToLocal(e.Position - e.FrameDelta);
        Viewport.Pan(delta.X);
        if (DopeSheet)
        {
            ScrollLanesTo(VerticalOffset - delta.Y);
        }
        else
        {
            ValueCenter += delta.Y / Math.Max(0.000001, PixelsPerValue);
        }

        gui.RequestFrame();
        e.StopPropagation();
    }

    void Wheel(Gui gui, LayoutNode canvas, ScrollEvent e)
    {
        var point = canvas.ScreenToLocal(e.Position) - canvas.Rect.Position;
        var control = IsControlDown(gui);
        var factor = Math.Pow(1.15, Math.Clamp(e.Delta, -32, 32));
        if (DopeSheet && !control)
        {
            ScrollLanesTo(VerticalOffset - e.Delta * RowHeight);
        }
        else if (!DopeSheet && (control || IsShiftDown(gui)))
        {
            ZoomValue(point.Y, factor);
        }
        else
        {
            Viewport.ZoomAt(point.X - HeaderWidth, factor);
        }
        gui.RequestFrame();
        e.PreventDefault();
        e.StopPropagation();
    }

    // Keeps the value under the pointer in place.
    void ZoomValue(float y, double factor)
    {
        var offset = y - _size.Y / 2;
        var scale = Math.Max(0.000001, PixelsPerValue);
        var value = ValueCenter - offset / scale;
        PixelsPerValue = Math.Clamp(scale * factor, 0.000001, 1000000);
        ValueCenter = value + offset / PixelsPerValue;
    }

    // Adds a key on the nearest curve under the pointer without changing its value there.
    void InsertKeyAt(Vector2 point)
    {
        if (point.X < HeaderWidth) { return; }
        var time = Viewport.Place(TimelineTime.FromSeconds(Viewport.ToTime(point.X - HeaderWidth)));
        var pointed = TimelineTime.FromSeconds(Viewport.ToTime(point.X - HeaderWidth));
        var hit = History.Channels.Where(channel => !IsHidden(channel))
            .Select(channel => (Channel: channel, Distance: Math.Abs(KeyY(channel.Curve.Evaluate(pointed)) - point.Y)))
            .Where(static item => item.Distance <= 5).OrderBy(static item => item.Distance)
            .Select(static item => item.Channel).FirstOrDefault();
        if (hit is null || hit.Curve.Keys.Any(key => key.Time == time)) { return; }
        var curve = hit.Curve;
        var step = TimelineTime.FromSeconds(0.0001);
        var slope = (curve.Evaluate(time + step) - curve.Evaluate(time - step)) / 0.0002;
        var previous = curve.Keys.LastOrDefault(key => key.Time < time) ?? curve.Keys[0];
        var inserted = new TimelineKeyframe<double>(time, curve.Evaluate(time), slope, slope, previous.Interpolation);
        TryEdit(() => History.Execute(channels => [.. channels.Select(channel => channel.Id == hit.Id
            ? channel with { Curve = new TimelineCurve<double>(channel.Curve.Keys.Append(inserted), channel.Semantics) }
            : channel)]));
        Selection.Select(new(hit.Id, time));
    }

    bool HandleKeyCommand(KeyboardKey key, bool ctrl, bool shift) =>
        ctrl && HandleShortcut(key, shift) || HandleNavigation(key, shift) || HandleKeyEdit(key);

    bool HandleShortcut(KeyboardKey key, bool shift)
    {
        switch (key)
        {
            case KeyboardKey.Z:
            case KeyboardKey.Y:
                CancelGesture();
                if (key == KeyboardKey.Y || shift) { History.Redo(); }
                else { History.Undo(); }
                Selection.Clear();
                return true;
            case KeyboardKey.C:
                History.Copy(Selection);
                return true;
            case KeyboardKey.A:
                Selection.Clear();
                Selection.UnionWith(ShownKeys().Select(static item => item.Id));
                return true;
            case KeyboardKey.V:
                var start = PlayheadTime ?? TimelineTime.FromSeconds(Viewport.Start);
                TryEdit(() => History.Paste(Viewport.Place(start), Selection, Viewport.Place));
                return true;
            default:
                return false;
        }
    }

    bool HandleNavigation(KeyboardKey key, bool shift)
    {
        switch (key)
        {
            case KeyboardKey.Escape:
                CancelGesture();
                return true;
            case KeyboardKey.F:
                if (shift) { FrameSelection(); }
                else { Frame(); }
                return true;
            case KeyboardKey.Home:
                Viewport.SetView(Viewport.MinimumTime, Viewport.PixelsPerSecond);
                return true;
            default:
                return false;
        }
    }

    bool HandleKeyEdit(KeyboardKey key)
    {
        switch (key)
        {
            case KeyboardKey.Delete:
            case KeyboardKey.Backspace:
                TryEdit(() => History.Delete(Selection));
                return true;
            case KeyboardKey.Equal when Selection.Count > 0:
                ScaleSelection(1.1);
                return true;
            case KeyboardKey.Minus when Selection.Count > 0:
                ScaleSelection(1 / 1.1);
                return true;
            case KeyboardKey.D1:
                InterpolateSelection(TimelineInterpolation.Step);
                return true;
            case KeyboardKey.D2:
                InterpolateSelection(TimelineInterpolation.Linear);
                return true;
            case KeyboardKey.D3:
                InterpolateSelection(TimelineInterpolation.CubicHermite);
                return true;
            default:
                return false;
        }
    }

    void ScaleSelection(double factor)
    {
        var selected = ShownKeys().Where(item => Selection.Contains(item.Id)).ToArray();
        if (selected.Length == 0) { return; }
        var origin = selected.Min(static item => item.Id.Time);
        TryEdit(() => History.Transform(Selection, origin, factor, TimelineTime.Zero, 0, Viewport.Place));
    }

    void InterpolateSelection(TimelineInterpolation interpolation) =>
        TryEdit(() => History.SetInterpolation(Selection, interpolation));

    void CancelGesture()
    {
        _drag = null;
        _tangentDrag = null;
        _marqueeOrigin = null;
        History.ClearPreview(this);
        _dragValue = 0;
    }
}
