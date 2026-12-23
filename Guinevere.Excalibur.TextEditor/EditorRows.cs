namespace Guinevere;

/// <summary>
/// The vertical layout of the visible lines: how many rows each one needs once wrapped, and the empty rows above it.
/// Only the lines that need more than one row are kept, so a lookup costs O(log n) of those.
/// </summary>
sealed class EditorRows
{
    /// <summary>A visible line that takes more than one row.</summary>
    /// <param name="Index">Its position among the visible lines; the line count for rows after the last line.</param>
    /// <param name="Before">Rows above its gap.</param>
    /// <param name="Gap">Empty rows above its text.</param>
    /// <param name="Height">Rows its text needs.</param>
    readonly record struct TallLine(int Index, int Before, int Gap, int Height)
    {
        internal int Top => Before + Gap;

        internal int End => Top + Height;
    }

    readonly List<int> _heights = [];
    readonly List<TallLine> _tall = [];
    object? _hidden;
    IReadOnlyList<LineGap> _gaps = [];
    float _width;
    float _size;
    Font? _font;
    int _lineCount = -1;
    int _visibleLines;
    bool _stale = true;

    /// <summary>Whether lines wrap.</summary>
    internal bool Wraps => _width > 0f;

    /// <summary>Rows of the whole text, with its gaps.</summary>
    internal int Total => Top(_visibleLines);

    /// <summary>Forgets the heights a change made wrong; an edit keeps those of the lines it did not touch.</summary>
    internal void Shift(DocumentChange change, ITextBuffer buffer)
    {
        _stale = true;
        if (_heights.Count == 0)
        {
            return;
        }

        if (change.Edits.Count == 0)
        {
            _heights.Clear();
            return;
        }

        var last = buffer.LineOf(Math.Min(buffer.Length, TextEdit.Map(change.Edits[^1].End, change.Edits)));
        var first = Math.Min(change.FirstLine, last);
        var removed = last - change.LineDelta - first + 1;
        if (removed < 0 || first + removed > _heights.Count)
        {
            _heights.Clear();
            return;
        }

        _heights.RemoveRange(first, removed);
        _heights.InsertRange(first, new int[last - first + 1]);
    }

    /// <summary>
    /// Corrects the height of a line once it is laid out as drawn; the rows move with the next update.
    /// </summary>
    internal bool Correct(int line, int height)
    {
        if (line >= _heights.Count || _heights[line] == height)
        {
            return false;
        }

        _heights[line] = height;
        return _stale = true;
    }

    /// <summary>Lays the lines out again when the text, the folds, the gaps or the wrap width changed.</summary>
    /// <param name="lineCount">Lines of the text.</param>
    /// <param name="folds">The folded lines, which take no rows.</param>
    /// <param name="gaps">The empty rows above lines, sorted and one per line.</param>
    /// <param name="width">The width lines wrap at, or zero to keep each on one row.</param>
    /// <param name="font">The font and size the rows are measured with.</param>
    /// <param name="measure">Counts the rows of a line at the wrap width.</param>
    internal void Update(int lineCount, FoldingState folds, IReadOnlyList<LineGap> gaps, float width,
        (Font Font, float Size) font, Func<int, int> measure)
    {
        if (!width.Equals(_width) || !font.Size.Equals(_size) || !ReferenceEquals(font.Font, _font))
        {
            (_width, _size, _font) = (width, font.Size, font.Font);
            _heights.Clear();
            _stale = true;
        }

        if (!_stale && _lineCount == lineCount &&
            ReferenceEquals(_hidden, folds.Hidden) && ReferenceEquals(_gaps, gaps))
        {
            return;
        }

        (_stale, _lineCount, _hidden, _gaps) = (false, lineCount, folds.Hidden, gaps);
        MeasureHeights(lineCount, measure);
        Rebuild(lineCount, folds);
    }

    // shortcut: a new wrap width or an undo lays out every long line again, estimate the lines off screen when files
    // with tens of thousands of wrapped lines must resize smoothly.
    void MeasureHeights(int lineCount, Func<int, int> measure)
    {
        if (!Wraps)
        {
            return;
        }

        if (_heights.Count != lineCount)
        {
            _heights.Clear();
            _heights.AddRange(new int[lineCount]);
        }

        for (var line = 0; line < lineCount; line++)
        {
            if (_heights[line] == 0)
            {
                _heights[line] = Math.Max(1, measure(line));
            }
        }
    }

    void Rebuild(int lineCount, FoldingState folds)
    {
        _tall.Clear();
        _visibleLines = folds.RowCount(lineCount);
        var gap = 0;
        foreach (var line in TallCandidates(lineCount))
        {
            while (gap < _gaps.Count && _gaps[gap].Line < line)
            {
                gap++;
            }

            var rows = gap < _gaps.Count && _gaps[gap].Line == line ? _gaps[gap].Rows : 0;
            var height = line == lineCount ? 0 : HeightOf(line);
            if ((rows > 0 || height > 1) && !folds.IsHidden(line))
            {
                var index = line == lineCount ? _visibleLines : folds.RowOfLine(line);
                _tall.Add(new TallLine(index, Top(index), rows, height));
            }
        }
    }

    /// <summary>
    /// The lines, in order, that may need more than one row, and the end of the text for a gap after it.
    /// </summary>
    IEnumerable<int> TallCandidates(int lineCount)
    {
        if (!Wraps)
        {
            return _gaps.Select(static gap => gap.Line).Where(line => line <= lineCount);
        }

        var gapLines = _gaps.Select(static gap => gap.Line).ToHashSet();
        return Enumerable.Range(0, lineCount + 1)
            .Where(line => gapLines.Contains(line) || (line < lineCount && _heights[line] > 1));
    }

    int HeightOf(int line) => Wraps ? _heights[line] : 1;

    /// <summary>Rows above the text of a visible line; the visible line count gives the end of the text.</summary>
    internal int Top(int index)
    {
        var found = Find(static (tall, value) => tall.Index <= value, index);
        return found is not { } tall ? index : tall.Index == index ? tall.Top : tall.End + index - tall.Index - 1;
    }

    /// <summary>Rows the text of a visible line needs.</summary>
    internal int Height(int index) =>
        Find(static (tall, value) => tall.Index <= value, index) is { } tall && tall.Index == index ? tall.Height : 1;

    /// <summary>The visible line whose text or gap a row belongs to.</summary>
    internal int IndexAt(int row) =>
        Find(static (tall, value) => tall.Before <= value, row) is not { } found ? row
            : row < found.End ? found.Index : found.Index + 1 + row - found.End;

    /// <summary>The last tall line that satisfies a condition true for a prefix of them.</summary>
    TallLine? Find(Func<TallLine, int, bool> holds, int value)
    {
        var low = 0;
        var high = _tall.Count;
        while (low < high)
        {
            var mid = (low + high) / 2;
            if (holds(_tall[mid], value))
            {
                low = mid + 1;
            }
            else
            {
                high = mid;
            }
        }

        return low > 0 ? _tall[low - 1] : null;
    }
}

/// <summary>
/// Empty rows above a line, which keep two editors aligned or show the lines another version has there.
/// </summary>
/// <param name="Line">The zero-based line below the rows, or the line count for rows after the last line.</param>
/// <param name="Rows">How many rows.</param>
/// <param name="Lines">The removed lines drawn in the rows, or null to hatch them.</param>
public readonly record struct LineGap(int Line, int Rows, IReadOnlyList<string>? Lines = null);
