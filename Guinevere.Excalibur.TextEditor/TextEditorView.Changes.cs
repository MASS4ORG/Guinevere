namespace Guinevere;

sealed partial class TextEditorView
{
    const float ChangeBarWidth = 3f;
    const float HatchStep = 8f;
    const float ChangePressWidth = 7f;

    LineAppearance AppearanceOf(int line) => _options.LineAppearance?.Invoke(line) ?? new LineAppearance(line + 1);

    /// <summary>Tints the visible lines of a comparison and marks changed words.</summary>
    void DrawAppearances(int first, int count)
    {
        if (_options.LineAppearance is null)
        {
            return;
        }

        for (var row = first; row < first + count; row++)
        {
            var line = _state.Folds.LineOfRow(row);
            DrawChangedLine(row, line, AppearanceOf(line));
        }
    }

    void DrawChangedLine(int row, int line, LineAppearance appearance)
    {
        if (appearance.Change == LineChangeKind.None)
        {
            return;
        }

        var (_, tint, word) = _colors.ChangeColors(appearance.Change);
        _gui.DrawRect(RowBand(row), tint);
        var start = Buffer.LineStart(line);
        foreach (var (column, length) in appearance.Words ?? [])
        {
            ForRangeOnRows(start + column, start + column + length, row, 1, false,
                    rect => _gui.DrawRect(rect, word, 2f));
        }
    }

    /// <summary>Hatches the visible gaps, or draws the removed lines they show.</summary>
    void DrawGaps()
    {
        foreach (var gap in _state.Gaps)
        {
            if (gap.Line > Buffer.LineCount || (gap.Line < Buffer.LineCount && _state.Folds.IsHidden(gap.Line)))
            {
                continue;
            }

            var bottom = RowY(gap.Line < Buffer.LineCount ? _state.Folds.RowOfLine(gap.Line) : RowCount);
            var top = bottom - gap.Rows * LineHeight;
            if (bottom <= Inner.Y || top >= Bottom)
            {
                continue;
            }

            if (gap.Lines is null)
            {
                DrawFiller(Math.Max(top, Inner.Y - LineHeight), Math.Min(bottom, Bottom + LineHeight));
            }
            else
            {
                DrawRemovedLines(gap.Lines, top, bottom);
            }
        }
    }

    void DrawRemovedLines(IReadOnlyList<string> lines, float top, float bottom)
    {
        _gui.DrawRect(new Rect(Inner.X, top, Inner.W, bottom - top), _colors.ChangeColors(LineChangeKind.Removed).Line);
        var first = Math.Max(0, (int)((Inner.Y - top) / LineHeight));
        for (var i = first; i < lines.Count && top + i * LineHeight < Bottom; i++)
        {
            _gui.DrawTextLayout(Layout(new RichText(lines[i])),
                new Vector2(TextLeft - _state.ScrollX, top + i * LineHeight), _colors.Text);
        }
    }

    /// <summary>Hatches the whole width between two heights.</summary>
    void DrawFiller(float top, float bottom)
    {
        var from = (float)Math.Ceiling((Inner.X + top + _state.ScrollY) / HatchStep) * HatchStep - _state.ScrollY;
        for (var sum = from; sum < Right + bottom; sum += HatchStep)
        {
            _gui.DrawLine(new Vector2(sum - bottom, bottom), new Vector2(sum - top, top), _colors.Filler);
        }
    }

    /// <summary>Draws a bar beside each changed run and a wedge where lines were removed.</summary>
    void DrawChangeBars(int first, int count)
    {
        foreach (var change in _state.Changes.All)
        {
            var row = change.Line < Buffer.LineCount ? _state.Folds.RowOfLine(change.Line) : RowCount;
            var last = _state.Folds.RowOfLine(Math.Min(change.Line + Math.Max(change.Count, 1), Buffer.LineCount) - 1);
            if (row > first + count || Math.Max(row, last) < first)
            {
                continue;
            }

            var (color, _, _) = _colors.ChangeColors(change.Kind);
            var y = RowY(row);
            if (change.Kind == LineChangeKind.Removed)
            {
                var size = LineHeight * 0.25f;
                _gui.DrawTriangleFilled(new Vector2(Inner.X, y - size), new Vector2(Inner.X, y + size),
                    new Vector2(Inner.X + size * 1.4f, y), color);
            }
            else if (last >= row)
            {
                _gui.DrawRect(new Rect(Inner.X, y, ChangeBarWidth,
                    RowY(last) + Rows.Height(last) * LineHeight - y), color);
            }
        }
    }
}
