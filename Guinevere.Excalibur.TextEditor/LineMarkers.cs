namespace Guinevere;

/// <summary>A marker on a text line, such as a breakpoint.</summary>
/// <param name="Id">Identifies the marker for its whole lifetime, while its line moves with edits.</param>
/// <param name="Line">The zero-based line the marker sits on now.</param>
public readonly record struct LineMarker(int Id, int Line);

/// <summary>
/// A set of markers, at most one per line, that follow their text as lines are inserted and removed. Reading
/// <see cref="All"/> allocates nothing until the set changes.
/// </summary>
public sealed class LineMarkers
{
    readonly Dictionary<int, int> _ids = [];
    LineMarker[] _sorted = [];
    bool _dirty;
    int _nextId = 1;

    /// <summary>Raised once per add, remove, toggle or clear, and once per edit that moved or merged markers.</summary>
    public event Action? Changed;

    /// <summary>How many lines carry a marker.</summary>
    public int Count => _ids.Count;

    /// <summary>The markers sorted by line; the same list is returned until the set changes.</summary>
    public IReadOnlyList<LineMarker> All
    {
        get
        {
            if (_dirty)
            {
                _sorted = [.. _ids.Select(static pair => new LineMarker(pair.Value, pair.Key))
                    .OrderBy(static marker => marker.Line)];
                _dirty = false;
            }

            return _sorted;
        }
    }

    /// <summary>Whether a line carries a marker.</summary>
    public bool Contains(int line) => _ids.ContainsKey(line);

    /// <summary>Finds the marker on a line.</summary>
    /// <param name="line">The line to look at.</param>
    /// <param name="marker">The marker found, or the default when none.</param>
    public bool TryGet(int line, out LineMarker marker)
    {
        if (_ids.TryGetValue(line, out var id))
        {
            marker = new LineMarker(id, line);
            return true;
        }

        marker = default;
        return false;
    }

    /// <summary>Marks a line, returning the marker already there if the line has one.</summary>
    public LineMarker Add(int line)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(line);
        if (TryGet(line, out var existing))
        {
            return existing;
        }

        var marker = new LineMarker(_nextId++, line);
        _ids[line] = marker.Id;
        Touch();
        return marker;
    }

    /// <summary>Removes the marker on a line; returns whether there was one.</summary>
    public bool Remove(int line)
    {
        if (!_ids.Remove(line))
        {
            return false;
        }

        Touch();
        return true;
    }

    /// <summary>Marks the line when it has no marker and unmarks it otherwise; returns whether it is marked now.</summary>
    public bool Toggle(int line)
    {
        if (Remove(line))
        {
            return false;
        }

        Add(line);
        return true;
    }

    /// <summary>Removes every marker.</summary>
    public void Clear()
    {
        if (_ids.Count == 0)
        {
            return;
        }

        _ids.Clear();
        Touch();
    }

    /// <summary>
    /// Moves markers after lines were inserted or removed below <paramref name="firstLine"/>. Markers on removed
    /// lines move to <paramref name="firstLine"/>; if it already has a marker, the moved one is dropped.
    /// </summary>
    internal void Shift(int firstLine, int lineDelta)
    {
        if (lineDelta == 0 || _ids.Count == 0)
        {
            return;
        }

        var kept = new Dictionary<int, int>(_ids.Count);
        if (!ShiftInto(kept, firstLine, lineDelta))
        {
            return;
        }

        _ids.Clear();
        foreach (var (line, id) in kept)
        {
            _ids[line] = id;
        }

        Touch();
    }

    /// <summary>Writes where each marker lands into <paramref name="kept"/>; returns whether any marker sat below the line.</summary>
    bool ShiftInto(Dictionary<int, int> kept, int firstLine, int lineDelta)
    {
        if (_ids.TryGetValue(firstLine, out var anchor))
        {
            kept[firstLine] = anchor;
        }

        var moved = false;
        foreach (var (line, id) in _ids)
        {
            if (line <= firstLine)
            {
                kept[line] = id;
                continue;
            }

            moved = true;
            var removed = lineDelta < 0 && line <= (long)firstLine - lineDelta;
            kept.TryAdd(removed ? firstLine : line + lineDelta, id);
        }
        return moved;
    }

    void Touch()
    {
        _dirty = true;
        Changed?.Invoke();
    }
}
