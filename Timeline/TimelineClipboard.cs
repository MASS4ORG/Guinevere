using System.Collections.Immutable;

namespace MASS4.Timeline;

/// <summary>An immutable snapshot of clips for reuse in a timeline.</summary>
public sealed class TimelineClipboard
{
    readonly ImmutableArray<TimelineClip> clips;
    readonly ImmutableArray<Guid> trackIds;

    TimelineClipboard(ImmutableArray<TimelineClip> clips, ImmutableArray<Guid> trackIds)
    {
        this.clips = clips;
        this.trackIds = trackIds;
    }

    /// <summary>Gets the captured clips in document order.</summary>
    public ImmutableArray<TimelineClip> Clips => clips;
    /// <summary>Gets the earliest captured start, or zero for an empty clipboard.</summary>
    public TimelineTime Origin => clips.IsEmpty ? TimelineTime.Zero : clips.Min(static clip => clip.Start);

    /// <summary>Captures selected clips in document order, including clips on locked tracks.</summary>
    public static TimelineClipboard Copy(TimelineDocument document, IEnumerable<Guid> ids)
    {
        TimelineValidation.Validate(document);
        ArgumentNullException.ThrowIfNull(ids);
        var remaining = ids.ToHashSet();
        var clips = ImmutableArray.CreateBuilder<TimelineClip>();
        var trackIds = ImmutableArray.CreateBuilder<Guid>();
        Collect(document.Tracks, remaining, clips, trackIds);
        if (remaining.Count > 0)
        {
            throw new ArgumentException("A selected clip does not exist.", nameof(ids));
        }

        return new TimelineClipboard(clips.ToImmutable(), trackIds.ToImmutable());
    }

    /// <summary>Pastes copies onto their captured tracks with an exact time offset.</summary>
    public TimelineDocument Paste(TimelineDocument document, TimelineTime delta)
    {
        TimelineValidation.Validate(document);
        var result = document;
        for (var i = 0; i < clips.Length; i++)
        {
            var clip = clips[i] with { Id = Guid.NewGuid(), Start = clips[i].Start + delta };
            result = Insert(result, trackIds[i], [clip]);
        }

        return result;
    }

    /// <summary>Pastes copies onto a track with fresh identities and an exact time offset.</summary>
    public TimelineDocument Paste(TimelineDocument document, Guid trackId, TimelineTime delta) =>
        Insert(document, trackId, [.. clips.Select(clip => clip with
        {
            Id = Guid.NewGuid(), Start = clip.Start + delta
        })]);

    /// <summary>Moves selected clips to a track with an exact time offset and preserved identities.</summary>
    public static TimelineDocument MoveToTrack(TimelineDocument document, IEnumerable<Guid> ids, Guid trackId,
        TimelineTime delta)
    {
        var clipboard = Copy(document, ids);
        var remaining = TimelineEdits.Delete(document, clipboard.clips.Select(clip => clip.Id));
        return Insert(remaining, trackId, [.. clipboard.clips.Select(clip => clip with { Start = clip.Start + delta })]);
    }

    static void Collect(ImmutableArray<TimelineTrack> tracks, HashSet<Guid> remaining,
        ImmutableArray<TimelineClip>.Builder clips, ImmutableArray<Guid>.Builder trackIds)
    {
        foreach (var track in tracks)
        {
            foreach (var clip in track.Clips)
            {
                if (remaining.Remove(clip.Id))
                {
                    clips.Add(clip);
                    trackIds.Add(track.Id);
                }
            }

            Collect(track.Children, remaining, clips, trackIds);
        }
    }

    static TimelineDocument Insert(TimelineDocument document, Guid trackId, ImmutableArray<TimelineClip> clips)
    {
        TimelineValidation.Validate(document);
        var found = false;
        var tracks = document.Tracks.Select(track => InsertTrack(track, trackId, clips, false, ref found))
            .ToImmutableArray();
        if (!found)
        {
            throw new ArgumentException("The destination track does not exist.", nameof(trackId));
        }

        var result = document with { Tracks = tracks };
        TimelineValidation.Validate(result);
        return result;
    }

    static TimelineTrack InsertTrack(TimelineTrack track, Guid trackId, ImmutableArray<TimelineClip> clips,
        bool locked, ref bool found)
    {
        locked |= track.IsLocked;
        if (track.Id == trackId)
        {
            if (locked)
            {
                throw new InvalidOperationException("The destination track is locked.");
            }

            found = true;
            return track with { Clips = track.Clips.AddRange(clips) };
        }

        var children = ImmutableArray.CreateBuilder<TimelineTrack>(track.Children.Length);
        foreach (var child in track.Children)
        {
            children.Add(InsertTrack(child, trackId, clips, locked, ref found));
        }

        return track with { Children = children.ToImmutable() };
    }
}
