using System.Numerics;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Draws track headers and handles track hierarchy gestures.</summary>
public sealed partial class TimelineCanvas
{
    readonly List<(TimelineTrack Track, int Depth)> _expandedRows = [];
    Guid? _dropTrack;

    void FlattenRows(IEnumerable<TimelineTrack> tracks, int depth)
    {
        if (depth == 0) { _expandedRows.Clear(); }
        foreach (var track in tracks)
        {
            _expandedRows.Add((track, depth));
            if (!CollapsedTracks.Contains(track.Id)) { FlattenRows(track.Children, depth + 1); }
        }
    }

    void DrawTrackHeaders(Gui gui, LayoutNode canvas)
    {
        foreach (var (track, depth, row) in _rows)
        {
            using var key = gui.ItemKey(track.Id);
            DrawTrackRow(gui, row);
            var header = gui.StyledNode("timeline-header", modifiers: _dropTrack == track.Id ? ["drop"] : [])
                .Width(HeaderWidth).Height(TrackHeight).Absolute(0, (float)(row * TrackHeight - _frameOffset))
                .Cursor(History is not null ? PointerCursor.Move : PointerCursor.Default);
            AttachTrackDrag(gui, canvas, header, track);
            using var headerScope = header.Enter();
            var indent = Math.Min(HeaderWidth - 28, depth * 12);
            if (!track.Children.IsEmpty)
            {
                DrawExpander(gui, track, indent);
            }

            using var label = gui.Node(HeaderWidth - indent - 18, TrackHeight).Absolute(indent + 18, 0)
                .HitTestVisible(false).Enter();
            gui.DrawText(track.Name).HitTestVisible(false);
        }
    }

    void DrawTrackRow(Gui gui, int row)
    {
        var modifiers = new List<string>();
        if (AlternateTrackRows && row % 2 != 0) { modifiers.Add("alternate"); }
        if (ShowTrackBorders) { modifiers.Add("bordered"); }
        using var background = gui.StyledNode("timeline-track-row", modifiers: modifiers).Width(_size.X)
            .Height(TrackHeight).Absolute(0, (float)(row * TrackHeight - _frameOffset)).HitTestVisible(false).Enter();
    }

    void DrawExpander(Gui gui, TimelineTrack track, float x)
    {
        var expander = gui.StyledNode("timeline-expander").Width(18).Height(TrackHeight).Absolute(x, 0)
            .Cursor(PointerCursor.Hand);
        expander.On<ClickEvent>(e =>
        {
            if (e.Button != MouseButton.Left) { return; }
            if (!CollapsedTracks.Remove(track.Id)) { CollapsedTracks.Add(track.Id); }
            e.StopPropagation();
            gui.RequestFrame();
        });
        using var scope = expander.Enter();
        gui.DrawText(CollapsedTracks.Contains(track.Id) ? "▸" : "▾").HitTestVisible(false);
    }

    void AttachTrackDrag(Gui gui, LayoutNode canvas, LayoutNode header, TimelineTrack track)
    {
        header.On<DragStartEvent>(e =>
        {
            if (e.Button != MouseButton.Left || History is null) { return; }
            _dragTrack = track;
            UpdateTrackDrop(gui, canvas, e.Position);
            e.StopPropagation();
        });
        header.On<DragMoveEvent>(e =>
        {
            if (e.Button != MouseButton.Left || _dragTrack is null) { return; }
            UpdateTrackDrop(gui, canvas, e.Position);
            e.StopPropagation();
        });
        header.On<DragEndEvent>(e => FinishTrackDrag(gui, canvas, e));
    }

    void UpdateTrackDrop(Gui gui, LayoutNode canvas, Vector2 position)
    {
        _dropTrack = TrackAt(canvas, position)?.Id;
        if (_dropTrack == _dragTrack?.Id) { _dropTrack = null; }
        gui.RequestCursor(PointerCursor.Move);
        gui.RequestFrame();
    }

    TimelineTrack? TrackAt(LayoutNode canvas, Vector2 position)
    {
        var local = canvas.ScreenToLocal(position) - canvas.Rect.Position;
        if (local.X < 0 || local.X >= HeaderWidth || local.Y < RulerHeight || local.Y >= RulerHeight + BodyHeight)
        {
            return null;
        }

        var row = (int)((local.Y + _frameOffset - RulerHeight) / TrackHeight);
        return row < _expandedRows.Count ? _expandedRows[row].Track : null;
    }

    void FinishTrackDrag(Gui gui, LayoutNode canvas, DragEvent e)
    {
        if (e.Button != MouseButton.Left || _dragTrack is not { } source) { return; }
        var target = TrackAt(canvas, e.Position);
        if (target is not null && target.Id != source.Id)
        {
            var originalIndex = target.Children.IndexOf(source);
            if (originalIndex < 0 || originalIndex < target.Children.Length - 1)
            {
                var destinationIndex = target.Children.Length - (originalIndex < 0 ? 0 : 1);
                TryEdit(document => TimelineEdits.ReparentTrack(document, source.Id, target.Id, destinationIndex));
            }
        }
        else if (target is null && History is { } history && !history.Document.Tracks.Contains(source))
        {
            var local = canvas.ScreenToLocal(e.Position) - canvas.Rect.Position;
            if (local.X >= 0 && local.X < HeaderWidth && local.Y >= RulerHeight && local.Y < RulerHeight + BodyHeight)
            {
                TryEdit(document => TimelineEdits.ReparentTrack(document, source.Id, null, document.Tracks.Length));
            }
        }
        _dragTrack = null;
        _dropTrack = null;
        gui.RequestFrame();
        e.StopPropagation();
    }
}
