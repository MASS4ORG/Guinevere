using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Provides timeline curve editor input behavior.</summary>
public sealed partial class TimelineCurveEditor
{
    void AttachInput(Gui gui, LayoutNode canvas)
    {
        canvas.On<ScrollEvent>(e =>
        {
            var ctrl = gui.Input.IsKeyDown(KeyboardKey.LeftControl) || gui.Input.IsKeyDown(KeyboardKey.RightControl);
            if (DopeSheet && !ctrl)
            {
                VerticalOffset = Math.Clamp(VerticalOffset - e.Delta * RowHeight, 0,
                    Math.Max(0, History.Channels.Length * RowHeight - _size.Y));
            }
            else
            {
                var x = canvas.ScreenToLocal(e.Position).X - canvas.Rect.Position.X - HeaderWidth;
                Viewport.ZoomAt(x, Math.Pow(1.15, Math.Clamp(e.Delta, -32, 32)));
            }
            gui.RequestFrame();
            e.PreventDefault(); e.StopPropagation();
        });
        canvas.On<DragMoveEvent>(e =>
        {
            if (e.Button != MouseButton.Middle)
            {
                return;
            }

            var delta = canvas.ScreenToLocal(e.Position) - canvas.ScreenToLocal(e.Position - e.FrameDelta);
            Viewport.Pan(delta.X);
            if (DopeSheet)
            {
                VerticalOffset = Math.Clamp(VerticalOffset - delta.Y, 0,
                    Math.Max(0, History.Channels.Length * RowHeight - _size.Y));
            }
            else
            {
                ValueCenter += delta.Y / Math.Max(0.000001, PixelsPerValue);
            }

            e.StopPropagation();
        });
        canvas.On<KeyDownEvent>(e =>
        {
            if (e.TargetId != canvas.Id)
            {
                return;
            }

            var ctrl = gui.Input.IsKeyDown(KeyboardKey.LeftControl) || gui.Input.IsKeyDown(KeyboardKey.RightControl);
            var shift = gui.Input.IsKeyDown(KeyboardKey.LeftShift) || gui.Input.IsKeyDown(KeyboardKey.RightShift);
            var handled = HandleKeyCommand(e.Key, ctrl, shift);
            if (handled) { e.PreventDefault(); e.StopPropagation(); gui.RequestFrame(); }
        });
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
            case KeyboardKey.V:
                TryEdit(() => History.Paste(Viewport.Place(TimelineTime.FromSeconds(Viewport.Start)), Selection,
                    Viewport.Place));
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
        var origin = Selection.Min(static key => key.Time);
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
        _dragDelta = TimelineTime.Zero;
        _dragTime = 0;
        _dragValue = 0;
    }
}
