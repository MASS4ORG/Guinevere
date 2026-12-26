using System.Collections.Immutable;

namespace MASS4.Timeline;

/// <summary>Indexes an immutable snapshot of clips for exact-time visibility queries.</summary>
/// <remarks>Queries prune a start-sorted max-end tree, then return matches in document order.</remarks>
public sealed class TimelineClipIndex
{
    readonly Entry[] entries;
    readonly TimelineTime[] maxEnds;
    readonly int leafBase;

    /// <summary>Creates an index over the supplied clip references.</summary>
    /// <param name="clips">Clips in their document order.</param>
    /// <exception cref="ArgumentNullException">The collection or a clip is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A clip has a negative duration.</exception>
    public TimelineClipIndex(IEnumerable<TimelineClip> clips)
    {
        ArgumentNullException.ThrowIfNull(clips);
        entries = CreateEntries(clips);
        (leafBase, maxEnds) = CreateTree(entries);
    }

    static Entry[] CreateEntries(IEnumerable<TimelineClip> clips)
    {
        var documentEntries = new List<Entry>();
        foreach (var clip in clips)
        {
            ArgumentNullException.ThrowIfNull(clip);
            ArgumentOutOfRangeException.ThrowIfLessThan(clip.Duration, TimelineTime.Zero, nameof(clips));
            documentEntries.Add(new Entry(clip, clip.Start, clip.Start + clip.Duration, documentEntries.Count));
        }

        return [.. documentEntries
            .Where(static entry => entry.Clip.Duration > TimelineTime.Zero)
            .OrderBy(static entry => entry.Start)
            .ThenBy(static entry => entry.DocumentIndex)];
    }

    static (int LeafBase, TimelineTime[] MaxEnds) CreateTree(Entry[] entries)
    {
        var leafBase = 1;
        while (leafBase < entries.Length)
        {
            leafBase = checked(leafBase * 2);
        }

        var maxEnds = new TimelineTime[checked(leafBase * 2)];
        for (var i = 0; i < entries.Length; i++)
        {
            maxEnds[leafBase + i] = entries[i].End;
        }

        for (var i = leafBase - 1; i > 0; i--)
        {
            maxEnds[i] = maxEnds[i * 2] >= maxEnds[i * 2 + 1] ? maxEnds[i * 2] : maxEnds[i * 2 + 1];
        }

        return (leafBase, maxEnds);
    }

    /// <summary>Gets the number of nonzero-duration clips in the snapshot.</summary>
    public int Count => entries.Length;

    /// <summary>Returns clips that overlap a nonempty visible range.</summary>
    /// <param name="visible">The half-open range to query.</param>
    /// <returns>Matching original clip references in document order.</returns>
    public ImmutableArray<TimelineClip> Query(TimelineRange visible)
    {
        if (visible.Duration == TimelineTime.Zero || entries.Length == 0)
        {
            return [];
        }

        var end = visible.End;
        var limit = LowerBoundStart(end);
        if (limit == 0 || maxEnds[1] <= visible.Start)
        {
            return [];
        }

        var matches = new List<Entry>();
        Collect(1, 0, leafBase, limit, visible.Start, matches);
        matches.Sort(static (left, right) => left.DocumentIndex.CompareTo(right.DocumentIndex));
        return [.. matches.Select(static entry => entry.Clip)];
    }

    /// <summary>Returns the clips containing a timeline position.</summary>
    /// <param name="position">The exact timeline position to query.</param>
    /// <returns>Matching original clip references in document order.</returns>
    public ImmutableArray<TimelineClip> Query(TimelineTime position)
    {
        if (entries.Length == 0)
        {
            return [];
        }

        var limit = UpperBoundStart(position);
        if (limit == 0 || maxEnds[1] <= position)
        {
            return [];
        }

        var matches = new List<Entry>();
        Collect(1, 0, leafBase, limit, position, matches);
        matches.Sort(static (left, right) => left.DocumentIndex.CompareTo(right.DocumentIndex));
        return [.. matches.Select(static entry => entry.Clip)];
    }

    int LowerBoundStart(TimelineTime end)
    {
        var low = 0;
        var high = entries.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (entries[middle].Start < end)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    int UpperBoundStart(TimelineTime position)
    {
        var low = 0;
        var high = entries.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (entries[middle].Start <= position)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    void Collect(int node, int start, int end, int limit, TimelineTime queryStart, List<Entry> matches)
    {
        if (start >= limit || maxEnds[node] <= queryStart)
        {
            return;
        }

        if (end - start == 1)
        {
            matches.Add(entries[start]);
            return;
        }

        var middle = start + (end - start) / 2;
        Collect(node * 2, start, middle, limit, queryStart, matches);
        if (middle < limit)
        {
            Collect(node * 2 + 1, middle, end, limit, queryStart, matches);
        }
    }

    readonly record struct Entry(TimelineClip Clip, TimelineTime Start, TimelineTime End, int DocumentIndex);
}
