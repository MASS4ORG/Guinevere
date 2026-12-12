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
        if (UsesLayout(gui, text))
        {
            var layout = gui.LayoutPlainText(text, size: fontSize);
            var origin = TextEditor.LayoutOrigin(gui, layout, inner);
            var caret = new TextCaret(state.CursorPosition, state.CaretTrailing);
            return new Rect(origin.X + layout.CaretBounds(caret).X, inner.Y, CaretWidth, inner.H);
        }

        var font = TextEditor.MeasuringFont(gui, fontSize);
        var before = text[..Math.Min(state.CursorPosition, text.Length)];
        var x = TextEditor.TextOriginX(gui, font, text, inner) + TextEditor.MeasureWidth(font, before);
        return new Rect(x, inner.Y, CaretWidth, inner.H);
    }

    /// <summary>The visible selection rectangles in a single-line field.</summary>
    public static IReadOnlyList<Rect> SelectionRects(Gui gui, TextEditState state, string text, float fontSize,
        Rect inner)
    {
        if (!state.HasSelection)
        {
            return [];
        }

        if (!UsesLayout(gui, text))
        {
            return SelectionRect(gui, state, text, fontSize, inner) is { } rect ? [rect] : [];
        }

        var layout = gui.LayoutPlainText(text, size: fontSize);
        var origin = TextEditor.LayoutOrigin(gui, layout, inner);
        return layout.RangeBounds(state.SelectionStart, state.SelectionEnd)
            .Select(rect => new Rect(origin.X + rect.X, inner.Y, rect.W, inner.H)).ToArray();
    }

    /// <summary>The selected run of a single-line field, or null when nothing is selected.</summary>
    public static Rect? SelectionRect(Gui gui, TextEditState state, string text, float fontSize, Rect inner)
    {
        if (!state.HasSelection)
        {
            return null;
        }

        if (UsesLayout(gui, text))
        {
            var rects = SelectionRects(gui, state, text, fontSize, inner);
            if (rects.Count == 0)
            {
                return null;
            }

            var left = rects.Min(static rect => rect.X);
            var right = rects.Max(static rect => rect.X + rect.W);
            return new Rect(left, inner.Y, right - left, inner.H);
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
        if (UsesLayout(gui, text))
        {
            var layout = gui.LayoutPlainText(text, size: fontSize);
            var origin = TextEditor.LayoutOrigin(gui, layout, inner);
            var rect = layout.CaretBounds(new TextCaret(state.CursorPosition, state.CaretTrailing));
            var top = origin.Y + rect.Y;
            return top < inner.Y + inner.H ? new Rect(origin.X + rect.X, top, CaretWidth, rect.H) : null;
        }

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

    /// <summary>The visually contiguous selection rectangles of a multi-line field.</summary>
    public static IReadOnlyList<Rect> SelectionRectsMultiline(Gui gui, TextEditState state, string text,
        float fontSize, Rect inner)
    {
        var start = Math.Clamp(state.SelectionStart, 0, text.Length);
        var end = Math.Clamp(state.SelectionEnd, 0, text.Length);
        if (start == end)
        {
            return [];
        }

        if (UsesLayout(gui, text))
        {
            var layout = gui.LayoutPlainText(text, size: fontSize);
            var origin = TextEditor.LayoutOrigin(gui, layout, inner);
            return layout.RangeBounds(start, end)
                .Select(rect => new Rect(origin.X + rect.X, origin.Y + rect.Y, rect.W, rect.H)).ToArray();
        }

        var rects = new List<Rect>();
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

    internal static bool UsesLayout(Gui gui, string text) => gui.TextShaper is IDirectionalTextShaper
        || gui.CurrentNodeScope.Get<LayoutNodeScopeTextLayout>().Value.Direction == TextDirection.RightToLeft
        || !System.Text.Ascii.IsValid(text);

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
