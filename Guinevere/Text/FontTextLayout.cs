using System.Globalization;
using System.Text;

namespace Guinevere;

readonly record struct FontRun(string Text, Font Font);

/// <summary>
/// A source range drawn with one font; hidden ranges are kept for offsets but never drawn, and missing ranges hold
/// characters no font can render.
/// </summary>
readonly record struct FontRange(int Start, int End, Font Font, bool Hidden, bool Missing = false);

/// <summary>Splits Unicode scalars into shared drawing and measurement runs without shaping.</summary>
static class FontTextLayout
{
    internal static List<FontRun> Create(string text, Font mainFont, Font widgetFont, Font iconFont,
        FontCache? cache = null)
    {
        text = WithoutVariationSelectors(text);
        if (text.Length == 0)
        {
            return [];
        }

        Font[]? fallbackFonts = null;
        var runs = new List<FontRun>();
        Font? currentFont = null;
        var start = 0;
        var offset = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            var selected = SelectFont(rune, mainFont, ref fallbackFonts, widgetFont, iconFont, cache);
            if (currentFont is not null && selected != currentFont)
            {
                runs.Add(new FontRun(text[start..offset], currentFont));
                start = offset;
            }
            currentFont = selected;
            offset += rune.Utf16SequenceLength;
        }
        if (currentFont is not null)
        {
            runs.Add(new FontRun(text[start..], currentFont));
        }

        return runs;
    }

    /// <summary>
    /// Splits <c>text[start..end]</c> by fallback font while keeping source offsets: variation selectors become
    /// hidden zero-width ranges instead of being removed, and characters no font has become missing ranges.
    /// </summary>
    internal static void AppendRanges(List<FontRange> ranges, string text, int start, int end, Font mainFont,
        Font widgetFont, Font iconFont, FontCache? cache = null)
    {
        Font[]? fallbackFonts = null;
        FontRange? current = null;
        var offset = start;
        while (offset < end)
        {
            if (text[offset] is >= ' ' and <= '~' && (offset + 1 == end || text[offset + 1] < 0x80))
            {
                var rune = new Rune(text[offset]);
                var font = SelectFont(rune, mainFont, ref fallbackFonts, widgetFont, iconFont, cache);
                var asciiMissing = font.SkFont.GetGlyph(rune.Value) == 0;
                current = Extend(ranges, current, new FontRange(offset, offset, font, false, asciiMissing));
                offset++;
                continue;
            }

            var length = StringInfo.GetNextTextElementLength(text.AsSpan(offset, end - offset));
            var element = text.AsSpan(offset, length);
            var selected = SelectElementFont(element, mainFont, ref fallbackFonts, widgetFont, iconFont, cache);
            foreach (var rune in element.EnumerateRunes())
            {
                current = Extend(ranges, current, ClassifyRune(rune, selected, offset));
                offset += rune.Utf16SequenceLength;
            }
        }

        if (current is { } last)
        {
            ranges.Add(last with { End = end });
        }
    }

    static FontRange ClassifyRune(Rune rune, Font selected, int offset)
    {
        var format = Rune.GetUnicodeCategory(rune) == UnicodeCategory.Format;
        var hidden = IsVariationSelector(rune) || Rune.IsControl(rune)
            || format && rune.Value is not (0x200c or 0x200d);
        var missing = !hidden && !format && selected.SkFont.GetGlyph(rune.Value) == 0;
        return new FontRange(offset, offset, selected, hidden, missing);
    }

    /// <summary>Chooses one face for a text element when a face covers all of its visible scalars.</summary>
    static Font SelectElementFont(ReadOnlySpan<char> element, Font primary, ref Font[]? fallbacks, Font widget,
        Font emoji, FontCache? cache)
    {
        if (CoversElement(primary, element))
        {
            return primary;
        }

        fallbacks ??= FallbackFonts(primary, widget, emoji, cache);
        foreach (var font in fallbacks)
        {
            if (CoversElement(font, element))
            {
                return font;
            }
        }

        foreach (var rune in element.EnumerateRunes())
        {
            if (!Rune.IsControl(rune) && !IsVariationSelector(rune))
            {
                return SelectFont(rune, primary, ref fallbacks, widget, emoji, cache);
            }
        }

        return primary;
    }

    static bool CoversElement(Font font, ReadOnlySpan<char> element)
    {
        foreach (var rune in element.EnumerateRunes())
        {
            if (!Rune.IsControl(rune) && !IsVariationSelector(rune)
                && Rune.GetUnicodeCategory(rune) != UnicodeCategory.Format && font.SkFont.GetGlyph(rune.Value) == 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Keeps the current range when the next rune matches it, else closes it and starts the next.</summary>
    static FontRange Extend(List<FontRange> ranges, FontRange? current, FontRange next)
    {
        if (current is not { } run)
        {
            return next;
        }

        if (SameKind(run, next))
        {
            return run;
        }

        ranges.Add(run with { End = next.Start });
        return next;
    }

    static bool SameKind(FontRange run, FontRange next) =>
        run.Font == next.Font && run.Hidden == next.Hidden && run.Missing == next.Missing;

    static Font[] FallbackFonts(Font primary, Font widget, Font emoji, FontCache? cache)
    {
        var fonts = new List<Font>(primary.Fallbacks.Count + widget.Fallbacks.Count + emoji.Fallbacks.Count + 2);
        foreach (var font in primary.Fallbacks)
        {
            fonts.Add(font.Resized(primary.Size, cache));
        }

        fonts.Add(widget.Resized(primary.Size, cache));
        foreach (var font in widget.Fallbacks)
        {
            fonts.Add(font.Resized(primary.Size, cache));
        }

        fonts.Add(emoji);
        foreach (var font in emoji.Fallbacks)
        {
            fonts.Add(font.Resized(primary.Size, cache));
        }

        return [.. fonts];
    }

    static Font SelectFont(Rune rune, Font primary, ref Font[]? fallbacks, Font widget, Font lastResort,
        FontCache? cache)
    {
        if (primary.SkFont.GetGlyph(rune.Value) != 0)
        {
            return primary;
        }

        fallbacks ??= FallbackFonts(primary, widget, lastResort, cache);
        foreach (var fallback in fallbacks)
        {
            if (fallback.SkFont.GetGlyph(rune.Value) != 0)
            {
                return fallback;
            }
        }

        return lastResort;
    }

    static string WithoutVariationSelectors(string text)
    {
        var first = -1;
        var offset = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            if (IsVariationSelector(rune)) { first = offset; break; }
            offset += rune.Utf16SequenceLength;
        }
        if (first < 0)
        {
            return text;
        }

        var builder = new StringBuilder(text[..first]);
        foreach (var rune in text.AsSpan(first).EnumerateRunes())
        {
            if (!IsVariationSelector(rune))
            {
                builder.Append(rune.ToString());
            }
        }

        return builder.ToString();
    }

    static bool IsVariationSelector(Rune rune) => rune.Value is >= 0xfe00 and <= 0xfe0f
        or >= 0xe0100 and <= 0xe01ef;

}
