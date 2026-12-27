using System.Numerics;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Draws the visible clips with their names, fade envelopes and grips.</summary>
public sealed partial class TimelineCanvas
{
    const float EdgeZone = 6;
    Guid? _hoverClip;

    void DrawClips(Gui gui, LayoutNode canvas, TimelineDocument document)
    {
        _hoverClip = _dragClip is null ? HoveredClip() : null;
        foreach (var (clip, row) in _clips)
        {
            using var key = gui.ItemKey(clip.Id);
            var (shown, rowOffset) = PreviewClip(clip);
            var origin = HeaderWidth + (shown.Start.TotalSeconds - _frameStart) * _frameScale;
            var left = Math.Max(HeaderWidth, origin);
            var right = Math.Min(TimeRight,
                HeaderWidth + (shown.Range.End.TotalSeconds - _frameStart) * _frameScale);
            var width = (float)Math.Max(1, right - left);
            var node = gui.StyledNode("timeline-clip", modifiers: ClipModifiers(clip, row))
                .Width(width).Height(TrackHeight - 2)
                .Absolute((float)left, (float)((row + rowOffset) * TrackHeight - _frameOffset + 1))
                .Cursor(ClipCursor(gui, canvas, clip, row));
            AttachClipInput(gui, canvas, document, node, clip);
            using var clipScope = node.Enter();
            gui.SetClipped(true);
            DrawMedia?.Invoke(gui, shown, Math.Max(shown.Start.TotalSeconds, _frameStart),
                Math.Min(shown.Range.End.TotalSeconds, _frameStart + TimeWidth / _frameScale));
            DrawDecorations(gui, clip, row, shown, node.Rect, (float)(origin - left));
            DrawClipName(gui, clip.Name, width);
            if (!_expandedRows[row].Locked)
            {
                DrawFadeHandles(gui, canvas, clip, left, right);
                DrawWeightHandle(gui, canvas, clip, right - left);
            }
        }
    }

    // A child node, because a node's clip does not cut what the node itself draws.
    void DrawDecorations(Gui gui, TimelineClip clip, int row, TimelineClip shown, Rect rect, float startOffset)
    {
        using var layer = gui.Node(rect.W, TrackHeight - 2).Absolute(0, 0).HitTestVisible(false).Enter();
        if (gui.Pass != Pass.Pass2Render) { return; }
        gui.SetClipped(true);
        DrawAccent(gui, row, new Rect(rect.X, rect.Y + rect.H - 3, rect.W, 3));
        DrawFades(gui, shown, rect, rect.X + startOffset);
        DrawEdgeGrip(gui, clip, row, rect);
    }

    static void DrawClipName(Gui gui, string name, float width)
    {
        using var label = gui.Node(Math.Max(0, width - 10), TrackHeight - 2).Absolute(8, 0).AlignContentY(0.5f)
            .HitTestVisible(false).Enter();
        gui.SetClipped(true);
        gui.DrawText(name).HitTestVisible(false);
    }

    List<string> ClipModifiers(TimelineClip clip, int row)
    {
        var modifiers = new List<string>();
        if (Selection.Contains(clip.Id)) { modifiers.Add("selected"); }
        AddRowModifiers(modifiers, row);
        if (_dragInvalid && _dragClip is not null && Selection.Contains(clip.Id)) { modifiers.Add("invalid"); }
        if (AllowClipOverlap && CoversEarlierClip(clip, row)) { modifiers.Add("overlap"); }
        return modifiers;
    }

    void AddRowModifiers(List<string> modifiers, int row)
    {
        if (AlternateTrackRows && row % 2 != 0) { modifiers.Add("alternate"); }
        if (ShowTrackBorders) { modifiers.Add("bordered"); }
        if (_expandedRows[row].Locked) { modifiers.Add("locked"); }
        if (_expandedRows[row].Muted) { modifiers.Add("muted"); }
    }

    bool CoversEarlierClip(TimelineClip clip, int row) => _clips.TakeWhile(item => item.Clip.Id != clip.Id)
        .Any(item => item.Row == row && item.Clip.Range.Overlaps(clip.Range));

    (TimelineClip Clip, int RowOffset) PreviewClip(TimelineClip clip)
    {
        clip = PreviewBlend(clip);
        if (_dragClip is null || _dragInvalid || !Selection.Contains(clip.Id))
        {
            return (clip, 0);
        }
        if (_slipDrag)
        {
            return (clip with { SourceOffset = clip.SourceOffset + _dragExactDelta }, 0);
        }
        if (_trimEdge == 0)
        {
            return (PlaceMovedClip(clip, _dragExactDelta), _dragRowDelta);
        }

        return (_dragClip.Id == clip.Id ? PreviewTrim(clip) : clip, 0);
    }

    TimelineClip PreviewTrim(TimelineClip clip)
    {
        var start = _trimEdge < 0 ? clip.Start + _dragExactDelta : clip.Start;
        var end = _trimEdge > 0 ? clip.Range.End + _dragExactDelta : clip.Range.End;
        if (_dragExactDelta == TimelineTime.Zero || end < start) { return clip; }
        var duration = end - start;
        return clip with
        {
            Start = start,
            Duration = duration,
            SourceOffset = clip.MapSourceTime(start),
            FadeIn = clip.FadeIn > duration ? duration : clip.FadeIn,
            FadeOut = clip.FadeOut > duration ? duration : clip.FadeOut,
            BlendEnvelope = null
        };
    }

    // Darkens what each ramp removes; a split clip keeps drawing the ramps of its original window.
    void DrawFades(Gui gui, TimelineClip clip, Rect rect, float startX)
    {
        var window = clip.BlendEnvelope ??
            new TimelineBlendEnvelope(TimelineTime.Zero, clip.Duration, clip.FadeIn, clip.FadeOut);
        var x = startX - (float)(window.Offset.TotalSeconds * _frameScale);
        var style = gui.ResolvePart("timeline-fade");
        var shade = style.GetColor("background-color") ?? Color.Transparent;
        var stroke = style.GetColor("stroke") ?? Color.Transparent;
        var line = style.GetLength("stroke-width") ?? 1;
        var bottom = rect.Y + rect.H;
        if (window.FadeIn > TimelineTime.Zero)
        {
            var end = x + (float)(window.FadeIn.TotalSeconds * _frameScale);
            gui.DrawTriangleFilled(new Vector2(x, rect.Y), new Vector2(end, rect.Y), new Vector2(x, bottom), shade);
            gui.DrawLine(new Vector2(x, bottom), new Vector2(end, rect.Y), stroke, line);
        }
        if (window.FadeOut > TimelineTime.Zero)
        {
            var end = x + (float)(window.Duration.TotalSeconds * _frameScale);
            var from = end - (float)(window.FadeOut.TotalSeconds * _frameScale);
            gui.DrawTriangleFilled(new Vector2(from, rect.Y), new Vector2(end, rect.Y), new Vector2(end, bottom),
                shade);
            gui.DrawLine(new Vector2(from, rect.Y), new Vector2(end, bottom), stroke, line);
        }
    }

    void DrawEdgeGrip(Gui gui, TimelineClip clip, int row, Rect rect)
    {
        var edge = _dragClip is not null ? _dragClip.Id == clip.Id ? _trimEdge : 0 : HoveredEdge(clip, row);
        if (edge == 0 || _expandedRows[row].Locked || History is null) { return; }
        var color = gui.ResolvePart("timeline-clip-edge").GetColor("background-color") ?? Color.Transparent;
        gui.DrawRect(new Rect(edge < 0 ? rect.X : rect.X + rect.W - 3, rect.Y, 3, rect.H), color);
    }

    int HoveredEdge(TimelineClip clip, int row) =>
        ClipTool == TimelineClipTool.Move && _hoverClip == clip.Id && HoverRow == row && _hover is { } point
            ? EdgeAt(clip, _frameStart + (point.X - HeaderWidth) / _frameScale)
            : 0;

    Guid? HoveredClip()
    {
        var row = HoverRow;
        if (row < 0 || _hover is not { } point || point.X < HeaderWidth) { return null; }
        var time = _frameStart + (point.X - HeaderWidth) / _frameScale;
        for (var i = _clips.Count - 1; i >= 0; i--)
        {
            var (clip, clipRow) = _clips[i];
            if (clipRow == row && time >= clip.Start.TotalSeconds && time <= clip.Range.End.TotalSeconds)
            {
                return clip.Id;
            }
        }

        return null;
    }

    int EdgeAt(TimelineClip clip, double time)
    {
        var edge = EdgeZone / _frameScale;
        return Math.Abs(time - clip.Start.TotalSeconds) <= edge ? -1 :
            Math.Abs(time - clip.Range.End.TotalSeconds) <= edge ? 1 : 0;
    }

    PointerCursor ClipCursor(Gui gui, LayoutNode canvas, TimelineClip clip, int row)
    {
        if (_expandedRows[row].Locked) { return PointerCursor.NotAllowed; }
        if (History is null) { return PointerCursor.Default; }
        if (ClipTool == TimelineClipTool.Slip) { return PointerCursor.ResizeHorizontal; }
        var point = canvas.ScreenToLocal(gui.Input.MousePosition) - canvas.Rect.Position;
        var time = _frameStart + (point.X - HeaderWidth) / _frameScale;
        return EdgeAt(clip, time) != 0 ? PointerCursor.ResizeHorizontal : PointerCursor.Move;
    }

    void AttachClipInput(Gui gui, LayoutNode canvas, TimelineDocument document, LayoutNode node, TimelineClip clip)
    {
        node.On<PointerDownEvent>(e =>
        {
            if (e.Button == MouseButton.Left)
            {
                _selectedMarker = null;
                _selectedRegion = null;
                SelectClip(gui, clip.Id, document);
                gui.Focus.RequestFocus(canvas.Id, FocusReason.Mouse);
                e.StopPropagation();
            }
        });
        node.On<DragStartEvent>(e =>
        {
            if (e.Button == MouseButton.Left && History is not null)
            {
                BeginClipDrag(gui, canvas, clip, e);
                e.StopPropagation();
            }
        });
        node.On<DragMoveEvent>(e =>
        {
            if (e.Button == MouseButton.Left && _dragClip is not null)
            {
                UpdateClipDrag(gui, canvas, document, e);
                e.StopPropagation();
            }
        });
        node.On<DragEndEvent>(e =>
        {
            if (e.Button == MouseButton.Left && _dragClip is not null)
            {
                UpdateClipDrag(gui, canvas, document, e);
                CommitClipDrag();
                e.StopPropagation();
            }
        });
    }
}
