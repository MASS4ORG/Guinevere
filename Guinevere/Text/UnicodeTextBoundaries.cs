using System.Buffers;
using System.Globalization;
using System.Text;
using Meziantou.Framework;

namespace Guinevere;

/// <summary>Unicode line, word, and grapheme boundaries in logical UTF-16 offsets.</summary>
static class UnicodeTextBoundaries
{
    internal static SearchValues<char> LineSeparators { get; } = SearchValues.Create("\r\n\v\f\u0085\u2028\u2029");

    internal static SearchValues<char> ParagraphSeparators { get; } =
        SearchValues.Create("\r\n\u001C\u001D\u001E\u0085\u2029");

    internal static int AfterSeparator(string text, int at) =>
        text[at] == '\r' && at + 1 < text.Length && text[at + 1] == '\n' ? at + 2 : at + 1;

    internal static int AdjacentGrapheme(string text, int offset, bool forward)
    {
        var at = Math.Clamp(offset, 0, text.Length);
        if (at == 0 && !forward)
        {
            return at;
        }

        for (var start = 0; start < text.Length;)
        {
            var end = start + StringInfo.GetNextTextElementLength(text, start);
            if (forward ? end > at : end >= at)
            {
                return forward ? end : start;
            }

            start = end;
        }

        return text.Length;
    }

    /// <summary>Finds the word segment that contains a UTF-16 offset.</summary>
    internal static (int Start, int End) WordAt(string text, int index)
    {
        if (text.Length == 0)
        {
            return (0, 0);
        }

        var at = Math.Clamp(index, 0, text.Length - 1);
        foreach (var (start, end) in Segments(text))
        {
            if (at >= start && at < end)
            {
                return IdentifierSegment(text, start, end, at);
            }
        }

        return (at, at + 1);
    }

    /// <summary>Moves to the start of the preceding word or the word containing the caret.</summary>
    internal static int WordLeft(string text, int offset)
    {
        var at = Math.Clamp(offset, 0, text.Length);
        var segments = Segments(text);
        for (var i = segments.Count - 1; i >= 0; i--)
        {
            var (start, end) = segments[i];
            if (start < at && !text.AsSpan(start, end - start).IsWhiteSpace())
            {
                return start;
            }
        }

        return 0;
    }

    /// <summary>Moves past a word and its trailing whitespace, or past the whitespace at the caret.</summary>
    internal static int WordRight(string text, int offset)
    {
        var at = Math.Clamp(offset, 0, text.Length);
        var foundWord = false;
        foreach (var (start, end) in Segments(text))
        {
            if (end <= at)
            {
                continue;
            }

            if (text.AsSpan(start, end - start).IsWhiteSpace())
            {
                return end;
            }

            if (foundWord)
            {
                break;
            }

            foundWord = true;
            at = end;
        }

        return at;
    }

    // Pointer selection treats dots between identifier components as separate segments.
    static (int Start, int End) IdentifierSegment(string text, int start, int end, int at)
    {
        for (var i = start + 1; i < end - 1; i++)
        {
            if (text[i] != '.' || !char.IsAsciiLetterOrDigit(text[i - 1]) || !char.IsAsciiLetterOrDigit(text[i + 1])
                || (!char.IsAsciiLetter(text[i - 1]) && !char.IsAsciiLetter(text[i + 1])))
            {
                continue;
            }

            if (i == at)
            {
                return (i, i + 1);
            }

            if (i > at)
            {
                return (start, i);
            }

            start = i + 1;
        }

        return (start, end);
    }

    static List<(int Start, int End)> Segments(string text)
    {
        var result = new List<(int Start, int End)>();
        var offset = 0;
        while (offset < text.Length)
        {
            var engine = DictionaryFor(text, offset);
            var runEnd = offset + StringInfo.GetNextTextElementLength(text, offset);
            while (runEnd < text.Length && DictionaryFor(text, runEnd) == engine)
            {
                runEnd += StringInfo.GetNextTextElementLength(text, runEnd);
            }

            if (engine is null)
            {
                foreach (var range in Unicode.EnumerateWordBoundaries(text.AsSpan(offset, runEnd - offset)))
                {
                    var (start, length) = range.GetOffsetAndLength(runEnd - offset);
                    AddSegment(result, text, offset + start, offset + start + length);
                }
            }
            else
            {
                AddDictionarySegments(result, engine, text, offset, runEnd);
            }

            offset = runEnd;
        }

        return result;
    }

    static void AddDictionarySegments(List<(int Start, int End)> segments, IcuDictionaryBreakEngine engine,
        string text, int start, int end)
    {
        var run = text.AsSpan(start, end - start);
        var breaks = new int[run.Length];
        var count = engine.FindBreaks(run, breaks);
        var boundary = start;
        var segmentStart = start;
        for (var i = 0; i < count; i++)
        {
            var next = start + breaks[i];
            while (boundary < next)
            {
                boundary += StringInfo.GetNextTextElementLength(text, boundary);
            }

            if (boundary == next && segmentStart < next && next < end)
            {
                AddSegment(segments, text, segmentStart, next);
                segmentStart = next;
            }
        }

        AddSegment(segments, text, segmentStart, end);
    }

    static void AddSegment(List<(int Start, int End)> segments, string text, int start, int end)
    {
        if (segments.Count > 0 && text.AsSpan(start, end - start).IsWhiteSpace())
        {
            var prior = segments[^1];
            if (prior.End == start && text.AsSpan(prior.Start, prior.End - prior.Start).IsWhiteSpace())
            {
                segments[^1] = (prior.Start, end);
                return;
            }
        }

        segments.Add((start, end));
    }

    static IcuDictionaryBreakEngine? DictionaryFor(string text, int offset) =>
        Rune.TryGetRuneAt(text, offset, out var rune) ? IcuDictionaryBreakEngine.GetEngine(rune.Value) : null;
}
