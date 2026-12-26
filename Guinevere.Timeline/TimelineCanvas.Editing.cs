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
    public TimelineFrameRate FrameRate { get; set; } = new(30);
    /// <summary>Gets or sets the optional additional grid interval in seconds.</summary>
    public double GridInterval { get; set; } = 1;
    /// <summary>Gets or sets the snap distance in logical pixels.</summary>
    public double SnapTolerance { get; set; } = 6;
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

        var delta = (canvas.ScreenToLocal(e.Position).X - canvas.ScreenToLocal(e.Origin).X) / _frameScale;
        if (_slipDrag)
        {
            _dragExactDelta = TimelineTime.FromSeconds(delta);
            _dragDelta = delta;
            _snapGuide = null;
            gui.RequestFrame();
            return;
        }

        _dragRowDelta = _trimEdge == 0 ? checked((int)Math.Round(
            (canvas.ScreenToLocal(e.Position).Y - canvas.ScreenToLocal(e.Origin).Y) / TrackHeight)) : 0;
        var origin = _trimEdge > 0 ? clip.Range.End : clip.Start;
        var proposed = origin + TimelineTime.FromSeconds(delta);
        var candidates = SnapCandidates(document, proposed);
        var bypass = gui.Input.IsKeyDown(KeyboardKey.LeftAlt) || gui.Input.IsKeyDown(KeyboardKey.RightAlt);
        var snapped = TimelineSnap.Nearest(proposed, candidates, _frameScale, SnapTolerance, bypass);
        _snapGuide = !bypass && snapped != proposed ? snapped.TotalSeconds : null;
        _dragExactDelta = snapped - origin;
        _dragDelta = _dragExactDelta.TotalSeconds;
        gui.RequestFrame();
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
        if (FrameRate.Numerator > 0 && FrameRate.Denominator > 0)
        {
            var step = (double)FrameRate.Denominator / FrameRate.Numerator;
            candidates.Add(FrameRate.AtFrame(checked((long)Math.Round(proposed.TotalSeconds / step))));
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

        var delta = _dragExactDelta;
        var ids = Selection.ToArray();
        TryEdit(document => _slipDrag ? TimelineEdits.Slip(document, ids, delta) : _trimEdge switch
        {
            -1 => TimelineEdits.TrimStart(document, [clip.Id], clip.Start + delta),
            1 => TimelineEdits.TrimEnd(document, [clip.Id], clip.Duration + delta),
            _ when _dragRowDelta != 0 => MoveDragAcrossTracks(document, delta),
            _ => TimelineEdits.Move(document, ids, delta)
        });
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

        return TryCommand(() => history.Execute(edit));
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

        RequestScrub(PlayheadTime + FrameRate.AtFrame(direction));
        return true;
    }
}
