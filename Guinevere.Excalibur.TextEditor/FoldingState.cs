namespace Guinevere;

/// <summary>
/// Folded regions, excerpts and the mapping between visible rows and buffer lines. Hidden lines are kept as merged
/// intervals, so the mapping costs O(folds) instead of O(lines).
/// </summary>
sealed class FoldingState
{
    // Past every line; far enough from the largest integer to add to.
    const int EndOfText = int.MaxValue / 2;
    const int RevealedContext = 2;

    readonly SortedDictionary<int, int> _folded = [];
    List<(int First, int Last)> _hidden = [];

    /// <summary>The hidden lines, replaced by every change of the folds.</summary>
    internal object Hidden => _hidden;

    /// <summary>The foldable ranges last reported by the provider, sorted by start line.</summary>
    internal IReadOnlyList<FoldingRange> Ranges { get; private set; } = [];

    /// <summary>The folded ranges as start line to end line.</summary>
    internal IReadOnlyDictionary<int, int> Folded => _folded;

    /// <summary>The only lines shown, sorted and apart from each other, or empty for every line.</summary>
    internal IReadOnlyList<LineExcerpt> Excerpts { get; private set; } = [];

    /// <summary>Shows only some lines, or every line when the list is empty.</summary>
    internal void SetExcerpts(IEnumerable<LineExcerpt> excerpts)
    {
        var merged = new List<LineExcerpt>();
        foreach (var excerpt in excerpts.Where(static excerpt => excerpt.Last >= Math.Max(0, excerpt.First))
                     .OrderBy(static excerpt => excerpt.First))
        {
            if (merged.Count > 0 && excerpt.First <= merged[^1].Last + 1)
            {
                merged[^1] = merged[^1] with { Last = Math.Max(merged[^1].Last, excerpt.Last) };
            }
            else
            {
                merged.Add(excerpt with { First = Math.Max(0, excerpt.First) });
            }
        }

        Excerpts = merged;
        Rebuild();
    }

    /// <summary>Replaces the foldable ranges, keeping folds whose start line still starts a range.</summary>
    internal void SetRanges(IReadOnlyList<FoldingRange> ranges)
    {
        Ranges = Normalize(ranges);
        foreach (var start in _folded.Keys.ToList())
        {
            if (RangeAt(start) is { } range)
            {
                _folded[start] = range.EndLine;
            }
            else
            {
                _folded.Remove(start);
            }
        }

        Rebuild();
    }

    /// <summary>Replaces the foldable ranges and folds them all.</summary>
    internal void Fold(IReadOnlyList<FoldingRange> ranges)
    {
        Ranges = Normalize(ranges);
        _folded.Clear();
        foreach (var range in Ranges)
        {
            _folded[range.StartLine] = range.EndLine;
        }

        Rebuild();
    }

    static FoldingRange[] Normalize(IReadOnlyList<FoldingRange> ranges) =>
        [.. ranges.Where(static range => range.StartLine >= 0 && range.EndLine > range.StartLine)
            .OrderBy(static range => range.StartLine).ThenByDescending(static range => range.EndLine)
            .DistinctBy(static range => range.StartLine)];

    /// <summary>The foldable range starting on a line, or null.</summary>
    internal FoldingRange? RangeAt(int line)
    {
        var low = 0;
        var high = Ranges.Count - 1;
        while (low <= high)
        {
            var mid = (low + high) / 2;
            if (Ranges[mid].StartLine == line)
            {
                return Ranges[mid];
            }

            if (Ranges[mid].StartLine < line)
            {
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        return null;
    }

    /// <summary>Folds or unfolds the range starting on a line; returns whether one starts there.</summary>
    internal bool Toggle(int line)
    {
        if (_folded.Remove(line))
        {
            Rebuild();
            return true;
        }

        if (RangeAt(line) is not { } range)
        {
            return false;
        }

        _folded[line] = range.EndLine;
        Rebuild();
        return true;
    }

    /// <summary>Unfolds every region hiding a line and adds it to the excerpts, so a caret moved there becomes visible.</summary>
    internal bool Reveal(int line)
    {
        var removed = false;
        if (Excerpts.Count > 0 && !Excerpts.Any(excerpt => line >= excerpt.First && line <= excerpt.Last))
        {
            SetExcerpts([.. Excerpts, new LineExcerpt(line - RevealedContext, line + RevealedContext)]);
            removed = true;
        }

        foreach (var (start, end) in _folded.ToList())
        {
            if (line > start && line <= end)
            {
                removed |= _folded.Remove(start);
            }
        }

        if (removed)
        {
            Rebuild();
        }

        return removed;
    }

    /// <summary>Unfolds everything.</summary>
    internal void Clear()
    {
        _folded.Clear();
        Rebuild();
    }

    /// <summary>Keeps folds on the same text after lines are added or removed below <paramref name="line"/>.</summary>
    internal void Shift(int line, int delta)
    {
        if (delta == 0 || (_folded.Count == 0 && Excerpts.Count == 0))
        {
            return;
        }

        SetExcerpts(Excerpts.Select(excerpt => new LineExcerpt(LineChanges.MoveBoundary(excerpt.First, line, delta),
            LineChanges.MoveBoundary(excerpt.Last + 1, line, delta) - 1)));
        var moved = new List<(int Start, int End)>();
        foreach (var (start, end) in _folded)
        {
            if (ShiftRange(start, end, line, delta) is { } range)
            {
                moved.Add(range);
            }
        }

        _folded.Clear();
        foreach (var (start, end) in moved)
        {
            _folded[start] = end;
        }

        Rebuild();
    }

    static (int Start, int End)? ShiftRange(int start, int end, int line, int delta)
    {
        if (delta < 0 && start > line && start <= (long)line - delta)
        {
            return null;
        }
        var newStart = start > line ? start + delta : start;
        var newEnd = end >= line ? end + delta : end;
        return newEnd > newStart && newStart >= 0 ? (newStart, newEnd) : null;
    }

    /// <summary>Whether a line is inside a folded region or outside the excerpts.</summary>
    internal bool IsHidden(int line)
    {
        foreach (var (first, last) in _hidden)
        {
            if (line < first)
            {
                return false;
            }

            if (line <= last)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Number of visible rows for a line count.</summary>
    internal int RowCount(int lineCount)
    {
        var hidden = 0;
        foreach (var (first, last) in _hidden)
        {
            if (first < lineCount)
            {
                hidden += Math.Min(last, lineCount - 1) - first + 1;
            }
        }

        return lineCount - hidden;
    }

    /// <summary>The buffer line shown on a row.</summary>
    internal int LineOfRow(int row)
    {
        var line = row;
        foreach (var (first, last) in _hidden)
        {
            if (first > line)
            {
                break;
            }

            line += last - first + 1;
        }

        return line;
    }

    /// <summary>The row showing a line, or the last row above the lines hiding it.</summary>
    internal int RowOfLine(int line)
    {
        var row = line;
        foreach (var (first, last) in _hidden)
        {
            if (first > line)
            {
                break;
            }

            row -= Math.Min(line, last) - first + 1;
        }

        return Math.Max(0, row);
    }

    void Rebuild()
    {
        var hidden = new List<(int First, int Last)>();
        foreach (var (first, end) in _folded.Select(static fold => (First: fold.Key + 1, Last: fold.Value))
                     .Concat(OutsideExcerpts()).OrderBy(static range => range.First))
        {
            if (hidden.Count > 0 && first <= hidden[^1].Last + 1)
            {
                hidden[^1] = (hidden[^1].First, Math.Max(hidden[^1].Last, end));
            }
            else
            {
                hidden.Add((first, end));
            }
        }

        _hidden = hidden;
    }

    IEnumerable<(int First, int Last)> OutsideExcerpts()
    {
        if (Excerpts.Count == 0)
        {
            yield break;
        }

        var next = 0;
        foreach (var excerpt in Excerpts)
        {
            if (excerpt.First > next)
            {
                yield return (next, excerpt.First - 1);
            }

            next = excerpt.Last + 1;
        }

        yield return (next, EndOfText);
    }
}

/// <summary>A run of lines an editor shows of a longer text.</summary>
/// <param name="First">The zero-based first line.</param>
/// <param name="Last">The last line, included; past the end of the text it means the rest of it.</param>
public readonly record struct LineExcerpt(int First, int Last);
