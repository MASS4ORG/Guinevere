namespace Guinevere;

/// <summary>Highlights INI sections, assignment keys, quoted values and comments.</summary>
public sealed class IniSyntax : ISyntaxHighlighter
{
    /// <summary>The shared INI highlighter.</summary>
    public static IniSyntax Instance { get; } = new();

    /// <inheritdoc />
    public int Tokenize(ReadOnlySpan<char> line, int state, List<SyntaxToken> tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        var first = line.Length - line.TrimStart().Length;
        if (first == line.Length) { return 0; }
        first = ScanHeader(line, first, tokens);
        ScanValues(line, first, tokens);
        return 0;
    }

    static int ScanHeader(ReadOnlySpan<char> line, int first, List<SyntaxToken> tokens)
    {
        if (line[first] == '[' && line[first..].IndexOf(']') is > 0 and var close)
        {
            tokens.Add(new(first, close + 1, SyntaxKind.Type));
            return first + close + 1;
        }
        var assignment = line.IndexOf('=');
        if (assignment > first && line[first] is not (';' or '#'))
        {
            var key = line[first..assignment].TrimEnd();
            tokens.Add(new(first, key.Length, SyntaxKind.Keyword));
            tokens.Add(new(assignment, 1, SyntaxKind.Operator));
            return assignment + 1;
        }
        return first;
    }

    static void ScanValues(ReadOnlySpan<char> line, int first, List<SyntaxToken> tokens)
    {
        for (var i = first; i < line.Length; i++)
        {
            if (line[i] is ';' or '#')
            {
                tokens.Add(new(i, line.Length - i, SyntaxKind.Comment));
                break;
            }
            if (line[i] is '\'' or '"') { ScanQuote(line, ref i, tokens); }
        }
    }

    static void ScanQuote(ReadOnlySpan<char> line, ref int i, List<SyntaxToken> tokens)
    {
        var start = i;
        var quote = line[i++];
        while (i < line.Length && line[i] != quote)
        {
            if (line[i] == '\\' && i + 1 < line.Length) { i++; }
            i++;
        }
        var end = Math.Min(i + 1, line.Length);
        tokens.Add(new(start, end - start, SyntaxKind.String));
        i = end - 1;
    }
}
