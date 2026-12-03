namespace Guinevere;

/// <summary>Reads and writes colors as the hexadecimal text people copy between tools.</summary>
public static class ColorText
{
    /// <summary>
    /// Parses <c>#rgb</c>, <c>#rgba</c>, <c>#rrggbb</c> or <c>#rrggbbaa</c>, with or without <c>#</c> or <c>0x</c>,
    /// ignoring surrounding whitespace and quotes.
    /// </summary>
    /// <param name="text">The text to parse.</param>
    /// <param name="color">The parsed color.</param>
    /// <returns>Whether the text holds a color.</returns>
    public static bool TryParse(string? text, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var span = text.AsSpan().Trim().Trim("\"'`").Trim();
        if (span.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            span = span[2..];
        }

        return Color.TryParseHex(span.ToString(), out color);
    }

    /// <summary>Formats as lowercase <c>#rrggbbaa</c>, or <c>#rrggbb</c> without <paramref name="alpha"/>.</summary>
    public static string ToHex(Color color, bool alpha = true) => color.ToHex(alpha);

    /// <summary>
    /// Counts the hexadecimal digits in <paramref name="text"/>, ignoring <c>#</c> and whitespace.
    /// </summary>
    /// <returns>The digit count, or -1 when the text holds any other character.</returns>
    public static int HexDigitCount(string text)
    {
        var count = 0;
        foreach (var c in text)
        {
            if (Uri.IsHexDigit(c))
            {
                count++;
            }
            else if (c != '#' && !char.IsWhiteSpace(c))
            {
                return -1;
            }
        }

        return count;
    }
}
