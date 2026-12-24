using System.Text.RegularExpressions;

namespace Guinevere;

/// <summary>Line-incremental highlighting for TOML, including multi-line strings and arrays.</summary>
public sealed partial class TomlSyntax : ISyntaxHighlighter
{
    const int Basic = 1, Literal = 2;
    const string KeyPart = """(?:[A-Za-z0-9_-]+|"(?:[^"\\]|\\.)*"|'[^']*')""";
    const string DottedKey = KeyPart + @"(?:\s*\.\s*" + KeyPart + ")*";

    /// <summary>The shared TOML highlighter.</summary>
    public static TomlSyntax Instance { get; } = new();

    /// <inheritdoc />
    public int Tokenize(ReadOnlySpan<char> line, int state, List<SyntaxToken> tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);

        // The low two bits hold the open multi-line string, the rest the depth of open arrays and inline tables.
        var (depth, open) = (state >> 2, state & 3);
        var i = open == 0 ? ScanHeader(line, depth, tokens) : CloseString(line, 0, 0, ref open, tokens);
        while (i < line.Length)
        {
            i = Next(line, i, ref depth, ref open, tokens);
        }

        return depth << 2 | open;
    }

    static int ScanHeader(ReadOnlySpan<char> line, int depth, List<SyntaxToken> tokens)
    {
        var first = line.Length - line.TrimStart().Length;
        var length = depth == 0 ? Header().LengthAt(line, first) : 0;
        return length > 0 ? tokens.Emit(first, length, SyntaxKind.Type) : first;
    }

    static int CloseString(ReadOnlySpan<char> line, int start, int i, ref int open, List<SyntaxToken> tokens)
    {
        var length = (open == Basic ? BasicClose() : LiteralClose()).LengthAt(line, i);
        var end = length > 0 ? i + length : line.Length;
        open = length > 0 ? 0 : open;
        return tokens.Emit(start, end - start, SyntaxKind.String);
    }

    static int Next(ReadOnlySpan<char> line, int i, ref int depth, ref int open, List<SyntaxToken> tokens)
    {
        var rest = line[i..];
        if (line[i] == '#')
        {
            return tokens.Emit(i, rest.Length, SyntaxKind.Comment);
        }

        if (rest.StartsWith("\"\"\"") || rest.StartsWith("'''"))
        {
            open = line[i] == '"' ? Basic : Literal;
            return CloseString(line, i, i + 3, ref open, tokens);
        }

        if (Key().LengthAt(line, i) is > 0 and var key)
        {
            return tokens.Emit(i, key, SyntaxKind.Keyword);
        }

        return line[i] switch
        {
            '[' or '{' => Bracket(i, 1, ref depth, tokens),
            ']' or '}' => Bracket(i, -1, ref depth, tokens),
            ',' or '.' => tokens.Emit(i, 1, SyntaxKind.Punctuation),
            '=' => tokens.Emit(i, 1, SyntaxKind.Operator),
            _ => Value(line, i, tokens),
        };
    }

    static int Bracket(int i, int step, ref int depth, List<SyntaxToken> tokens)
    {
        depth = Math.Clamp(depth + step, 0, 0xffff);
        return tokens.Emit(i, 1, SyntaxKind.Punctuation);
    }

    static int Value(ReadOnlySpan<char> line, int i, List<SyntaxToken> tokens)
    {
        if (line[i] is '"' or '\'')
        {
            var quoted = Quoted().LengthAt(line, i);
            return tokens.Emit(i, quoted > 0 ? quoted : line.Length - i, SyntaxKind.String);
        }

        if (Number().LengthAt(line, i) is > 0 and var number)
        {
            return tokens.Emit(i, number, SyntaxKind.Number);
        }

        var word = Word().LengthAt(line, i);
        var constant = word > 0 && line.Slice(i, word) is "true" or "false";
        return tokens.Emit(i, Math.Max(1, word), constant ? SyntaxKind.Constant : SyntaxKind.Plain);
    }

    [GeneratedRegex(@"\G\[\[?\s*" + DottedKey + @"\s*\]\]?(?=\s*(?:\#|$))")]
    private static partial Regex Header();

    [GeneratedRegex(@"\G" + DottedKey + @"(?=\s*=)")]
    private static partial Regex Key();

    [GeneratedRegex("""\G(?:[^\\"]|\\.|"(?!""))*"{3}""")]
    private static partial Regex BasicClose();

    [GeneratedRegex("""\G(?:[^']|'(?!''))*'{3}""")]
    private static partial Regex LiteralClose();

    [GeneratedRegex("""\G(?:"(?:[^"\\]|\\.)*"|'[^']*')""")]
    private static partial Regex Quoted();

    [GeneratedRegex("""
        \G(?:\d{4}-\d{2}-\d{2}(?:[Tt ]\d{2}:\d{2}(?::\d{2}(?:\.\d+)?)?(?:[Zz]|[+-]\d{2}:\d{2})?)?
        |\d{2}:\d{2}(?::\d{2}(?:\.\d+)?)?
        |[+-]?(?:0x[0-9a-fA-F_]+|0o[0-7_]+|0b[01_]+|inf\b|nan\b|\d[\d_]*(?:\.\d[\d_]*)?(?:[eE][+-]?\d+)?))
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Number();

    [GeneratedRegex("""\G[A-Za-z_][A-Za-z0-9_-]*""")]
    private static partial Regex Word();
}
