using System.Text;

namespace Guinevere;

/// <summary>The inlay hints of the visible text sorted by offset, moved along with edits until the provider reports again.</summary>
sealed class InlayHintSet
{
    InlayHint[] _hints = [];

    /// <summary>The hints, sorted by offset.</summary>
    internal IReadOnlyList<InlayHint> All => _hints;

    /// <summary>Number of hints held.</summary>
    internal int Count => _hints.Length;

    /// <summary>Replaces the hints, dropping ones outside the text or without a label, and sorts the rest by offset.</summary>
    internal void Replace(IReadOnlyList<InlayHint> hints, int textLength) =>
        _hints = [.. hints.Where(hint => hint.Offset >= 0 && hint.Offset <= textLength && !string.IsNullOrEmpty(hint.Label))
            .OrderBy(static hint => hint.Offset)];

    /// <summary>Forgets every hint.</summary>
    internal void Clear() => _hints = [];

    /// <summary>The hints at offsets from <paramref name="start"/> up to and including <paramref name="end"/>.</summary>
    internal ReadOnlySpan<InlayHint> InRange(int start, int end)
    {
        var low = LowerBound(start);
        var high = low;
        while (high < _hints.Length && _hints[high].Offset <= end)
        {
            high++;
        }

        return _hints.AsSpan(low, high - low);
    }

    /// <summary>Moves hints through sorted, non-overlapping edits of the previous version.</summary>
    internal void Shift(IReadOnlyList<TextEdit> edits)
    {
        if (_hints.Length == 0 || edits.Count == 0)
        {
            return;
        }

        _hints = [.. _hints.Select(hint => hint with { Offset = TextEdit.Map(hint.Offset, edits) })];
    }

    int LowerBound(int offset)
    {
        var low = 0;
        var high = _hints.Length;
        while (low < high)
        {
            var mid = (low + high) / 2;
            if (_hints[mid].Offset < offset)
            {
                low = mid + 1;
            }
            else
            {
                high = mid;
            }
        }

        return low;
    }
}

/// <summary>
/// Where the hints of one line sit once their labels are inserted into it: converts between columns of the source
/// line and offsets of the line with labels, so carets, selections and hit tests keep speaking source columns.
/// </summary>
sealed class InlineHintMap
{
    readonly int[] _columns;
    readonly string[] _labels;
    readonly int[] _before;

    internal InlineHintMap(ReadOnlySpan<InlayHint> hints, int lineStart, int lineLength)
    {
        _columns = new int[hints.Length];
        _labels = new string[hints.Length];
        _before = new int[hints.Length];
        var inserted = 0;
        for (var i = 0; i < hints.Length; i++)
        {
            _columns[i] = Math.Clamp(hints[i].Offset - lineStart, 0, lineLength);
            _labels[i] = (hints[i].PaddingLeft ? " " : "") + hints[i].Label.Replace('\n', ' ')
                + (hints[i].PaddingRight ? " " : "");
            _before[i] = inserted;
            inserted += _labels[i].Length;
        }
    }

    /// <summary>How many hints the line has.</summary>
    internal int Count => _columns.Length;

    /// <summary>Where the label of a hint starts in the line with labels.</summary>
    internal int LabelStart(int hint) => _columns[hint] + _before[hint];

    /// <summary>Length of the label of a hint, with its padding.</summary>
    internal int LabelLength(int hint) => _labels[hint].Length;

    /// <summary>The line with every label inserted before its column.</summary>
    internal string Insert(string line)
    {
        var text = new StringBuilder(line.Length + _before[^1] + _labels[^1].Length);
        var from = 0;
        for (var i = 0; i < _columns.Length; i++)
        {
            text.Append(line, from, _columns[i] - from).Append(_labels[i]);
            from = _columns[i];
        }

        return text.Append(line, from, line.Length - from).ToString();
    }

    /// <summary>
    /// The offset in the line with labels of a source column. A column holding a hint lands after its label when
    /// <paramref name="afterHints"/> is set, which places carets and range starts, and before it otherwise, for range ends.
    /// </summary>
    internal int ToLayout(int column, bool afterHints)
    {
        var offset = column;
        for (var i = 0; i < _columns.Length && (_columns[i] < column || (afterHints && _columns[i] == column)); i++)
        {
            offset += _labels[i].Length;
        }

        return offset;
    }

    /// <summary>The source column of an offset in the line with labels; a position inside a label snaps to its column.</summary>
    internal int ToSource(int offset)
    {
        for (var i = 0; i < _columns.Length; i++)
        {
            var start = LabelStart(i);
            if (offset < start)
            {
                return offset - _before[i];
            }

            if (offset < start + _labels[i].Length)
            {
                return _columns[i];
            }
        }

        return offset - _before[^1] - _labels[^1].Length;
    }
}
