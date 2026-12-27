using System.Numerics;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Handles canvas keyboard, wheel, pan, scrub and hover input.</summary>
public sealed partial class TimelineCanvas
{
    Vector2? _hover;
    double _extraContentEnd;

    double ContentEnd => Math.Max(_contentEnd, _extraContentEnd);
    double TimeWidth => Math.Max(0, _size.X - HeaderWidth - (TrackScrollRange > 0 ? ScrollbarSize : 0));
    float TimeRight => HeaderWidth + (float)TimeWidth;

    void AttachInput(Gui gui, LayoutNode canvas)
    {
        canvas.On<KeyDownEvent>(e =>
        {
            if (e.TargetId == canvas.Id && HandleCanvasKey(gui, e.Key))
            {
                e.PreventDefault();
                e.StopPropagation();
            }
        });
        canvas.On<ScrollEvent>(e => Wheel(gui, canvas, e));
        canvas.On<DragStartEvent>(e => Drag(gui, canvas, e));
        canvas.On<DragMoveEvent>(e => Drag(gui, canvas, e));
        canvas.On<DragEndEvent>(e =>
        {
            FinishTrackDrag(gui, canvas, e);
            EndCanvasGesture(gui, canvas, e.Button, e.Position);
        });
        canvas.On<PointerUpEvent>(e => EndCanvasGesture(gui, canvas, e.Button, e.Position));
        canvas.On<PointerDownEvent>(e => BeginCanvasGesture(gui, canvas, e));
    }

    void Wheel(Gui gui, LayoutNode canvas, ScrollEvent e)
    {
        var local = canvas.ScreenToLocal(e.Position) - canvas.Rect.Position;
        var shift = gui.Input.IsKeyDown(KeyboardKey.LeftShift) || gui.Input.IsKeyDown(KeyboardKey.RightShift);
        if (local.X < HeaderWidth)
        {
            ScrollTracksTo(Viewport.VerticalOffset - e.Delta * TrackHeight);
        }
        else if (shift)
        {
            PanView(e.Delta * 36);
        }
        else
        {
            ZoomView(local.X - HeaderWidth, Math.Pow(1.15, Math.Clamp(e.Delta, -32, 32)));
        }
        e.PreventDefault();
        e.StopPropagation();
        gui.RequestFrame();
    }

    // Pointer navigation never loses the project: the content end stays at or right of the left edge.
    void ScrollView(double start) =>
        Viewport.SetView(Math.Min(start, Math.Max(ContentEnd, Viewport.Start)), Viewport.PixelsPerSecond);

    void PanView(double pixels) => ScrollView(Viewport.Start - pixels / Viewport.PixelsPerSecond);

    void ZoomView(double anchor, double factor)
    {
        var furthest = TimeWidth / (4 * Math.Max(1e-6, ContentEnd - _contentStart));
        if (factor < 1) { factor = Math.Max(factor, Math.Min(1, furthest / Viewport.PixelsPerSecond)); }
        var limit = Math.Max(ContentEnd, Viewport.Start);
        Viewport.ZoomAt(anchor, factor);
        if (Viewport.Start > limit) { Viewport.SetView(limit, Viewport.PixelsPerSecond); }
    }

    void EndCanvasGesture(Gui gui, LayoutNode canvas, MouseButton button, Vector2 position)
    {
        if (button != MouseButton.Left) { return; }
        if (_marqueeStart is { } start)
        {
            _marqueeEnd = canvas.ScreenToLocal(position) - canvas.Rect.Position;
            SelectMarquee(start, _marqueeEnd);
            _marqueeStart = null;
            gui.RequestFrame();
        }
        if (IsScrubbing) { _playhead = _scrubTime; }
        IsScrubbing = false;
    }

    void BeginCanvasGesture(Gui gui, LayoutNode canvas, PointerDownEvent e)
    {
        if (e.Button != MouseButton.Left) { return; }
        var p = canvas.ScreenToLocal(e.Position) - canvas.Rect.Position;
        if (p.X < HeaderWidth) { return; }
        if (p.Y < RulerHeight)
        {
            _selectedMarker = null;
            _selectedRegion = null;
            IsScrubbing = true;
            Scrub(p.X - HeaderWidth);
            AnnounceTime(gui, canvas);
        }
        else if (p.Y < RulerHeight + BodyHeight)
        {
            BeginMarquee(gui, canvas, p);
        }
    }

    void Drag(Gui gui, LayoutNode canvas, DragEvent e)
    {
        var current = canvas.ScreenToLocal(e.Position);
        if (e.Button == MouseButton.Middle)
        {
            var previous = canvas.ScreenToLocal(e.Position - e.FrameDelta);
            PanView(current.X - previous.X);
            ScrollTracksTo(Viewport.VerticalOffset - (current.Y - previous.Y));
            gui.RequestFrame();
            e.StopPropagation();
        }
        else if (e.Button == MouseButton.Left && IsScrubbing)
        {
            Scrub(current.X - canvas.Rect.Position.X - HeaderWidth);
            AnnounceTime(gui, canvas);
        }
        else if (e.Button == MouseButton.Left && _marqueeStart is not null)
        {
            _marqueeEnd = current - canvas.Rect.Position;
            gui.RequestFrame();
            e.StopPropagation();
        }
    }

    void Scrub(double x)
    {
        _scrubTime = Viewport.Place(TimelineTime.FromSeconds(Viewport.ToTime(x)));
        RequestScrub(_scrubTime);
    }

    void RequestScrub(TimelineTime time)
    {
        ExactScrubRequested?.Invoke(time);
        ScrubRequested?.Invoke(time.TotalSeconds);
    }

    // Stored after drawing, so both passes of the next frame build from the same pointer position.
    void TrackPointer(Gui gui, LayoutNode canvas)
    {
        Vector2? pointer = canvas.GetInteractable().OnHover()
            ? canvas.ScreenToLocal(gui.Input.MousePosition) - canvas.Rect.Position
            : null;
        if (pointer == _hover) { return; }
        _hover = pointer;
        gui.RequestFrame();
    }

    int HoverRow => _hover is { } point && point.Y >= RulerHeight && point.Y < RulerHeight + BodyHeight
        ? (int)((point.Y - RulerHeight + _frameOffset) / TrackHeight)
        : -1;

    void ApplyGestureCursor(Gui gui)
    {
        PointerCursor? cursor = _dragClip is not null ? DragCursor() :
            IsScrubbing || _fadeDragClip is not null ? PointerCursor.ResizeHorizontal :
            _weightDragClip is not null ? PointerCursor.ResizeVertical :
            _dragMarker is not null ? PointerCursor.Move : null;
        if (cursor is { } shape) { gui.RequestCursor(shape); }
    }
}
