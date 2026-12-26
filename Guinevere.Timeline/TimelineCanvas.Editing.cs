using System.Collections.Immutable;
using JetBrains.Annotations;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Chooses the source or placement operation performed by a clip drag.</summary>
[PublicAPI]
public enum TimelineClipTool
{
    /// <summary>Moves clips or trims their edges.</summary>
    Move,
    /// <summary>Adjusts source time without changing clip placement or duration.</summary>
    Slip
}

/// <summary>Commands sent to the host transport.</summary>
public enum TimelineTransportRequest
{
    /// <summary>Toggles playback.</summary>
    PlayPause,
    /// <summary>Stops playback.</summary>
    Stop
}

/// <summary>Provides timeline canvas editing behavior.</summary>
public sealed partial class TimelineCanvas
{
    TimelineTime _dragExactDelta;
    Guid? _selectionAnchor;
    int _trimEdge;
    double? _snapGuide;
    bool _slipDrag;
    int _dragRowDelta;
    Guid[] _dragTrackIds = [];
    (Guid Id, int Row)[] _dragRows = [];

    /// <summary>Gets or sets the tool captured when a clip drag starts.</summary>
    [PublicAPI]
    public TimelineClipTool ClipTool { get; set; }

    /// <summary>Gets or sets the frame rate used for stepping and snapping.</summary>
    [PublicAPI]
    public TimelineFrameRate FrameRate
    {
        get => Viewport.FrameRate;
        set => Viewport.FrameRate = value;
    }
    /// <summary>Gets or sets the optional additional grid interval in seconds.</summary>
    public double GridInterval { get; set; } = 1;
    /// <summary>Gets or sets the snap distance in logical pixels.</summary>
    public double SnapTolerance { get; set; } = 6;
    /// <summary>Gets or sets whether overlapping clips may remain on the same track.</summary>
    [PublicAPI]
    public bool AllowClipOverlap { get; set; } = true;
    /// <summary>Receives transport requests from keyboard commands.</summary>
    public Action<TimelineTransportRequest>? TransportRequested { get; set; }
    /// <summary>Receives a description when an edit is rejected.</summary>
    public Action<string>? EditRejected { get; set; }
    /// <summary>Gets the most recent rejected edit, or null after a successful edit.</summary>
    public string? EditError { get; private set; }
    /// <summary>Gets or sets whether the viewport follows external playback.</summary>
    public bool FollowPlayhead { get; set; }
    /// <summary>Gets or sets the fraction of visible width reserved ahead of the playhead.</summary>
    public double FollowLookahead { get; set; } = 0.2;

    void SelectClip(Gui gui, Guid id, TimelineDocument document)
    {
        _selectedMarker = null;
        _selectedRegion = null;
        var control = gui.Input.IsKeyDown(KeyboardKey.LeftControl) || gui.Input.IsKeyDown(KeyboardKey.RightControl);
        var shift = gui.Input.IsKeyDown(KeyboardKey.LeftShift) || gui.Input.IsKeyDown(KeyboardKey.RightShift);
        var ids = AllClips(document.Tracks).Select(static clip => clip.Id).ToArray();
        if (shift && _selectionAnchor is { } anchor && SelectRange(ids, anchor, id, control))
        {
            SelectClipGroup(document, id);
            return;
        }
        if (control)
        {
            if (!Selection.Remove(id))
            {
                Selection.Add(id);
            }
        }
        else if (!Selection.Contains(id))
        {
            Selection.Clear();
            Selection.Add(id);
        }
        _selectionAnchor = id;
        SelectClipGroup(document, id);
    }

    void SelectClipGroup(TimelineDocument document, Guid id)
    {
        var group = AllClips(document.Tracks).FirstOrDefault(clip => clip.Id == id)?.GroupId;
        if (group is { } groupId)
        {
            var members = AllClips(document.Tracks).Where(clip => clip.GroupId == groupId)
                .Select(static clip => clip.Id).ToArray();
            if (Selection.Contains(id)) { Selection.UnionWith(members); }
            else { Selection.ExceptWith(members); }
        }
    }

    bool SelectRange(Guid[] ids, Guid anchor, Guid id, bool additive)
    {
        var first = Array.IndexOf(ids, anchor);
        var last = Array.IndexOf(ids, id);
        if (first < 0 || last < 0)
        {
            return false;
        }
        if (!additive)
        {
            Selection.Clear();
        }
        for (var i = Math.Min(first, last); i <= Math.Max(first, last); i++)
        {
            Selection.Add(ids[i]);
        }
        return true;
    }

    static IEnumerable<TimelineClip> AllClips(IEnumerable<TimelineTrack> tracks)
    {
        foreach (var track in tracks)
        {
            foreach (var clip in track.Clips)
            {
                yield return clip;
            }

            foreach (var clip in AllClips(track.Children))
            {
                yield return clip;
            }
        }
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
        var tracks = ExpandedTracks(History!.Document.Tracks).ToArray();
        _dragTrackIds = [.. tracks.Select(static track => track.Id)];
        _dragRows = [.. tracks.SelectMany((track, row) => track.Clips
            .Where(item => Selection.Contains(item.Id)).Select(item => (item.Id, row)))];
        var origin = canvas.ScreenToLocal(e.Origin).X - canvas.Rect.Position.X - HeaderWidth;
        var time = _frameStart + origin / _frameScale;
        var edge = 6 / _frameScale;
        _trimEdge = _slipDrag ? 0 : Math.Abs(time - clip.Start.TotalSeconds) <= edge ? -1 :
            Math.Abs(time - clip.Range.End.TotalSeconds) <= edge ? 1 : 0;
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
        if (_slipDrag)
        {
            _dragExactDelta = Viewport.Quantize(delta);
            _dragDelta = _dragExactDelta.TotalSeconds;
            _snapGuide = null;
            gui.RequestFrame();
            return;
        }

        _dragRowDelta = _trimEdge == 0 ? checked((int)Math.Round(movement.Y / TrackHeight)) : 0;
        _dragExactDelta = SnapClipDrag(gui, document, clip, delta);
        _dragDelta = _dragExactDelta.TotalSeconds;
        if (!AllowClipOverlap && e is not DragEndEvent && !CanPreviewClipDrag(document, clip))
        {
            _snapGuide = null;
            gui.RequestCursor(PointerCursor.NotAllowed);
        }
        gui.RequestFrame();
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

    bool CanPreviewClipDrag(TimelineDocument document, TimelineClip clip)
    {
        try
        {
            RejectNewOverlaps(document, ClipDragCandidate(document, clip));
            return true;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or OverflowException)
        {
            return false;
        }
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

    bool TryEdit(Func<TimelineDocument, TimelineDocument> edit)
    {
        if (History is not { } history)
        {
            return false;
        }

        return TryCommand(() => history.Execute(document =>
        {
            var next = edit(document);
            if (!AllowClipOverlap)
            {
                RejectNewOverlaps(document, next);
            }

            return next;
        }));
    }

    static void RejectNewOverlaps(TimelineDocument before, TimelineDocument after)
    {
        var previous = TrackOverlaps(before.Tracks);
        var next = TrackOverlaps(after.Tracks);
        if (next.Except(previous).Any())
        {
            throw new ArgumentException("The edit would overlap clips on the same track.");
        }
    }

    static HashSet<(Guid Track, Guid First, Guid Second)> TrackOverlaps(IEnumerable<TimelineTrack> tracks)
    {
        var overlaps = new HashSet<(Guid, Guid, Guid)>();
        foreach (var track in tracks)
        {
            var clips = track.Clips.Where(static clip => clip.Duration > TimelineTime.Zero)
                .OrderBy(static clip => clip.Start).ToArray();
            for (var i = 0; i < clips.Length; i++)
            {
                for (var j = i + 1; j < clips.Length && clips[j].Start < clips[i].Range.End; j++)
                {
                    var first = clips[i].Id.CompareTo(clips[j].Id) <= 0 ? clips[i].Id : clips[j].Id;
                    var second = first == clips[i].Id ? clips[j].Id : clips[i].Id;
                    overlaps.Add((track.Id, first, second));
                }
            }

            overlaps.UnionWith(TrackOverlaps(track.Children));
        }

        return overlaps;
    }

    bool HandleTransportKey(KeyboardKey key)
    {
        switch (key)
        {
            case KeyboardKey.Space: TransportRequested?.Invoke(TimelineTransportRequest.PlayPause); break;
            case KeyboardKey.S: TransportRequested?.Invoke(TimelineTransportRequest.Stop); break;
            case KeyboardKey.Home: Viewport.SetView(0, Viewport.PixelsPerSecond); break;
            case KeyboardKey.Left: return RequestFrameStep(-1);
            case KeyboardKey.Right: return RequestFrameStep(1);
            default: return false;
        }

        return true;
    }

    bool RequestFrameStep(int direction)
    {
        if (FrameRate.Numerator <= 0 || FrameRate.Denominator <= 0)
        {
            return false;
        }

        RequestScrub(Viewport.Place(PlayheadTime + FrameRate.AtFrame(direction)));
        return true;
    }
}
