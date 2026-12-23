namespace Guinevere;

/// <summary>What a column of the editor gutter shows and how a press on it behaves.</summary>
enum GutterColumn
{
    /// <summary>The breakpoint markers and line decorations; a press toggles a breakpoint.</summary>
    Breakpoints,

    /// <summary>The line decorations and code action lightbulb without breakpoints; a press opens the actions.</summary>
    Glyphs,

    /// <summary>The line numbers; a press selects the line.</summary>
    LineNumbers,

    /// <summary>The fold markers; a press folds the region starting on the line.</summary>
    Folds,

    /// <summary>Empty space that keeps the text off the numbers; a press selects the line.</summary>
    Spacer,
}

sealed partial class TextEditorView
{
    const float Tolerance = 1e-4f;
    const float BreakpointRadius = 0.28f;

    /// <summary>
    /// Lays the gutter out as left-pinned columns, resolving the band again only when the enabled columns, the digit
    /// count or the metrics changed since the last frame.
    /// </summary>
    void ResolveGutter()
    {
        var key = CurrentGutterKey();
        if (GutterNeedsResolve(key))
        {
            ResolveGutterColumns(key);
        }

        GutterWidth = _view.Gutter.Total;
    }

    (int Mask, int Digits, float DigitWidth, float LineHeight) CurrentGutterKey()
    {
        var mask = (_options.Breakpoints ? 1 : 0) | (_options.LineNumbers ? 2 : 0)
                   | (_options.FoldMarkers ? 4 : 0) | (_options.Glyphs ? 8 : 0);
        var digits = _options.LineNumbers ? Math.Max(3, DigitCount(Buffer.LineCount)) : 0;
        return (mask, digits, DigitWidth, LineHeight);
    }

    bool GutterNeedsResolve((int Mask, int Digits, float DigitWidth, float LineHeight) key)
    {
        var current = _view.GutterKey;
        return key.Mask != current.Mask || key.Digits != current.Digits
            || Math.Abs(key.DigitWidth - current.DigitWidth) > Tolerance
            || Math.Abs(key.LineHeight - current.LineHeight) > Tolerance;
    }

    void ResolveGutterColumns((int Mask, int Digits, float DigitWidth, float LineHeight) key)
    {
        var count = 0;
        if (_options.Breakpoints || _options.Glyphs)
        {
            AddGutterColumn(ref count, _options.Breakpoints ? GutterColumn.Breakpoints : GutterColumn.Glyphs,
                LineHeight);
        }

        if (_options.LineNumbers)
        {
            AddGutterColumn(ref count, GutterColumn.LineNumbers, key.Digits * DigitWidth);
        }

        AddGutterColumn(ref count, _options.FoldMarkers ? GutterColumn.Folds : GutterColumn.Spacer,
            _options.FoldMarkers ? LineHeight : DigitWidth);
        _view.Gutter.Resolve(_view.GutterSpecs.AsSpan(0, count), 0f, []);
        _view.GutterKey = key;
    }

    void AddGutterColumn(ref int count, GutterColumn kind, float width)
    {
        _view.GutterKinds[count] = kind;
        _view.GutterSpecs[count] = new ColumnSpec(TableLength.Pixels(width), 0f, float.MaxValue, TablePin.Left);
        count++;
    }

    static int DigitCount(int number)
    {
        var digits = 1;
        for (var rest = number / 10; rest > 0; rest /= 10)
        {
            digits++;
        }

        return digits;
    }

    void DrawGutter(int first, int count, HashSet<int> caretLines)
    {
        var band = _view.Gutter;
        _gui.DrawRect(new Rect(Inner.X, Inner.Y, GutterWidth, Inner.H), _colors.Gutter);
        for (var row = first; row < first + count; row++)
        {
            var line = _state.Folds.LineOfRow(row);
            var y = RowY(row);
            for (var i = 0; i < band.Count; i++)
            {
                var (x, width) = band.Bounds(i, 0f, GutterWidth);
                DrawGutterCell(_view.GutterKinds[i], Inner.X + x, width, y, line, caretLines);
            }
        }

        DrawChangeBars(first, count);
    }

    void DrawGutterCell(GutterColumn kind, float x, float width, float y, int line, HashSet<int> caretLines)
    {
        switch (kind)
        {
            case GutterColumn.Breakpoints or GutterColumn.Glyphs:
                DrawGlyph(new Vector2(x + width * 0.5f, y + LineHeight * 0.5f), line, kind == GutterColumn.Breakpoints);
                break;
            case GutterColumn.LineNumbers when AppearanceOf(line).Number is { } shown:
                var number = Layout(new RichText(shown.ToString()));
                var color = caretLines.Contains(line) ? _colors.ActiveLineNumber : _colors.LineNumber;
                _gui.DrawTextLayout(number, new Vector2(x + width - number.Width, y), color);
                break;
            case GutterColumn.Folds when _state.Folds.RangeAt(line) is not null:
                DrawFoldMarker(new Vector2(x + width * 0.5f, y + LineHeight * 0.5f), _state.IsFolded(line));
                break;
        }
    }

    /// <summary>A triangle pointing right for a folded region and down for an open one.</summary>
    void DrawFoldMarker(Vector2 center, bool folded)
    {
        var r = LineHeight * 0.18f;
        var color = _colors.LineNumber;
        if (folded)
        {
            _gui.DrawTriangleFilled(center + new Vector2(-r * 0.6f, -r), center + new Vector2(-r * 0.6f, r),
                center + new Vector2(r * 0.8f, 0), color);
        }
        else
        {
            _gui.DrawTriangleFilled(center + new Vector2(-r, -r * 0.6f), center + new Vector2(r, -r * 0.6f),
                center + new Vector2(0, r * 0.8f), color);
        }
    }

    /// <summary>A secondary press on the breakpoint or glyph column asks the state's owner for that line's menu.</summary>
    void PressGutterContext(Vector2 point)
    {
        if (point.X >= Inner.X + GutterWidth)
        {
            return;
        }

        var index = _view.Gutter.IndexAt(point.X - Inner.X, 0f, GutterWidth);
        if (index < 0 || _view.GutterKinds[index] is not (GutterColumn.Breakpoints or GutterColumn.Glyphs))
        {
            return;
        }

        var row = RowAt(point.Y);
        if (row >= 0 && row < RowCount)
        {
            _state.RequestGutterMenu(_state.Folds.LineOfRow(row));
        }
    }

    /// <summary>
    /// A gutter press acts by the column under it: the breakpoint column toggles a breakpoint, the fold column folds
    /// the region starting on the line, and anywhere else selects the line.
    /// </summary>
    void PressGutter(Vector2 point, int offset)
    {
        var line = Buffer.LineOf(offset);
        if (point.X < Inner.X + ChangePressWidth && _state.PressChange(line))
        {
            return;
        }

        var index = _view.Gutter.IndexAt(point.X - Inner.X, 0f, GutterWidth);
        var kind = index >= 0 ? _view.GutterKinds[index] : GutterColumn.Spacer;
        if (kind is GutterColumn.Breakpoints or GutterColumn.Glyphs)
        {
            var row = RowAt(point.Y);
            if (row >= 0 && row < RowCount && ShowsLightbulb(line))
            {
                _state.OpenCodeActionMenu();
                return;
            }

            if (kind == GutterColumn.Breakpoints)
            {
                if (row >= 0 && row < RowCount)
                {
                    _state.Breakpoints.Toggle(line);
                }

                return;
            }
        }

        if (kind == GutterColumn.Folds && _state.ToggleFold(line))
        {
            return;
        }

        SelectPointerLine(offset);
    }
}
