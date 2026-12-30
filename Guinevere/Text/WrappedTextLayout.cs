using System.Globalization;
using Meziantou.Framework;

namespace Guinevere;

/// <summary>One visual line of a wrapped message, with where it starts in the original text.</summary>
/// <param name="Text">The line's characters, as drawn.</param>
/// <param name="Start">Offset of the line's first character in the message.</param>
public readonly record struct WrappedLine(string Text, int Start);

/// <summary>A horizontal selection run inside one wrapped line, in pixels relative to the line's left edge.</summary>
/// <param name="X">Where the run starts, relative to the line's left edge.</param>
/// <param name="Width">The run's width.</param>
/// <param name="Start">The run's character offset.</param>
/// <param name="End">The first character after the run.</param>
[PublicAPI]
public readonly record struct LineSelection(float X, float Width, int Start, int End);

/// <summary>A visual line as a source range plus the marker drawn after it, such as a truncation ellipsis.</summary>
readonly record struct LineRange(int Start, int End, string Marker);

/// <summary>Width of a source range followed by a suffix that is not part of the source.</summary>
delegate float RangeMeasure(int start, int end, string suffix);

/// <summary>
/// Lays a message out into visual lines: greedy word wrap to a width, and the coordinate/offset
/// mappings that let a pane implement drag-to-select over the wrapped result. Kept free of GUI types
/// so the wrapping and hit-testing rules can be tested on their own; the pane supplies the font and
/// the rectangles.
/// </summary>
public static class WrappedTextLayout
{
    /// <summary>Pixels a line may exceed a width by, so float rounding never shortens text that fits.</summary>
    internal const float RoundingSlack = 0.05f;

    /// <summary>Height one wrapped line occupies for a given font size, matching the text renderer.</summary>
    /// <param name="fontSize">The font size the text is drawn at.</param>
    /// <returns>The line height in pixels.</returns>
    public static float LineHeight(float fontSize) => fontSize * 1.2f;

    /// <summary>
    /// Wraps text to a width by greedy word join, splitting paragraphs on newlines. Each returned line
    /// carries its offset in the original message, so a click on the line maps back to a character in
    /// the un-wrapped text.
    /// </summary>
    /// <param name="text">The message to wrap.</param>
    /// <param name="font">The font measuring the glyphs.</param>
    /// <param name="maxWidth">The width lines may occupy, in pixels.</param>
    /// <returns>The visual lines.</returns>
    public static IReadOnlyList<WrappedLine> Wrap(string text, SKFont font, float maxWidth)
    {
        ArgumentNullException.ThrowIfNull(font);
        return Wrap(text, maxWidth, line => font.MeasureText(line));
    }

    /// <summary>
    /// Wraps text using the same width measurement as the renderer, including font fallback. A word wider than the
    /// width stays whole on its own line.
    /// </summary>
    public static IReadOnlyList<WrappedLine> Wrap(string text, float maxWidth, Func<string, float> measure)
        => Wrap(text, maxWidth, measure, new TextLayoutOptions { WrapMode = TextWrapMode.Word });

    /// <summary>Wraps and truncates text with a single set of rules for measuring and drawing.</summary>
    public static IReadOnlyList<WrappedLine> Wrap(string text, float maxWidth, Func<string, float> measure,
        TextLayoutOptions options)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(measure);
        var ranges = WrapRanges(text, maxWidth, (start, end, suffix) => measure(text[start..end] + suffix),
            options);
        var lines = new List<WrappedLine>(ranges.Count);
        foreach (var range in ranges)
        {
            lines.Add(new WrappedLine(text[range.Start..range.End] + range.Marker, range.Start));
        }

        return lines;
    }

    /// <summary>
    /// The wrapping and truncation rules over source offsets, so styled text whose width depends on where a
    /// range sits can share them with plain text; an empty <paramref name="buffer"/> takes the lines when no
    /// truncation or splitting replaces them.
    /// </summary>
    internal static List<LineRange> WrapRanges(string text, float maxWidth, RangeMeasure measure,
        TextLayoutOptions options, List<LineRange>? buffer = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.LineHeight <= 0f || options.MaxLines < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options));
        }

        var mode = maxWidth > 0f ? options.WrapMode : TextWrapMode.None;
        var lines = buffer ?? [];
        var paragraphStart = 0;
        while (true)
        {
            var separator = text.AsSpan(paragraphStart).IndexOfAny(UnicodeTextBoundaries.LineSeparators);
            var paragraphEnd = separator < 0 ? text.Length : paragraphStart + separator;
            AppendLines(lines, text, paragraphStart, paragraphEnd, measure, maxWidth, mode);
            if (separator < 0)
            {
                break;
            }

            paragraphStart = UnicodeTextBoundaries.AfterSeparator(text, paragraphEnd);
        }

        if (mode == TextWrapMode.WordThenCharacter)
        {
            lines = SplitWideLines(lines, text, measure, maxWidth);
        }
        else if (mode == TextWrapMode.None && maxWidth > 0f && !options.Overflow)
        {
            ShortenWideLines(lines, options.Ellipsis, text, maxWidth, measure);
        }

        return LimitLines(lines, text, maxWidth, measure, options);
    }

    static void AppendLines(List<LineRange> lines, string text, int start, int end, RangeMeasure measure,
        float maxWidth, TextWrapMode mode)
    {
        switch (mode)
        {
            case TextWrapMode.None:
                lines.Add(new LineRange(start, end, ""));
                break;
            case TextWrapMode.Character:
                AppendCharacters(lines, text, start, end, measure, maxWidth);
                break;
            default:
                AppendParagraph(lines, text, start, end, measure, maxWidth);
                break;
        }
    }

    /// <summary>Splits lines wider than the width by character; lines that all fit are returned as they are.</summary>
    static List<LineRange> SplitWideLines(List<LineRange> lines, string text, RangeMeasure measure, float maxWidth)
    {
        List<LineRange>? split = null;
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (measure(line.Start, line.End, "") > maxWidth)
            {
                split ??= lines.GetRange(0, i);
                AppendCharacters(split, text, line.Start, line.End, measure, maxWidth);
            }
            else
            {
                split?.Add(line);
            }
        }

        return split ?? lines;
    }

    /// <summary>
    /// Ends every line wider than the width in the marker. The cut is found by bisection, so a long line does not
    /// cost one measurement per character.
    /// </summary>
    static void ShortenWideLines(List<LineRange> lines, string marker, string text, float maxWidth,
        RangeMeasure measure)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (measure(line.Start, line.End, "") <= maxWidth + RoundingSlack)
            {
                continue;
            }

            var fits = line.Start;
            var tooWide = line.End;
            while (tooWide - fits > 1)
            {
                var middle = (fits + tooWide) / 2;
                (fits, tooWide) = measure(line.Start, middle, "") > maxWidth ? (fits, middle) : (middle, tooWide);
            }

            // One past the cut, so a cut inside a grapheme moves back to the grapheme's start.
            var end = Math.Max(line.Start, UnicodeTextBoundaries.AdjacentGrapheme(text, tooWide, forward: false));
            lines[i] = FitMarker(line with { End = end }, marker, text, maxWidth, measure);
        }
    }

    static void AppendCharacters(List<LineRange> lines, string text, int start, int end, RangeMeasure measure,
        float maxWidth)
    {
        if (start == end)
        {
            lines.Add(new LineRange(start, start, ""));
            return;
        }

        var boundaries = StringInfo.ParseCombiningCharacters(text[start..end]);
        var lineStart = 0;
        for (var i = 1; i < boundaries.Length; i++)
        {
            var next = i + 1 < boundaries.Length ? boundaries[i + 1] : end - start;
            if (measure(start + lineStart, start + next, "") <= maxWidth)
            {
                continue;
            }

            lines.Add(new LineRange(start + lineStart, start + boundaries[i], ""));
            lineStart = boundaries[i];
        }

        lines.Add(new LineRange(start + lineStart, end, ""));
    }

    static List<LineRange> LimitLines(List<LineRange> lines, string text, float maxWidth, RangeMeasure measure,
        TextLayoutOptions options)
    {
        if (options.MaxLines == 0 || lines.Count <= options.MaxLines)
        {
            return lines;
        }

        var visible = lines.GetRange(0, options.MaxLines);
        var last = visible[^1];
        var marker = options.Ellipsis;
        visible[^1] = maxWidth > 0f ? FitMarker(last, marker, text, maxWidth, measure) : last with { Marker = marker };
        return visible;
    }

    /// <summary>Shortens the marker, then the line, until both fit the width.</summary>
    static LineRange FitMarker(LineRange line, string marker, string text, float maxWidth, RangeMeasure measure)
    {
        var end = line.End;
        while (marker.Length > 0 && measure(end, end, marker) > maxWidth)
        {
            marker = marker[..UnicodeTextBoundaries.AdjacentGrapheme(marker, marker.Length, forward: false)];
        }

        while (end > line.Start && measure(line.Start, end, marker) > maxWidth)
        {
            end = Math.Max(line.Start, UnicodeTextBoundaries.AdjacentGrapheme(text, end, forward: false));
        }

        return line with { End = end, Marker = marker };
    }

    static void AppendParagraph(List<LineRange> lines, string text, int paragraphStart, int paragraphEnd,
        RangeMeasure measure, float maxWidth)
    {
        var paragraph = text.AsSpan(paragraphStart, paragraphEnd - paragraphStart);
        var content = paragraph.TrimStart(' ');
        if (content.IsEmpty)
        {
            lines.Add(new LineRange(paragraphStart, paragraphStart, ""));
            return;
        }

        var start = paragraphEnd - content.Length;
        var lineStart = start;
        var nextLineStart = start;
        var lineEnd = start;
        foreach (var lineBreak in Unicode.EnumerateLineBreaks(content))
        {
            var next = start + lineBreak.Index;
            var end = start + content[..lineBreak.Index].TrimEnd(' ').Length;
            if (lineEnd > lineStart && measure(lineStart, end, "") > maxWidth)
            {
                lines.Add(new LineRange(lineStart, lineEnd, ""));
                lineStart = nextLineStart;
            }

            lineEnd = end;
            nextLineStart = next;
        }

        lines.Add(new LineRange(lineStart, lineEnd, ""));
    }

    /// <summary>The character offset nearest a point on one wrapped line.</summary>
    /// <param name="font">Font the line is measured with.</param>
    /// <param name="line">The line's text.</param>
    /// <param name="clickX">The x to locate, relative to the line's left edge.</param>
    /// <returns>The column within the line.</returns>
    public static int PositionInLine(SKFont font, string line, float clickX)
    {
        ArgumentNullException.ThrowIfNull(font);
        return PositionInLine(text => font.MeasureText(text), line, clickX);
    }

    /// <summary>The nearest character offset using the renderer's width measurement.</summary>
    public static int PositionInLine(Func<string, float> measure, string line, float clickX)
    {
        ArgumentNullException.ThrowIfNull(measure);
        if (string.IsNullOrEmpty(line))
        {
            return 0;
        }

        var best = 0;
        var bestDistance = float.MaxValue;

        for (var index = 0; index <= line.Length; index++)
        {
            var distance = Math.Abs(clickX - measure(line[..index]));
            if (distance >= bestDistance)
            {
                continue;
            }

            best = index;
            bestDistance = distance;
        }

        return best;
    }

    /// <summary>
    /// The run of <paramref name="selectionStart"/>..<paramref name="selectionEnd"/> that falls inside
    /// the given line, or null when that line holds no selected characters.
    /// </summary>
    /// <param name="font">Font measuring the line's prefix widths.</param>
    /// <param name="line">The wrapped line, with its offset in the message.</param>
    /// <param name="selectionStart">The selection's lower bound.</param>
    /// <param name="selectionEnd">The selection's upper bound.</param>
    /// <returns>The highlight run, or null when the line is entirely outside the selection.</returns>
    public static LineSelection? SelectionOn(SKFont font, WrappedLine line, int selectionStart, int selectionEnd)
    {
        ArgumentNullException.ThrowIfNull(font);
        return SelectionOn(text => font.MeasureText(text), line, selectionStart, selectionEnd);
    }

    /// <summary>Measures a selection run using the renderer's width measurement.</summary>
    public static LineSelection? SelectionOn(Func<string, float> measure, WrappedLine line,
        int selectionStart, int selectionEnd)
    {
        ArgumentNullException.ThrowIfNull(measure);

        var from = Math.Max(line.Start, selectionStart);
        var to = Math.Min(line.Start + line.Text.Length, selectionEnd);
        if (from >= to)
        {
            return null;
        }

        var x = measure(line.Text[..(from - line.Start)]);
        var width = measure(line.Text[..(to - line.Start)]) - x;
        return new LineSelection(x, Math.Max(1f, width), from, to);
    }
}
