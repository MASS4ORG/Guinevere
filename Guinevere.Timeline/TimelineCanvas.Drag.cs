using System.Collections.Immutable;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Previews, limits and commits clip move, trim and slip gestures.</summary>
public sealed partial class TimelineCanvas
{
    TimelineTime _dragExactDelta;
    int _trimEdge;
    double? _snapGuide;
    bool _slipDrag;
    bool _dragInvalid;
    int _dragRowDelta;
    Guid[] _dragTrackIds = [];
    (Guid Id, int Row)[] _dragRows = [];

    readonly record struct DragMove(TimelineClip Clip, (TimelineTrack Track, bool Locked) Source,
        (TimelineTrack Track, bool Locked)? Target);

    void RaiseDraggedClips()
    {
        if (_dragClip is null) { return; }
        var raised = _clips.OrderBy(item => Selection.Contains(item.Clip.Id)).ToArray();
        _clips.Clear();
        _clips.AddRange(raised);
    }

    void BeginClipDrag(Gui gui, LayoutNode canvas, TimelineClip clip, DragEvent e)
    {
        if (!Selection.Contains(clip.Id))
        {
            return;
        }

        _dragClip = clip;
        _slipDrag = ClipTool == TimelineClipTool.Slip;
        _dragRowDelta = 0;
        _dragInvalid = false;
        var tracks = ExpandedTracks(History!.Document.Tracks).ToArray();
        _dragTrackIds = [.. tracks.Select(static track => track.Id)];
        _dragRows = [.. tracks.SelectMany((track, row) => track.Clips
            .Where(item => Selection.Contains(item.Id)).Select(item => (item.Id, row)))];
        var origin = canvas.ScreenToLocal(e.Origin).X - canvas.Rect.Position.X - HeaderWidth;
        var time = _frameStart + origin / _frameScale;
        _trimEdge = _slipDrag ? 0 : EdgeAt(clip, time);
        UpdateClipDrag(gui, canvas, History!.Document, e);
    }

    void UpdateClipDrag(Gui gui, LayoutNode canvas, TimelineDocument document, DragEvent e)
    {
        if (_dragClip is not { } clip)
        {
            return;
        }

        var movement = canvas.ScreenToLocal(e.Position) - canvas.ScreenToLocal(e.Origin);
        var delta = TimelineTime.FromSeconds(movement.X / _frameScale);
        _dragRowDelta = _trimEdge == 0 && !_slipDrag ? checked((int)Math.Round(movement.Y / TrackHeight)) : 0;
        var moves = DragMoves(document);
        if (_trimEdge != 0) { moves.RemoveAll(move => move.Clip.Id != clip.Id); }
        _dragInvalid = moves.Exists(static move => move.Source.Locked || move.Target is not { Locked: false });
        if (_slipDrag)
        {
            _dragExactDelta = Viewport.Quantize(delta);
            _snapGuide = null;
        }
        else
        {
            SnapAndLimitDrag(gui, document, clip, moves, delta);
        }
        gui.RequestFrame();
    }

    // Snaps first, then keeps the result inside what the neighbours allow.
    void SnapAndLimitDrag(Gui gui, TimelineDocument document, TimelineClip clip, List<DragMove> moves,
        TimelineTime delta)
    {
        var snapped = SnapClipDrag(gui, document, clip, delta);
        _dragExactDelta = LimitDrag(clip, moves, snapped);
        if (_dragRowDelta != 0 && !_dragInvalid && moves.Count > 0 && JumpsAway(moves, snapped))
        {
            _dragInvalid = true;
            _dragExactDelta = snapped;
        }
        if (_dragInvalid || _dragExactDelta != snapped) { _snapGuide = null; }
    }

    TimelineTime LimitDrag(TimelineClip clip, List<DragMove> moves, TimelineTime delta) =>
        _dragInvalid || moves.Count == 0 ? delta :
        _trimEdge == 0 ? LimitMove(moves, delta) : LimitTrim(clip, moves[0].Source.Track, delta);

    // A full row would otherwise fling the clip to a gap far from the pointer.
    bool JumpsAway(List<DragMove> moves, TimelineTime requested)
    {
        var distance = _dragExactDelta >= requested ? _dragExactDelta - requested : requested - _dragExactDelta;
        return distance > moves.Max(static move => move.Clip.Duration);
    }

    PointerCursor DragCursor() => _dragInvalid ? PointerCursor.NotAllowed :
        _trimEdge != 0 || _slipDrag ? PointerCursor.ResizeHorizontal : PointerCursor.Move;

    static IEnumerable<(TimelineTrack Track, bool Locked)> Lanes(IEnumerable<TimelineTrack> tracks, bool locked = false)
    {
        foreach (var track in tracks)
        {
            var sealedOff = locked || track.IsLocked;
            yield return (track, sealedOff);
            foreach (var child in Lanes(track.Children, sealedOff)) { yield return child; }
        }
    }

    // A null target means the clip would leave the track list, or its row is collapsed out of sight.
    List<DragMove> DragMoves(TimelineDocument document)
    {
        var lanes = Lanes(document.Tracks).ToArray();
        var byId = lanes.ToDictionary(static lane => lane.Track.Id);
        var moves = new List<DragMove>();
        foreach (var source in lanes)
        {
            var row = Array.IndexOf(_dragTrackIds, source.Track.Id);
            var target = row + _dragRowDelta;
            (TimelineTrack, bool)? destination = _dragRowDelta == 0 ? source :
                row >= 0 && target >= 0 && target < _dragTrackIds.Length ? byId[_dragTrackIds[target]] : null;
            moves.AddRange(source.Track.Clips.Where(clip => Selection.Contains(clip.Id))
                .Select(clip => new DragMove(clip, source, destination)));
        }

        return moves;
    }

    TimelineTime LimitMove(List<DragMove> moves, TimelineTime delta)
    {
        if (AllowClipOverlap) { return delta; }
        var forbidden = new List<(TimelineTime From, TimelineTime To)>();
        foreach (var (clip, source, target) in moves)
        {
            var duration = PlaceMovedClip(clip, TimelineTime.Zero).Duration;
            var track = target!.Value.Track;
            var others = track.Clips.Where(other => !Selection.Contains(other.Id) &&
                other.Duration > TimelineTime.Zero &&
                (track.Id != source.Track.Id || !other.Range.Overlaps(clip.Range)));
            if (duration <= TimelineTime.Zero) { continue; }
            forbidden.AddRange(others.Select(other => (
                Viewport.SnapAtOrBefore(other.Start - duration) - clip.Start,
                Viewport.SnapAtOrAfter(other.Range.End) - clip.Start)));
        }

        TimelineTime? minimum = Viewport.AllowNegativeTime ? null :
            Viewport.SnapAtOrAfter(TimelineTime.FromSeconds(Viewport.MinimumTime)) -
            moves.Min(static m => m.Clip.Start);
        return TimelineClipLimits.NearestFree(delta, forbidden, minimum);
    }

    TimelineTime LimitTrim(TimelineClip clip, TimelineTrack track, TimelineTime delta)
    {
        var shortest = Viewport.SnapToFrames && FrameRate.Numerator > 0 ? FrameRate.AtFrame(1) : new(1, 1000);
        var neighbours = AllowClipOverlap ? [] : track.Clips.Where(other => other.Id != clip.Id &&
            other.Duration > TimelineTime.Zero && !other.Range.Overlaps(clip.Range)).ToArray();
        return _trimEdge < 0 ? LimitTrimStart(clip, neighbours, shortest, delta) :
            LimitTrimEnd(clip, neighbours, shortest, delta);
    }

    TimelineTime LimitTrimStart(TimelineClip clip, TimelineClip[] neighbours, TimelineTime shortest,
        TimelineTime delta)
    {
        var lowest = neighbours.Where(other => other.Range.End <= clip.Start)
            .Select(other => Viewport.SnapAtOrAfter(other.Range.End))
            .Concat(Viewport.AllowNegativeTime ? [] :
                [Viewport.SnapAtOrAfter(TimelineTime.FromSeconds(Viewport.MinimumTime))])
            .Select(static time => (TimelineTime?)time).Max();
        return TimelineClipLimits.Clamp(clip.Start + delta, lowest,
            Viewport.SnapAtOrBefore(clip.Range.End - shortest), clip.Start) - clip.Start;
    }

    TimelineTime LimitTrimEnd(TimelineClip clip, TimelineClip[] neighbours, TimelineTime shortest, TimelineTime delta)
    {
        var highest = neighbours.Where(other => other.Start >= clip.Range.End)
            .Select(other => (TimelineTime?)Viewport.SnapAtOrBefore(other.Start)).Min();
        return TimelineClipLimits.Clamp(clip.Range.End + delta, Viewport.SnapAtOrAfter(clip.Start + shortest),
            highest, clip.Range.End) - clip.Range.End;
    }

    TimelineTime SnapClipDrag(Gui gui, TimelineDocument document, TimelineClip clip, TimelineTime delta)
    {
        var origin = _trimEdge > 0 ? clip.Range.End : clip.Start;
        var proposed = origin + delta;
        var bypass = gui.Input.IsKeyDown(KeyboardKey.LeftAlt) || gui.Input.IsKeyDown(KeyboardKey.RightAlt);
        var target = TimelineSnap.Nearest(proposed, SnapCandidates(document, proposed), _frameScale,
            SnapTolerance, bypass);
        var snapped = _trimEdge > 0 ? Viewport.Quantize(target) : Viewport.Place(target);
        var exactDelta = snapped - origin;
        if (_trimEdge == 0)
        {
            var earliest = AllClips(document.Tracks).Where(item => Selection.Contains(item.Id))
                .Select(static item => item.Start).DefaultIfEmpty(clip.Start).Min();
            exactDelta = Viewport.PlacementDelta(earliest, exactDelta);
            snapped = Viewport.Place(origin + exactDelta);
        }
        _snapGuide = snapped != proposed ? snapped.TotalSeconds : null;
        return exactDelta;
    }

    List<TimelineTime> SnapCandidates(TimelineDocument document, TimelineTime proposed)
    {
        var candidates = new List<TimelineTime>();
        candidates.Add(PlayheadTime);
        candidates.AddRange(document.Markers.Select(static marker => marker.Time));
        foreach (var other in AllClips(document.Tracks))
        {
            if (Selection.Contains(other.Id))
            {
                continue;
            }

            candidates.Add(other.Start);
            candidates.Add(other.Range.End);
        }
        if (double.IsFinite(GridInterval) && GridInterval > 0)
        {
            candidates.Add(TimelineTime.FromSeconds(Math.Round(proposed.TotalSeconds / GridInterval) * GridInterval));
        }

        return candidates;
    }

    void CommitClipDrag()
    {
        var clip = _dragClip;
        _dragClip = null;
        _snapGuide = null;
        if (clip is null || (_dragExactDelta == TimelineTime.Zero && _dragRowDelta == 0))
        {
            return;
        }

        TryEdit(document => ClipDragCandidate(document, clip));
    }

    TimelineDocument ClipDragCandidate(TimelineDocument document, TimelineClip clip)
    {
        var delta = _dragExactDelta;
        var ids = Selection.ToHashSet();
        return _slipDrag ? TimelineEdits.Slip(document, ids, delta) : _trimEdge switch
        {
            -1 => TimelineEdits.TrimStart(document, [clip.Id], clip.Start + delta),
            1 => TimelineEdits.TrimEnd(document, [clip.Id], clip.Duration + delta),
            _ when _dragRowDelta != 0 => PlaceClips(MoveDragAcrossTracks(document, delta), ids),
            _ => PlaceClips(TimelineEdits.Move(document, ids, delta), ids)
        };
    }

    TimelineClip PlaceMovedClip(TimelineClip clip, TimelineTime delta)
    {
        var start = Viewport.Place(clip.Start + delta);
        var duration = Viewport.Quantize(clip.Duration);
        if (duration == TimelineTime.Zero && clip.Duration > TimelineTime.Zero && FrameRate.Numerator > 0)
        {
            duration = FrameRate.AtFrame(1);
        }
        return duration == clip.Duration ? clip with { Start = start } : clip with
        {
            Start = start,
            Duration = duration,
            FadeIn = clip.FadeIn > duration ? duration : clip.FadeIn,
            FadeOut = clip.FadeOut > duration ? duration : clip.FadeOut,
            BlendEnvelope = null
        };
    }

    TimelineDocument PlaceClips(TimelineDocument document, IReadOnlySet<Guid> ids)
    {
        if (!Viewport.SnapToFrames) { return document; }
        var tracks = PlaceTracks(document.Tracks, ids);
        return tracks == document.Tracks ? document : document with { Tracks = tracks };
    }

    ImmutableArray<TimelineTrack> PlaceTracks(ImmutableArray<TimelineTrack> tracks, IReadOnlySet<Guid> ids)
    {
        var result = tracks;
        for (var row = 0; row < tracks.Length; row++)
        {
            var track = tracks[row];
            var clips = track.Clips;
            for (var index = 0; index < clips.Length; index++)
            {
                var clip = clips[index];
                if (!ids.Contains(clip.Id)) { continue; }
                var placed = PlaceMovedClip(clip, TimelineTime.Zero);
                if (placed != clip) { clips = clips.SetItem(index, placed); }
            }
            var children = PlaceTracks(track.Children, ids);
            if (clips != track.Clips || children != track.Children)
            {
                result = result.SetItem(row, track with { Clips = clips, Children = children });
            }
        }
        return result;
    }

    IEnumerable<TimelineTrack> ExpandedTracks(IEnumerable<TimelineTrack> tracks)
    {
        foreach (var track in tracks)
        {
            yield return track;
            if (CollapsedTracks.Contains(track.Id))
            {
                continue;
            }

            foreach (var child in ExpandedTracks(track.Children))
            {
                yield return child;
            }
        }
    }

    TimelineDocument MoveDragAcrossTracks(TimelineDocument document, TimelineTime delta)
    {
        if (_dragRows.Length != Selection.Count)
        {
            throw new ArgumentException("Expand all selected tracks before moving clips between tracks.");
        }

        foreach (var group in _dragRows.GroupBy(static item => item.Row))
        {
            var target = group.Key + _dragRowDelta;
            if (target < 0 || target >= _dragTrackIds.Length)
            {
                throw new ArgumentException("The selected clips would move outside the available tracks.");
            }

            document = TimelineClipboard.MoveToTrack(document, group.Select(static item => item.Id),
                _dragTrackIds[target], delta);
        }

        return document;
    }
}
