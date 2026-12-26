using System.Numerics;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Draws timeline overlays and applies marquee selection.</summary>
public sealed partial class TimelineCanvas
{
    TimelineClip? _fadeDragClip;
    int _fadeDragEdge;
    TimelineTime _fadeDragValue;
    Guid? _weightDragClip;
    double _weightDragValue;

    TimelineClip PreviewBlend(TimelineClip clip)
    {
        if (_weightDragClip == clip.Id) { return clip with { Weight = _weightDragValue }; }
        if (_fadeDragClip?.Id != clip.Id) { return clip; }
        return _fadeDragEdge == 0 ? clip with { FadeIn = _fadeDragValue, BlendEnvelope = null } :
            clip with { FadeOut = _fadeDragValue, BlendEnvelope = null };
    }

    void BeginMarquee(Gui gui, LayoutNode canvas, Vector2 position)
    {
        _marqueeStart = position;
        _marqueeEnd = position;
        if (!gui.Input.IsKeyDown(KeyboardKey.LeftControl) && !gui.Input.IsKeyDown(KeyboardKey.RightControl) &&
            !gui.Input.IsKeyDown(KeyboardKey.LeftShift) && !gui.Input.IsKeyDown(KeyboardKey.RightShift))
        {
            Selection.Clear();
        }
        gui.Focus.RequestFocus(canvas.Id, FocusReason.Mouse);
    }

    void DrawOverlayLayer(Gui gui, LayoutNode canvas)
    {
        var overlay = gui.Node(_size.X, _size.Y).Absolute(0, 0).HitTestVisible(false);
        using var scope = overlay.Enter();
        DrawGridOverlay(gui, canvas);
        DrawMarquee(gui, canvas);
        if (gui.Pass == Pass.Pass2Render && _snapGuide is { } guide)
        {
            var style = gui.ResolvePart("timeline-ruler");
            DrawTimeLine(gui, canvas, guide, style.GetColor("stroke") ?? Color.Transparent,
                style.GetLength("stroke-width") ?? 1, RulerHeight + BodyHeight);
        }
        DrawPlayhead(gui, canvas);
    }

    void SelectMarquee(Vector2 start, Vector2 end)
    {
        var left = Math.Min(start.X, end.X);
        var right = Math.Max(start.X, end.X);
        var top = Math.Min(start.Y, end.Y);
        var bottom = Math.Max(start.Y, end.Y);
        foreach (var (clip, row) in _clips)
        {
            var clipLeft = HeaderWidth + (clip.Start.TotalSeconds - _frameStart) * _frameScale;
            var clipRight = HeaderWidth + (clip.Range.End.TotalSeconds - _frameStart) * _frameScale;
            var clipTop = RulerHeight + row * TrackHeight - _frameOffset;
            if (clipRight >= left && clipLeft <= right && clipTop + TrackHeight >= top && clipTop <= bottom)
            {
                Selection.Add(clip.Id);
            }
        }

        var groups = AllClips(History?.Document.Tracks ?? []).Where(clip => Selection.Contains(clip.Id))
            .Where(static clip => clip.GroupId is not null).Select(static clip => clip.GroupId).ToHashSet();
        Selection.UnionWith(AllClips(History?.Document.Tracks ?? [])
            .Where(clip => clip.GroupId is { } group && groups.Contains(group)).Select(static clip => clip.Id));
    }

    void DrawMarquee(Gui gui, LayoutNode canvas)
    {
        if (_marqueeStart is not { } start || gui.Pass != Pass.Pass2Render)
        {
            return;
        }

        var left = Math.Min(start.X, _marqueeEnd.X) + canvas.Rect.X;
        var top = Math.Clamp(Math.Min(start.Y, _marqueeEnd.Y), RulerHeight, RulerHeight + BodyHeight);
        var bottom = Math.Clamp(Math.Max(start.Y, _marqueeEnd.Y), RulerHeight, RulerHeight + BodyHeight);
        var rect = new Rect(left, top + canvas.Rect.Y, Math.Abs(start.X - _marqueeEnd.X), bottom - top);
        var style = gui.ResolvePart("timeline-marquee");
        gui.DrawRect(rect, style.GetColor("background-color") ?? Color.Transparent);
        gui.DrawRectBorder(rect, style.GetColor("border-color") ?? Color.Transparent,
            style.GetLength("border-width") ?? 1);
    }

    void DrawGridOverlay(Gui gui, LayoutNode canvas)
    {
        if (gui.Pass == Pass.Pass2Render && Viewport.ShowFrameGrid && FrameRate.Numerator > 0 &&
            FrameRate.Denominator > 0)
        {
            var style = gui.ResolvePart("timeline-grid");
            DrawFrameGrid(gui, canvas, style.GetColor("stroke") ?? Color.Transparent,
                style.GetLength("stroke-width") ?? 1);
        }
    }

    void DrawFrameGrid(Gui gui, LayoutNode canvas, Color color, float width)
    {
        var frameDuration = (double)FrameRate.Denominator / FrameRate.Numerator;
        var stride = Math.Max(1, Math.Ceiling(6 / (frameDuration * _frameScale)));
        var step = frameDuration * stride;
        var end = _frameStart + Math.Max(0, _size.X - HeaderWidth) / _frameScale;
        var firstFrame = (long)Math.Ceiling(_frameStart / step);
        var count = (int)Math.Clamp(Math.Ceiling((end - _frameStart) / step), 0, 10000);
        for (var i = 0; i <= count; i++)
        {
            var time = (firstFrame + i) * step;
            var x = canvas.Rect.Position.X + HeaderWidth + (float)((time - _frameStart) * _frameScale);
            if (x > canvas.Rect.X + canvas.Rect.W) { break; }
            gui.DrawLine(new Vector2(x, canvas.Rect.Position.Y + RulerHeight),
                new Vector2(x, canvas.Rect.Y + RulerHeight + BodyHeight), color, width);
        }
    }

    void DrawFadeHandles(Gui gui, LayoutNode canvas, TimelineClip clip, double left, double right)
    {
        if (!Selection.Contains(clip.Id) || History is null || right <= left)
        {
            return;
        }

        var fadeIn = _fadeDragClip?.Id == clip.Id && _fadeDragEdge == 0
            ? _fadeDragValue.TotalSeconds
            : clip.FadeIn.TotalSeconds;
        var fadeOut = _fadeDragClip?.Id == clip.Id && _fadeDragEdge == 1
            ? _fadeDragValue.TotalSeconds
            : clip.FadeOut.TotalSeconds;
        using (gui.ItemKey("fade-in"))
        {
            AddFadeHandle(gui, canvas, clip, 0,
                HeaderWidth + (clip.Start.TotalSeconds + fadeIn - _frameStart) * _frameScale - left, right - left);
        }
        using (gui.ItemKey("fade-out"))
        {
            AddFadeHandle(gui, canvas, clip, 1,
                HeaderWidth + (clip.Range.End.TotalSeconds - fadeOut - _frameStart) * _frameScale - left, right - left);
        }
    }

    void AddFadeHandle(Gui gui, LayoutNode canvas, TimelineClip clip, int edge, double x, double width)
    {
        var handle = gui.StyledNode("timeline-fade-handle").Width(8).Height(8)
            .Absolute((float)Math.Clamp(x - 4, 0, Math.Max(0, width - 8)), 1)
            .Cursor(PointerCursor.ResizeHorizontal);
        handle.On<DragStartEvent>(e =>
        {
            if (e.Button != MouseButton.Left || History is null) { return; }
            _fadeDragClip = clip;
            _fadeDragEdge = edge;
            UpdateFadeDrag(gui, canvas, clip, edge, e);
            e.StopPropagation();
        });
        handle.On<DragMoveEvent>(e =>
        {
            if (e.Button == MouseButton.Left && _fadeDragClip?.Id == clip.Id && _fadeDragEdge == edge)
            {
                UpdateFadeDrag(gui, canvas, clip, edge, e);
                e.StopPropagation();
            }
        });
        handle.On<DragEndEvent>(e =>
        {
            if (e.Button == MouseButton.Left && _fadeDragClip?.Id == clip.Id && _fadeDragEdge == edge)
            {
                UpdateFadeDrag(gui, canvas, clip, edge, e);
                _fadeDragClip = null;
                var fadeIn = edge == 0 ? _fadeDragValue : clip.FadeIn;
                var fadeOut = edge == 1 ? _fadeDragValue : clip.FadeOut;
                TryEdit(document => TimelineEdits.SetFades(document, [clip.Id], fadeIn, fadeOut));
                e.StopPropagation();
            }
        });
        using var scope = handle.Enter();
    }

    void UpdateFadeDrag(Gui gui, LayoutNode canvas, TimelineClip clip, int edge, DragEvent e)
    {
        var delta = (canvas.ScreenToLocal(e.Position).X - canvas.ScreenToLocal(e.Origin).X) / _frameScale;
        var original = edge == 0 ? clip.FadeIn : clip.FadeOut;
        var value = Viewport.Quantize(original + TimelineTime.FromSeconds(edge == 0 ? delta : -delta));
        _fadeDragValue = value < TimelineTime.Zero ? TimelineTime.Zero : value > clip.Duration ? clip.Duration : value;
        gui.RequestFrame();
    }

    void DrawWeightHandle(Gui gui, LayoutNode canvas, TimelineClip clip, double width)
    {
        if (!Selection.Contains(clip.Id) || History is null || width < 24) { return; }
        var weight = _weightDragClip == clip.Id ? _weightDragValue : clip.Weight;
        using var key = gui.ItemKey("blend-weight");
        var y = (float)Math.Clamp(22 - weight * 5, 10, 22);
        var handle = gui.StyledNode("timeline-weight-handle").Width(12).Height(6)
            .Absolute((float)(width / 2) - 6, y).Cursor(PointerCursor.ResizeVertical);
        handle.On<DragStartEvent>(e =>
        {
            if (e.Button != MouseButton.Left) { return; }
            _weightDragClip = clip.Id;
            UpdateWeightDrag(gui, canvas, clip, e);
        });
        handle.On<DragMoveEvent>(e =>
        {
            if (e.Button == MouseButton.Left && _weightDragClip == clip.Id)
            {
                UpdateWeightDrag(gui, canvas, clip, e);
            }
        });
        handle.On<DragEndEvent>(e =>
        {
            if (e.Button != MouseButton.Left || _weightDragClip != clip.Id) { return; }
            UpdateWeightDrag(gui, canvas, clip, e);
            var next = _weightDragValue;
            _weightDragClip = null;
            TryEdit(document => TimelineEdits.SetWeight(document, [clip.Id], next));
        });
        using var scope = handle.Enter();
    }

    void UpdateWeightDrag(Gui gui, LayoutNode canvas, TimelineClip clip, DragEvent e)
    {
        var delta = canvas.ScreenToLocal(e.Origin).Y - canvas.ScreenToLocal(e.Position).Y;
        _weightDragValue = Math.Max(0, clip.Weight + delta / 40);
        gui.RequestCursor(PointerCursor.ResizeVertical);
        gui.RequestFrame();
        e.StopPropagation();
    }
}
