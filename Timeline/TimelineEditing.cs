using System.Collections.Immutable;

namespace MASS4.Timeline;

/// <summary>Validates a proposed document before an edit is committed.</summary>
public interface ITimelineEditPolicy
{
    /// <summary>Throws when the proposed edit is not allowed.</summary>
    void Validate(TimelineDocument before, TimelineDocument after);
}

/// <summary>Stores atomic document edits and reversible history.</summary>
public sealed class TimelineHistory(TimelineDocument document, ITimelineEditPolicy? policy = null)
{
    readonly Stack<TimelineDocument> undo = new();
    readonly Stack<TimelineDocument> redo = new();
    /// <summary>Gets the current immutable document.</summary>
    public TimelineDocument Document { get; private set; } = ValidateInitial(document);
    static TimelineDocument ValidateInitial(TimelineDocument document)
    {
        TimelineValidation.Validate(document);
        return document;
    }
    /// <summary>Gets whether an edit can be undone.</summary>
    public bool CanUndo => undo.Count > 0;
    /// <summary>Gets whether an edit can be redone.</summary>
    public bool CanRedo => redo.Count > 0;
    /// <summary>Validates and commits an edit as a single history entry.</summary>
    public void Execute(Func<TimelineDocument, TimelineDocument> edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        var next = edit(Document) ?? throw new InvalidOperationException("An edit must return a document.");
        if (ReferenceEquals(next, Document))
        {
            return;
        }

        TimelineValidation.Validate(next);
        policy?.Validate(Document, next);
        undo.Push(Document);
        Document = next;
        redo.Clear();
    }
    /// <summary>Restores the previous document.</summary>
    public bool Undo()
    {
        if (!undo.TryPop(out var previous))
        {
            return false;
        }

        redo.Push(Document);
        Document = previous;
        return true;
    }
    /// <summary>Restores the next document.</summary>
    public bool Redo()
    {
        if (!redo.TryPop(out var next))
        {
            return false;
        }

        undo.Push(Document);
        Document = next;
        return true;
    }
}

/// <summary>Checks structural and time invariants in a document.</summary>
public static class TimelineValidation
{
    /// <summary>Throws if identities, collections, or clip values are invalid.</summary>
    public static void Validate(TimelineDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var ids = new HashSet<Guid>();
        if (document.Tracks.IsDefault || document.Markers.IsDefault || document.Regions.IsDefault)
        {
            throw new ArgumentException("Collections must be initialized.");
        }

        CheckMarkers(document.Markers, ids);
        CheckRegions(document.Regions, ids);
        foreach (var track in document.Tracks)
        {
            CheckTrack(track, ids, 0);
        }
    }
    static void CheckMarkers(ImmutableArray<TimelineMarker> markers, HashSet<Guid> ids)
    {
        foreach (var marker in markers)
        {
            if (marker is null || marker.Name is null)
            {
                throw new ArgumentException("Invalid marker.");
            }

            Add(ids, marker.Id);
        }
    }
    static void CheckRegions(ImmutableArray<TimelineRegion> regions, HashSet<Guid> ids)
    {
        foreach (var region in regions)
        {
            if (region is null || region.Name is null || !Enum.IsDefined(region.Kind))
            {
                throw new ArgumentException("Invalid region.");
            }

            Add(ids, region.Id);
            _ = new TimelineRange(region.Range.Start, region.Range.Duration);
        }
    }
    static void Add(HashSet<Guid> ids, Guid id)
    {
        if (id == Guid.Empty || !ids.Add(id))
        {
            throw new ArgumentException("Identities must be nonempty and unique.");
        }
    }
    static void CheckTrack(TimelineTrack track, HashSet<Guid> ids, int depth)
    {
        if (track is null || track.Name is null || depth > 64)
        {
            throw new ArgumentException("Invalid track nesting.");
        }

        Add(ids, track.Id);
        if (track.Clips.IsDefault || track.Children.IsDefault)
        {
            throw new ArgumentException("Collections must be initialized.");
        }

        foreach (var clip in track.Clips)
        {
            CheckClip(clip, ids);
        }
        foreach (var child in track.Children)
        {
            CheckTrack(child, ids, depth + 1);
        }
    }
    static void CheckClip(TimelineClip clip, HashSet<Guid> ids)
    {
        if (clip is null || clip.Name is null)
        {
            throw new ArgumentException("Null clip.");
        }

        Add(ids, clip.Id);
        if (InvalidTiming(clip) || InvalidPlayback(clip))
        {
            throw new ArgumentException("Invalid clip timing or weight.");
        }

        _ = clip.Range;
    }
    static bool InvalidTiming(TimelineClip clip) =>
        clip.Duration < TimelineTime.Zero || clip.FadeIn < TimelineTime.Zero || clip.FadeOut < TimelineTime.Zero ||
        clip.FadeIn > clip.Duration || clip.FadeOut > clip.Duration || InvalidEnvelope(clip);
    static bool InvalidEnvelope(TimelineClip clip) => clip.BlendEnvelope is { } envelope &&
        (envelope.Offset < TimelineTime.Zero || envelope.Duration < TimelineTime.Zero ||
         InvalidEnvelopeFades(envelope) ||
         envelope.Offset > envelope.Duration || clip.Duration > envelope.Duration - envelope.Offset);
    static bool InvalidEnvelopeFades(TimelineBlendEnvelope envelope) =>
        envelope.FadeIn < TimelineTime.Zero || envelope.FadeOut < TimelineTime.Zero ||
        envelope.FadeIn > envelope.Duration || envelope.FadeOut > envelope.Duration;
    static bool InvalidPlayback(TimelineClip clip) =>
        !double.IsFinite(clip.PlaybackRate) || !double.IsFinite(clip.Weight) || clip.Weight < 0 ||
        clip.PlaybackRateDenominator <= 0;
}

/// <summary>Provides immutable operations on selected clips.</summary>
public static class TimelineEdits
{
    /// <summary>Moves selected clips by an exact time delta.</summary>
    public static TimelineDocument Move(TimelineDocument document, IEnumerable<Guid> ids, TimelineTime delta) =>
        Change(document, ids, clip => [clip with { Start = clip.Start + delta }]);
    /// <summary>Shifts selected source offsets without changing their timeline ranges.</summary>
    public static TimelineDocument Slip(TimelineDocument document, IEnumerable<Guid> ids, TimelineTime delta) =>
        Change(document, ids, clip => [clip with { SourceOffset = clip.SourceOffset + delta }]);
    /// <summary>Deletes selected clips.</summary>
    public static TimelineDocument Delete(TimelineDocument document, IEnumerable<Guid> ids) => Change(document, ids,
        static _ => []);
    /// <summary>Moves clips starting at or after a position on selected tracks.</summary>
    public static TimelineDocument Ripple(TimelineDocument document, IEnumerable<Guid> trackIds, TimelineTime from,
        TimelineTime delta)
    {
        var tracks = trackIds.ToHashSet();
        var clips = new List<Guid>();
        Collect(document.Tracks, tracks, from, clips);
        return tracks.Count > 0
            ? throw new ArgumentException("A selected track does not exist.", nameof(trackIds))
            : Move(document, clips, delta);
    }
    static void Collect(ImmutableArray<TimelineTrack> tracks, HashSet<Guid> selected, TimelineTime from,
        List<Guid> clips)
    {
        foreach (var track in tracks)
        {
            if (selected.Remove(track.Id))
            {
                clips.AddRange(track.Clips.Where(c => c.Start >= from).Select(c => c.Id));
            }

            Collect(track.Children, selected, from, clips);
        }
    }
    /// <summary>Moves a marker to a new position.</summary>
    public static TimelineDocument MoveMarker(TimelineDocument document, Guid id, TimelineTime time)
    {
        var index = -1;
        for (var i = 0; i < document.Markers.Length; i++)
        {
            if (document.Markers[i].Id == id) { index = i; break; }
        }

        return index < 0
            ? throw new ArgumentException("Marker does not exist.", nameof(id))
            : (document with
            {
                Markers = document.Markers.SetItem(index, document.Markers[index] with
                {
                    Time =
                time
                })
            });
    }
    /// <summary>Duplicates selected clips at a time offset with fresh identities.</summary>
    public static TimelineDocument Duplicate(TimelineDocument document, IEnumerable<Guid> ids, TimelineTime delta) =>
        Change(document, ids, clip => [clip, clip with { Id = Guid.NewGuid(), Start = clip.Start + delta }]);
    /// <summary>Sets visible clip fades and replaces any retained split envelope.</summary>
    public static TimelineDocument SetFades(TimelineDocument document, IEnumerable<Guid> ids, TimelineTime fadeIn,
        TimelineTime fadeOut) => Change(document, ids, clip =>
        {
            if (fadeIn < TimelineTime.Zero || fadeOut < TimelineTime.Zero || fadeIn > clip.Duration ||
                fadeOut > clip.Duration)
            {
                throw new ArgumentOutOfRangeException(nameof(fadeIn));
            }

            return [clip with { FadeIn = fadeIn, FadeOut = fadeOut, BlendEnvelope = null }];
        });
    /// <summary>Sets clip duration, clamps fades, and resets any retained split envelope.</summary>
    public static TimelineDocument TrimEnd(TimelineDocument document, IEnumerable<Guid> ids, TimelineTime duration)
    {
        if (duration < TimelineTime.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration));
        }
        return Change(document, ids, clip => [duration == clip.Duration ? clip : clip with
        {
            Duration = duration, FadeIn = Min(clip.FadeIn, duration), FadeOut = Min(clip.FadeOut, duration),
            BlendEnvelope = null
        }]);
    }
    /// <summary>Moves starts, preserves ends and source mapping, and resets any retained split envelope.</summary>
    public static TimelineDocument TrimStart(TimelineDocument document, IEnumerable<Guid> ids, TimelineTime start) =>
        Change(document, ids, clip =>
        {
            if (start == clip.Start)
            {
                return [clip];
            }

            var duration = clip.Range.End - start;
            return duration < TimelineTime.Zero
                ? throw new ArgumentOutOfRangeException(nameof(start))
                : [clip with { Start = start, Duration = duration, SourceOffset = clip.MapSourceTime(start),
                FadeIn = Min(clip.FadeIn, duration), FadeOut = Min(clip.FadeOut, duration), BlendEnvelope = null }];
        });
    /// <summary>Splits selected clips at a timeline position.</summary>
    public static TimelineDocument Split(TimelineDocument document, IEnumerable<Guid> ids, TimelineTime at) =>
        Change(document, ids, clip =>
        {
            if (at <= clip.Start || at >= clip.Range.End)
            {
                throw new ArgumentOutOfRangeException(nameof(at));
            }

            var left = at - clip.Start;
            var envelope = clip.BlendEnvelope ?? new TimelineBlendEnvelope(TimelineTime.Zero, clip.Duration,
                clip.FadeIn, clip.FadeOut);
            return [clip with { Duration = left, FadeIn = Min(clip.FadeIn, left), FadeOut = TimelineTime.Zero,
                    BlendEnvelope = envelope },
                clip with { Id = Guid.NewGuid(), Start = at, Duration = clip.Duration - left,
                    SourceOffset = clip.MapSourceTime(at), FadeIn = TimelineTime.Zero,
                    FadeOut = Min(clip.FadeOut, clip.Duration - left),
                    BlendEnvelope = envelope with { Offset = envelope.Offset + left } }];
        });
    static TimelineTime Min(TimelineTime a, TimelineTime b) => a < b ? a : b;
    static TimelineDocument Change(TimelineDocument document, IEnumerable<Guid> ids, Func<TimelineClip,
        ImmutableArray<TimelineClip>> change)
    {
        var remaining = ids.ToHashSet();
        var tracks = document.Tracks.Select(track => ChangeTrack(track, remaining, change, false)).ToImmutableArray();
        return remaining.Count > 0
            ? throw new ArgumentException("A selected clip does not exist.", nameof(ids))
            : tracks.SequenceEqual(document.Tracks) ? document : document with { Tracks = tracks };
    }
    static TimelineTrack ChangeTrack(TimelineTrack track, HashSet<Guid> remaining, Func<TimelineClip,
        ImmutableArray<TimelineClip>> change, bool locked)
    {
        locked |= track.IsLocked;
        var clips = ImmutableArray.CreateBuilder<TimelineClip>();
        foreach (var clip in track.Clips)
        {
            if (!remaining.Remove(clip.Id)) { clips.Add(clip); continue; }
            if (locked)
            {
                throw new InvalidOperationException("The selected clip is on a locked track.");
            }

            clips.AddRange(change(clip));
        }
        var nextClips = clips.ToImmutable();
        var nextChildren = track.Children.Select(child => ChangeTrack(child, remaining, change, locked))
            .ToImmutableArray();
        return nextClips.SequenceEqual(track.Clips) && nextChildren.SequenceEqual(track.Children) ? track : track with
        {
            Clips = nextClips,
            Children = nextChildren
        };
    }
}
