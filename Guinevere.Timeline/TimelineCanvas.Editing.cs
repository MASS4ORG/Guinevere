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
    Guid? _selectionAnchor;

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
