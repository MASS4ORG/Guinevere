using System.Runtime.CompilerServices;
using JetBrains.Annotations;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Draws and handles timeline viewport scrollbars.</summary>
public sealed partial class TimelineCanvas
{
    internal const float ScrollbarSize = 8;
    const float GripSize = 8;

    /// <summary>Gets or sets whether the canvas draws its own horizontal scrollbar.</summary>
    [PublicAPI]
    public bool ShowHorizontalScrollbar { get; set; } = true;

    float BodyHeight => Math.Max(0, _size.Y - RulerHeight - (ShowHorizontalScrollbar ? ScrollbarSize : 0));
    // An overflowing list scrolls one empty row past its last track.
    double TrackScrollRange => _totalRows * TrackHeight > BodyHeight
        ? (_totalRows + 1) * TrackHeight - BodyHeight
        : 0;

    void ScrollTracksTo(double offset) => Viewport.VerticalOffset = double.IsNaN(offset) ? 0 :
        Math.Clamp(offset, 0, TrackScrollRange);

    /// <summary>Draws the shared time scrollbar below a stack of timeline and curve views.</summary>
    /// <remarks>Supply extra time bounds when the stack includes keys outside the clip and marker range.</remarks>
    [PublicAPI]
    public LayoutNode DrawHorizontalScrollbar(Gui gui, string? id = null, TimelineRange? additionalRange = null,
        [CallerFilePath] string filePath = "", [CallerLineNumber] int lineNumber = 0)
    {
        TimelineStyles.Ensure(gui);
        var node = gui.Node(id: id, filePath: filePath, lineNumber: lineNumber).ExpandWidth().Height(ScrollbarSize);
        using var scope = node.Enter();
        DrawTimeScrollbar(gui, node, 0, additionalRange);
        return node;
    }

    void DrawScrollbars(Gui gui, LayoutNode canvas)
    {
        if (ShowHorizontalScrollbar)
        {
            DrawTimeScrollbar(gui, canvas, Math.Max(0, _size.Y - ScrollbarSize), null);
        }

        var scrollRange = TrackScrollRange;
        if (BodyHeight <= 0 || scrollRange <= 0 || _size.X < ScrollbarSize)
        {
            return;
        }

        var thumbLength = ThumbLength(BodyHeight, (float)(scrollRange + BodyHeight));
        DrawScrollbar(gui, canvas, horizontal: false, _size.X - ScrollbarSize, RulerHeight, BodyHeight, thumbLength,
            0, scrollRange, () => Viewport.VerticalOffset, ScrollTracksTo);
    }

    void DrawTimeScrollbar(Gui gui, LayoutNode container, float y, TimelineRange? additionalRange)
    {
        var width = _frameWidth - HeaderWidth;
        if (width <= 0)
        {
            return;
        }

        if (additionalRange is { } extra) { _extraContentEnd = extra.End.TotalSeconds; }
        var start = _contentStart;
        var end = _contentEnd;
        if (additionalRange is { } range)
        {
            if (Viewport.AllowNegativeTime) { start = Math.Min(start, range.Start.TotalSeconds); }
            end = Math.Max(end, range.End.TotalSeconds);
        }

        var visible = TimeWidth / _frameScale;
        // Include the current view so panning past the authored range still gives the user a way back.
        start = Math.Min(start, _frameStart);
        end = Math.Max(end, _frameStart + visible);
        // The internal bar ends where the time area ends; a shared one spans the whole row below the views.
        if (y > 0) { width = (float)TimeWidth; }
        var length = (float)Math.Max(Math.Min(3.5 * GripSize, width), ThumbLength(visible, end - start, width));
        var position = DrawScrollbar(gui, container, horizontal: true, HeaderWidth, y, width, length, start,
            Math.Max(start, end - visible), () => Viewport.Start, ScrollView);
        var secondsPerPixel = (end - start) / width;
        using (gui.ItemKey("grip-start"))
        {
            DrawZoomGrip(gui, container, position, y, true, secondsPerPixel);
        }
        using (gui.ItemKey("grip-end"))
        {
            DrawZoomGrip(gui, container, position + length - GripSize, y, false, secondsPerPixel);
        }
    }

    // Dragging an end of the thumb zooms while the opposite end of the view stays put.
    void DrawZoomGrip(Gui gui, LayoutNode container, float x, float y, bool leading, double secondsPerPixel)
    {
        var grip = gui.StyledNode("timeline-scrollbar-grip").Width(GripSize).Height(ScrollbarSize).Absolute(x, y)
            .Cursor(PointerCursor.ResizeHorizontal);
        grip.On<PointerDownEvent>(static e => e.StopPropagation());
        grip.On<DragStartEvent>(Zoom);
        grip.On<DragMoveEvent>(Zoom);
        grip.On<DragEndEvent>(Zoom);
        using var scope = grip.Enter();

        void Zoom(DragEvent e)
        {
            if (e.Button != MouseButton.Left) { return; }
            var pixels = container.ScreenToLocal(e.Position).X - container.ScreenToLocal(e.Position - e.FrameDelta).X;
            ResizeView(leading, pixels * secondsPerPixel);
            gui.RequestFrame();
            e.StopPropagation();
        }
    }

    void ResizeView(bool leading, double seconds)
    {
        var from = Viewport.Start;
        var to = from + TimeWidth / Viewport.PixelsPerSecond;
        var shortest = TimeWidth / 10000;
        var longest = Math.Max(to - from, 4 * (ContentEnd - _contentStart));
        if (leading)
        {
            var earliest = Math.Max(to - longest, Viewport.AllowNegativeTime ? double.MinValue : Viewport.MinimumTime);
            from = Math.Clamp(from + seconds, Math.Min(earliest, to - shortest), to - shortest);
        }
        else
        {
            to = Math.Clamp(to + seconds, from + shortest, from + longest);
        }
        if (to > from) { Viewport.SetView(from, TimeWidth / (to - from)); }
    }

    /// <summary>Gets the thumb length of a scrollbar whose track is as long as the visible extent.</summary>
    internal static float ThumbLength(float visible, float extent) => (float)ThumbLength(visible, extent, visible);

    static double ThumbLength(double visible, double extent, float trackLength) =>
        Math.Clamp(trackLength * visible / Math.Max(visible, extent), Math.Min(12, trackLength), trackLength);

    /// <summary>Draws one scrollbar track and thumb and returns the thumb position.</summary>
    internal static float DrawScrollbar(Gui gui, LayoutNode container, bool horizontal, float x, float y,
        float trackLength,
        float thumbLength, double minimum, double maximum, Func<double> read, Action<double> write)
    {
        var travel = trackLength - thumbLength;
        var range = maximum - minimum;
        var position = range > 0 ? (float)(Math.Clamp((read() - minimum) / range, 0, 1) * travel) : 0;
        var track = ScrollbarNode(gui, "timeline-scrollbar", horizontal, trackLength, x, y);
        track.On<PointerDownEvent>(e =>
        {
            if (e.Button != MouseButton.Left || travel <= 0) { return; }
            var point = container.ScreenToLocal(e.Position) - container.Rect.Position;
            var offset = horizontal ? point.X - x : point.Y - y;
            write(minimum + Math.Clamp((offset - thumbLength / 2) / travel, 0, 1) * range);
            gui.RequestFrame();
            e.StopPropagation();
        });
        using (track.Enter()) { }

        var thumb = ScrollbarNode(gui, "timeline-scrollbar-thumb", horizontal, thumbLength,
            horizontal ? x + position : x, horizontal ? y : y + position)
            .Cursor(horizontal ? PointerCursor.Move : PointerCursor.ResizeVertical);
        thumb.On<PointerDownEvent>(static e => e.StopPropagation());
        thumb.On<DragStartEvent>(Drag);
        thumb.On<DragMoveEvent>(Drag);
        thumb.On<DragEndEvent>(Drag);
        using (thumb.Enter()) { }
        return horizontal ? x + position : y + position;

        void Drag(DragEvent e)
        {
            if (e.Button != MouseButton.Left) { return; }
            if (travel > 0)
            {
                var delta = container.ScreenToLocal(e.Position) - container.ScreenToLocal(e.Position - e.FrameDelta);
                var pixels = horizontal ? delta.X : delta.Y;
                write(Math.Clamp(read() + pixels * range / travel, minimum, maximum));
                gui.RequestFrame();
            }
            e.StopPropagation();
        }
    }

    static LayoutNode ScrollbarNode(Gui gui, string part, bool horizontal, float length, float x, float y) =>
        gui.StyledNode(part).Width(horizontal ? length : ScrollbarSize)
            .Height(horizontal ? ScrollbarSize : length).Absolute(x, y);
}
