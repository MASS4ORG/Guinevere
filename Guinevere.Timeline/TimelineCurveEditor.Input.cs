using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Provides timeline curve editor input behavior.</summary>
public sealed partial class TimelineCurveEditor
{
    void AttachInput(Gui gui, LayoutNode canvas)
    {
        canvas.On<ScrollEvent>(e =>
        {
            var x = canvas.ScreenToLocal(e.Position).X - canvas.Rect.Position.X - HeaderWidth;
            Viewport.ZoomAt(x, Math.Pow(1.15, Math.Clamp(e.Delta, -32, 32)));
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
                Viewport.VerticalOffset = Math.Max(0, Viewport.VerticalOffset - delta.Y);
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
            var handled = HandleKeyCommand(e.Key, ctrl);
            if (handled) { e.PreventDefault(); e.StopPropagation(); gui.RequestFrame(); }
        });
    }

    bool HandleKeyCommand(KeyboardKey key, bool ctrl)
    {
        if (ctrl && key == KeyboardKey.Z) { History.Undo(); Selection.Clear(); }
        else if (ctrl && key == KeyboardKey.Y) { History.Redo(); Selection.Clear(); }
        else if (ctrl && key == KeyboardKey.C)
        {
            History.Copy(Selection);
        }
        else if (ctrl && key == KeyboardKey.V)
        {
            TryEdit(() => History.Paste(TimelineTime.FromSeconds(Viewport.Start), Selection));
        }
        else if (key is KeyboardKey.Delete or KeyboardKey.Backspace)
        {
            TryEdit(() => History.Delete(Selection));
        }
        else if (key == KeyboardKey.F)
        {
            Frame();
        }
        else if (key is KeyboardKey.Equal or KeyboardKey.Minus && Selection.Count > 0)
        {
            var origin = Selection.Min(key => key.Time);
            var factor = key == KeyboardKey.Equal ? 1.1 : 1 / 1.1;
            TryEdit(() => History.Transform(Selection, origin, factor, TimelineTime.Zero));
        }
        else if (key is KeyboardKey.D1 or KeyboardKey.D2 or KeyboardKey.D3)
        {
            TryEdit(() => History.SetInterpolation(Selection, key switch
            {
                KeyboardKey.D1 => TimelineInterpolation.Step,
                KeyboardKey.D2 => TimelineInterpolation.Linear,
                _ => TimelineInterpolation.CubicHermite
            }));
        }
        else
        {
            return false;
        }

        return true;
    }
}
