namespace Guinevere;

/// <summary>Line-incremental highlighting for Markdown, including fenced code blocks.</summary>
public sealed class MarkdownSyntax : ISyntaxHighlighter
{
    /// <summary>The shared Markdown highlighter.</summary>
    public static MarkdownSyntax Instance { get; } = new();

    /// <inheritdoc />
    public int Tokenize(ReadOnlySpan<char> line, int state, List<SyntaxToken> tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        var trimmed = line.TrimStart();
        var indent = line.Length - trimmed.Length;
        var marker = state == 0 ? (trimmed.IsEmpty ? '\0' : trimmed[0]) : (char)(state & 0xff);
        var count = CountRun(trimmed, 0, marker);
        if (state != 0) { return ScanFenceContent(line, trimmed, indent, count, state, tokens); }
        if (IsFenceStart(trimmed, indent, marker, count))
        {
            tokens.Add(new SyntaxToken(indent, trimmed.Length, SyntaxKind.String));
            return (Math.Min(count, 0x7fffff) << 8) | marker;
        }
        if (IsHeading(trimmed, indent, marker, count))
        {
            tokens.Add(new SyntaxToken(indent, trimmed.Length, SyntaxKind.Keyword));
            return 0;
        }
        ScanInline(line, tokens);
        return 0;
    }

    static int CountRun(ReadOnlySpan<char> line, int start, char marker)
    {
        var count = 0;
        while (start + count < line.Length && line[start + count] == marker) { count++; }
        return count;
    }

    static int ScanFenceContent(ReadOnlySpan<char> line, ReadOnlySpan<char> trimmed, int indent, int count,
        int state, List<SyntaxToken> tokens)
    {
        if (!line.IsEmpty) { tokens.Add(new SyntaxToken(0, line.Length, SyntaxKind.String)); }
        return indent <= 3 && count >= (state >> 8) && trimmed[count..].Trim().IsEmpty ? 0 : state;
    }

    static bool IsFenceStart(ReadOnlySpan<char> trimmed, int indent, char marker, int count) =>
        indent <= 3 && marker is '`' or '~' && count >= 3
        && (marker != '`' || !trimmed[count..].Contains('`'));

    static bool IsHeading(ReadOnlySpan<char> trimmed, int indent, char marker, int count) =>
        indent <= 3 && marker == '#' && count <= 6 && count > 0
        && (count == trimmed.Length || char.IsWhiteSpace(trimmed[count]));

    static void ScanInline(ReadOnlySpan<char> line, List<SyntaxToken> tokens)
    {
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == '\\' && i + 1 < line.Length) { i++; continue; }
            if (line[i] == '`') { ScanCode(line, ref i, tokens); }
            else if (line[i] == '[') { ScanLink(line, ref i, tokens); }
        }
    }

    static void ScanCode(ReadOnlySpan<char> line, ref int i, List<SyntaxToken> tokens)
    {
        var length = CountRun(line, i, '`');
        var end = i + length;
        while (end < line.Length)
        {
            if (line[end] != '`') { end++; continue; }
            var run = CountRun(line, end, '`');
            if (run == length) { break; }
            end += run;
        }
        if (end < line.Length)
        {
            tokens.Add(new SyntaxToken(i, end + length - i, SyntaxKind.String));
            i = end + length - 1;
        }
        else { i += length - 1; }
    }

    static void ScanLink(ReadOnlySpan<char> line, ref int i, List<SyntaxToken> tokens)
    {
        var end = line[(i + 1)..].IndexOf("](", StringComparison.Ordinal);
        if (end < 0) { return; }
        var close = line[(i + end + 3)..].IndexOf(')');
        if (close < 0) { return; }
        var length = end + close + 4;
        tokens.Add(new SyntaxToken(i, length, SyntaxKind.Function));
        i += length - 1;
    }
}
