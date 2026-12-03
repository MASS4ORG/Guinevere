namespace Guinevere;

/// <summary>
/// Where a text field's caret and selection sit inside its content rectangle, single- and multi-line. Controls draw
/// the returned rects in their own style; the text passed in is what is displayed, such as masked characters.
/// </summary>
public static class TextGeometry
{
    /// <summary>Line height of a multi-line field as a multiple of its font size.</summary>
    public const float LineHeightFactor = 1.2f;

    /// <summary>Width of a single-line caret.</summary>
    public const float CaretWidth = 1.5f;

    /// <summary>The height of one line of a multi-line field.</summary>
    public static float LineHeight(float fontSize) => fontSize * LineHeightFactor;

    /// <summary>The caret of a single-line field: a thin bar the height of <paramref name="inner"/>.</summary>
    public static Rect CaretRect(Gui gui, TextEditState state, string text, float fontSize, Rect inner)
    {
        var font = TextEditor.MeasuringFont(gui, fontSize);
        var before = text[..Math.Min(state.CursorPosition, text.Length)];
        var x = TextEditor.TextOriginX(gui, font, text, inner) + TextEditor.MeasureWidth(font, before);
        return new Rect(x, inner.Y, CaretWidth, inner.H);
    }

    /// <summary>The selected run of a single-line field, or null when nothing is selected.</summary>
    public static Rect? SelectionRect(Gui gui, TextEditState state, string text, float fontSize, Rect inner)
    {
        if (!state.HasSelection)
        {
            return null;
        }

        var font = TextEditor.MeasuringFont(gui, fontSize);
        var start = Math.Clamp(state.SelectionStart, 0, text.Length);
        var end = Math.Clamp(state.SelectionEnd, 0, text.Length);
        var origin = TextEditor.TextOriginX(gui, font, text, inner);
        var x1 = origin + TextEditor.MeasureWidth(font, text[..start]);
        var x2 = origin + TextEditor.MeasureWidth(font, text[..end]);
        return new Rect(x1, inner.Y, Math.Max(1f, x2 - x1), inner.H);
    }

    /// <summary>The caret of a multi-line field, or null when its line is outside <paramref name="inner"/>.</summary>
    public static Rect? CaretRectMultiline(Gui gui, TextEditState state, string text, float fontSize, Rect inner)
    {
        var (line, column, lineText) = LineAndColumn(text, state.CursorPosition);
        var lineHeight = LineHeight(fontSize);
        var y = line * lineHeight + 2;
        if (y < 0 || y >= inner.H)
        {
            return null;
        }

        var width = TextEditor.MeasureWidth(TextEditor.MeasuringFont(gui, fontSize), lineText[..column]);
        return new Rect(inner.X + width, inner.Y + y, 2, Math.Max(2, lineHeight - 4));
    }

    /// <summary>The selected run of a multi-line field as one rect per line, empty when nothing is selected.</summary>
    public static IReadOnlyList<Rect> SelectionRectsMultiline(Gui gui, TextEditState state, string text,
        float fontSize, Rect inner)
    {
        var start = Math.Clamp(state.SelectionStart, 0, text.Length);
        var end = Math.Clamp(state.SelectionEnd, 0, text.Length);
        var rects = new List<Rect>();
        if (start == end)
        {
            return rects;
        }

        var font = TextEditor.MeasuringFont(gui, fontSize);
        var lineHeight = LineHeight(fontSize);
        var lines = text.Split('\n');
        var (startRow, startColumn) = TextEditor.LineAndColumn(lines, start);
        var (endRow, endColumn) = TextEditor.LineAndColumn(lines, end);
        for (var row = startRow; row <= endRow && row < lines.Length; row++)
        {
            var from = row == startRow ? startColumn : 0;
            var to = row == endRow ? endColumn : lines[row].Length;
            if (to <= from)
            {
                continue;
            }

            var x1 = inner.X + TextEditor.MeasureWidth(font, lines[row][..from]);
            var x2 = inner.X + TextEditor.MeasureWidth(font, lines[row][..to]);
            rects.Add(new Rect(x1, inner.Y + row * lineHeight, Math.Max(1f, x2 - x1), lineHeight));
        }

        return rects;
    }

    /// <summary>
    /// The line and column a caret offset falls on in newline-separated text, clamped to the text; the column is at
    /// most the line's length.
    /// </summary>
    public static (int Line, int Column, string LineText) LineAndColumn(string text, int position)
    {
        var lineStart = 0;
        var line = 0;
        while (true)
        {
            var lineEnd = text.IndexOf('\n', lineStart);
            var isLast = lineEnd < 0;
            var lineText = isLast ? text[lineStart..] : text[lineStart..lineEnd];
            if (isLast || position <= lineEnd)
            {
                return (line, Math.Clamp(position - lineStart, 0, lineText.Length), lineText);
            }

            lineStart = lineEnd + 1;
            line++;
        }
    }
}
