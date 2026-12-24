namespace Guinevere;

/// <summary>Line-incremental highlighting for HTML: tags, unquoted attributes and raw script and style text.</summary>
public sealed class HtmlSyntax : ISyntaxHighlighter
{
    // The low byte of the state is the XML state; above it, which raw-text element is open.
    const int Script = 1, Style = 2;

    /// <summary>The shared HTML highlighter.</summary>
    public static HtmlSyntax Instance { get; } = new();

    /// <inheritdoc />
    public int Tokenize(ReadOnlySpan<char> line, int state, List<SyntaxToken> tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        var (xml, raw) = (state & 0xff, state >> 8);
        var i = 0;
        while (i < line.Length)
        {
            if (xml == 0 && raw != 0)
            {
                // shortcut: script and style content stays plain, embed their highlighters when wanted.
                var close = line[i..].IndexOf(raw == Script ? "</script" : "</style",
                    StringComparison.OrdinalIgnoreCase);
                if (close < 0)
                {
                    break;
                }

                i += close;
                raw = 0;
            }

            if (xml == 0 && line[i] == '<')
            {
                if (line[(i + 1)..] is not [var next, ..] || !(char.IsAsciiLetter(next) || next is '/' or '!' or '?'))
                {
                    i++;
                    continue;
                }

                raw = Opens(line[i..], "<script") ? Script : Opens(line[i..], "<style") ? Style : 0;
            }

            if (xml == XmlSyntax.Tag && line[i] == '=')
            {
                i = Unquoted(line, i, tokens);
            }
            else
            {
                XmlSyntax.ScanNext(line, ref i, ref xml, tokens);
            }
        }

        return xml | raw << 8;
    }

    static bool Opens(ReadOnlySpan<char> rest, string tag) =>
        rest.StartsWith(tag, StringComparison.OrdinalIgnoreCase)
        && (rest.Length == tag.Length || char.IsWhiteSpace(rest[tag.Length]) || rest[tag.Length] is '>' or '/');

    /// <summary>Consumes <c>=</c> and an unquoted attribute value after it.</summary>
    static int Unquoted(ReadOnlySpan<char> line, int i, List<SyntaxToken> tokens)
    {
        i = tokens.Emit(i, 1, SyntaxKind.Operator);
        while (i < line.Length && char.IsWhiteSpace(line[i]))
        {
            i++;
        }

        var end = i;
        if (end < line.Length && line[end] is not ('"' or '\''))
        {
            while (end < line.Length && !char.IsWhiteSpace(line[end]) && line[end] != '>')
            {
                end++;
            }
        }

        return tokens.Emit(i, end - i, SyntaxKind.String);
    }
}
