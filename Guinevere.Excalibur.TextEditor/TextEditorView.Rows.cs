namespace Guinevere;

sealed partial class TextEditorView
{
    /// <summary>The narrowest text width, in digits, at which lines still wrap.</summary>
    const float MinWrapColumns = 10f;

    const char NoBreakSpace = '\u00A0';

    /// <summary>The width lines wrap at, or zero when they do not.</summary>
    float WrapWidth => _options.WordWrap && TextWidth >= DigitWidth * MinWrapColumns ? TextWidth : 0f;

    /// <summary>
    /// Refreshes the rows of the visible lines after the text, the folds, the gaps or the width changed. Wrapping
    /// starts at the left edge again when it is turned on or off.
    /// </summary>
    void UpdateRows()
    {
        var wraps = WrapWidth > 0f;
        if (wraps != Rows.Wraps)
        {
            _state.ScrollX = 0f;
            _view.WidestLine = 0f;
            _state.RevealCaret |= _state.IsFocused;
        }

        var fixedPitch = wraps && Math.Abs(Layout(new RichText("iW")).Width - DigitWidth * 2f) < 0.01f;
        Rows.Update(Buffer.LineCount, _state.Folds, _state.Gaps, WrapWidth, (_font, _size),
            line => MeasureRows(line, fixedPitch));
        _view.LineHeight = LineHeight;
        _view.MoveByRows = wraps ? OffsetByRows : null;
    }

    /// <summary>
    /// The rows a line needs at the wrap width. Lines past the long-line threshold keep one row, as their sparse
    /// geometry has no line breaks.
    /// </summary>
    int MeasureRows(int line, bool fixedPitch)
    {
        var length = Buffer.LineLength(line);
        if (length == 0 || length > EditorLineCache.LongLineThreshold)
        {
            return 1;
        }

        var text = Buffer.Line(line);
        var hints = HintsOfLine(line, length);
        return hints is null && WidestWidth(text, fixedPitch) < WrapWidth
            ? 1 : LayoutLine(LineText(text, hints), length).Lines.Count;
    }

    /// <summary>
    /// The text a line is laid out as. Wrapping drops the spaces at both ends of a line, which are the indentation and
    /// what the user is typing, so no-break spaces stand in for them.
    /// </summary>
    RichText LineText(string text, InlineHintMap? hints)
    {
        var shown = hints is null ? text : hints.Insert(text);
        if (WrapWidth <= 0f || shown is not ([' ', ..] or [.., ' ']))
        {
            return new RichText(shown);
        }

        var start = shown.Length - shown.TrimStart(' ').Length;
        var end = Math.Max(start, shown.TrimEnd(' ').Length);
        return new RichText(new string(NoBreakSpace, start) + shown[start..end]
            + new string(NoBreakSpace, shown.Length - end));
    }

    /// <summary>An upper bound of a text's width, cheap enough to skip laying out lines that fit.</summary>
    float WidestWidth(string text, bool fixedPitch)
    {
        var width = 1f;
        foreach (var character in text)
        {
            width += character == '\t' ? _layoutOptions.TabSize * DigitWidth
                : character < 128 && fixedPitch ? DigitWidth : _size * 2f;
        }

        return width;
    }

    /// <summary>Lays out a line, wrapped when wrapping is on and the line is not too long for it.</summary>
    TextLayout LayoutLine(RichText text, int length) =>
        WrapWidth > 0f && length <= EditorLineCache.LongLineThreshold
            ? _gui.LayoutText(text, WrapWidth, _size, _font,
                _wrapOptions ??= _layoutOptions with { WrapMode = TextWrapMode.WordThenCharacter })
            : Layout(text);

    /// <summary>The first visible line drawn and how many fit; one line can take more than one row.</summary>
    (int First, int Count) VisibleRows()
    {
        var first = Math.Max(0, Rows.IndexAt(Math.Max(0, (int)(_state.ScrollY / LineHeight))));
        var last = Rows.IndexAt((int)Math.Ceiling((Math.Max(0f, _state.ScrollY) + Inner.H) / LineHeight));
        return (first, Math.Max(0, Math.Min(RowCount - 1, last) - first + 1));
    }

    /// <summary>Top of a visible line's text on screen; the visible line count gives the end of the text.</summary>
    float RowY(int row) => Inner.Y + Rows.Top(row) * LineHeight - _state.ScrollY;

    /// <summary>The whole width of the editor beside a visible line, on every row it takes.</summary>
    Rect RowBand(int row) => new(Inner.X, RowY(row), Inner.W, Rows.Height(row) * LineHeight);

    /// <summary>
    /// The visible line at a height on screen, negative above the text and the line count or more below it.
    /// </summary>
    int RowAt(float y)
    {
        var row = (int)Math.Floor((y - Inner.Y + _state.ScrollY) / LineHeight);
        return row < 0 ? -1 : Rows.IndexAt(row);
    }

    /// <summary>
    /// The offset some rows away from another, aiming for a column of its row, for moving a caret through wrapped
    /// lines. Moving past the first or last row gives the start or end of the text.
    /// </summary>
    (int Offset, int Column) OffsetByRows(int offset, int rows, int column)
    {
        var row = _state.Folds.RowOfLine(Buffer.LineOf(offset));
        var layout = LineLayout(_state.Folds.LineOfRow(row));
        var caret = layout.CaretBounds(offset - Buffer.LineStart(_state.Folds.LineOfRow(row)));
        var wrapped = (int)MathF.Round(caret.Y / LineHeight);
        column = column >= 0 ? column : (int)MathF.Round(caret.X / DigitWidth);
        for (var step = Math.Sign(rows); rows != 0; rows -= step)
        {
            wrapped += step;
            if (wrapped >= 0 && wrapped < layout.Rows)
            {
                continue;
            }

            row += step;
            if (row < 0 || row >= RowCount)
            {
                return (row < 0 ? 0 : Buffer.Length, column);
            }

            layout = LineLayout(_state.Folds.LineOfRow(row));
            wrapped = step > 0 ? 0 : layout.Rows - 1;
        }

        var line = _state.Folds.LineOfRow(row);
        var target = layout.OffsetAt(new Vector2(column * DigitWidth, (wrapped + 0.5f) * LineHeight));
        return (Buffer.LineStart(line) + Math.Min(target, Buffer.LineLength(line)), column);
    }
}
