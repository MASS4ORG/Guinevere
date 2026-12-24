namespace Guinevere;

/// <summary>Line-incremental highlighting for XML and XML-based project files.</summary>
public sealed class XmlSyntax : ISyntaxHighlighter
{
    internal const int Tag = 1;
    const int Single = 2, Double = 3, Comment = 4, Cdata = 5, Processing = 6;

    /// <summary>The shared XML highlighter.</summary>
    public static XmlSyntax Instance { get; } = new();

    /// <inheritdoc />
    public int Tokenize(ReadOnlySpan<char> line, int state, List<SyntaxToken> tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        var i = 0;
        while (i < line.Length)
        {
            ScanNext(line, ref i, ref state, tokens);
        }
        return state;
    }

    internal static void ScanNext(ReadOnlySpan<char> line, ref int i, ref int state, List<SyntaxToken> tokens)
    {
        if (IsDelimitedState(state))
        {
            ScanDelimited(line, ref i, ref state, 0, tokens);
        }
        else if (state is Single or Double)
        {
            ScanQuote(line, ref i, ref state, false, tokens);
        }
        else if (state == 0 && line[i] == '<')
        {
            ScanOpening(line, ref i, ref state, tokens);
        }
        else if (state != Tag || !ScanTag(line, ref i, ref state, tokens))
        {
            ScanEntityOrAdvance(line, ref i, tokens);
        }
    }

    static bool IsDelimitedState(int state) => state is Comment or Cdata or Processing;

    static void ScanDelimited(ReadOnlySpan<char> line, ref int i, ref int state, int prefix,
        List<SyntaxToken> tokens)
    {
        var close = state == Comment ? "-->" : state == Cdata ? "]]>" : "?>";
        var found = line[(i + prefix)..].IndexOf(close, StringComparison.Ordinal);
        var end = found < 0 ? line.Length : i + prefix + found + close.Length;
        tokens.Add(new SyntaxToken(i, end - i, state == Comment ? SyntaxKind.Comment : SyntaxKind.String));
        i = end;
        if (found >= 0) { state = 0; }
    }

    static void ScanQuote(ReadOnlySpan<char> line, ref int i, ref int state, bool opening,
        List<SyntaxToken> tokens)
    {
        var start = i;
        var quote = opening ? line[i++] : state == Single ? '\'' : '"';
        var found = line[i..].IndexOf(quote);
        var end = found < 0 ? line.Length : i + found + 1;
        tokens.Add(new SyntaxToken(start, end - start, SyntaxKind.String));
        i = end;
        state = found >= 0 ? Tag : quote == '\'' ? Single : Double;
    }

    static void ScanOpening(ReadOnlySpan<char> line, ref int i, ref int state, List<SyntaxToken> tokens)
    {
        var rest = line[i..];
        var prefix = rest.StartsWith("<!--") ? 4 : rest.StartsWith("<![CDATA[") ? 9
            : rest.StartsWith("<?") ? 2 : 0;
        if (prefix > 0)
        {
            state = prefix == 4 ? Comment : prefix == 9 ? Cdata : Processing;
            ScanDelimited(line, ref i, ref state, prefix, tokens);
            return;
        }
        tokens.Add(new SyntaxToken(i++, 1, SyntaxKind.Punctuation));
        state = Tag;
    }

    static bool ScanTag(ReadOnlySpan<char> line, ref int i, ref int state, List<SyntaxToken> tokens)
    {
        if (line[i] is '\'' or '"')
        {
            ScanQuote(line, ref i, ref state, true, tokens);
            return true;
        }
        if (line[i] == '>')
        {
            tokens.Add(new SyntaxToken(i++, 1, SyntaxKind.Punctuation));
            state = 0;
            return true;
        }
        if (!IsNameStart(line[i])) { return false; }
        var start = i++;
        while (i < line.Length && IsNamePart(line[i])) { i++; }
        tokens.Add(new SyntaxToken(start, i - start, SyntaxKind.Type));
        return true;
    }

    static bool IsNameStart(char c) => char.IsLetter(c) || c is '_' or ':';

    static bool IsNamePart(char c) => char.IsLetterOrDigit(c) || c is '_' or ':' or '-' or '.';

    static void ScanEntityOrAdvance(ReadOnlySpan<char> line, ref int i, List<SyntaxToken> tokens)
    {
        if (line[i] == '&')
        {
            var end = line[i..].IndexOf(';');
            if (end > 0)
            {
                tokens.Add(new SyntaxToken(i, end + 1, SyntaxKind.Constant));
                i += end + 1;
                return;
            }
        }
        i++;
    }
}
