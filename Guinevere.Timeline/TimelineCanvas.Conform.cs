using System.Collections.Immutable;
using JetBrains.Annotations;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Moves existing content onto the frame grid.</summary>
public sealed partial class TimelineCanvas
{
    /// <summary>
    /// Snaps every clip edge, marker and region to the current frame rate in one undoable edit, including locked
    /// tracks. Returns false when frame snapping is off or nothing needed to move.
    /// </summary>
    [PublicAPI]
    public bool ConformToFrames()
    {
        if (!Viewport.SnapToFrames || !HasFrameRate || History is not { } history) { return false; }
        var before = history.Document;
        return TryCommand(() => history.Execute(Conform)) && !ReferenceEquals(before, history.Document);
    }

    TimelineDocument Conform(TimelineDocument document)
    {
        var tracks = ConformTracks(document.Tracks);
        var markers = Replace(document.Markers, marker =>
        {
            var time = Viewport.Place(marker.Time);
            return time == marker.Time ? marker : marker with { Time = time };
        });
        var regions = Replace(document.Regions, region =>
        {
            var (start, end) = ConformRange(region.Range.Start, region.Range.End);
            var range = new TimelineRange(start, end - start);
            return range == region.Range ? region : region with { Range = range };
        });
        return tracks == document.Tracks && markers == document.Markers && regions == document.Regions
            ? document
            : document with { Tracks = tracks, Markers = markers, Regions = regions };
    }

    static ImmutableArray<T> Replace<T>(ImmutableArray<T> items, Func<T, T> change) where T : class
    {
        var result = items;
        for (var i = 0; i < items.Length; i++)
        {
            var next = change(items[i]);
            if (!ReferenceEquals(next, items[i])) { result = result.SetItem(i, next); }
        }

        return result;
    }

    ImmutableArray<TimelineTrack> ConformTracks(ImmutableArray<TimelineTrack> tracks) => Replace(tracks, track =>
    {
        var placed = ConformClips(track.Clips);
        var clips = Replace(track.Clips, clip => placed[clip.Id]);
        var children = ConformTracks(track.Children);
        return clips == track.Clips && children == track.Children
            ? track
            : track with { Clips = clips, Children = children };
    });

    // Edges round independently so neighbours stay adjacent; a clip never starts before one that preceded it ends.
    Dictionary<Guid, TimelineClip> ConformClips(ImmutableArray<TimelineClip> clips)
    {
        var placed = new Dictionary<Guid, TimelineClip>();
        var done = new List<(TimelineTime Before, TimelineTime After)>();
        foreach (var clip in clips.OrderBy(static clip => clip.Start))
        {
            var (start, end) = ConformRange(clip.Start, clip.Range.End);
            var earlier = done.Where(item => item.Before <= clip.Start).Select(static item => item.After)
                .DefaultIfEmpty(start).Max();
            if (earlier > start)
            {
                start = earlier;
                if (end <= start && clip.Duration > TimelineTime.Zero) { end = start + FrameRate.AtFrame(1); }
            }
            var next = Resize(clip, start, end - start);
            done.Add((clip.Range.End, next.Range.End));
            placed[clip.Id] = next;
        }

        return placed;
    }

    (TimelineTime Start, TimelineTime End) ConformRange(TimelineTime start, TimelineTime end)
    {
        var first = Viewport.Place(start);
        var last = Viewport.Place(end);
        if (end > start && last <= first) { last = first + FrameRate.AtFrame(1); }
        return (first, last);
    }

    static TimelineClip Resize(TimelineClip clip, TimelineTime start, TimelineTime duration)
    {
        if (duration == clip.Duration) { return start == clip.Start ? clip : clip with { Start = start }; }
        return clip with
        {
            Start = start,
            Duration = duration,
            FadeIn = clip.FadeIn > duration ? duration : clip.FadeIn,
            FadeOut = clip.FadeOut > duration ? duration : clip.FadeOut,
            BlendEnvelope = null
        };
    }
}
