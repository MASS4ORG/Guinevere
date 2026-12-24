using System.Text.RegularExpressions;

namespace Guinevere;

/// <summary>Line-incremental highlighting for CSS, and for SCSS and Less with their line comments.</summary>
public sealed partial class CssSyntax : ISyntaxHighlighter
{
    readonly bool _lineComments;

    CssSyntax(bool lineComments) => _lineComments = lineComments;

    /// <summary>The shared CSS highlighter.</summary>
    public static CssSyntax Css { get; } = new(false);

    /// <summary>The shared SCSS and Less highlighter, which also reads <c>//</c> comments.</summary>
    public static CssSyntax Preprocessed { get; } = new(true);

    /// <inheritdoc />
    public int Tokenize(ReadOnlySpan<char> line, int state, List<SyntaxToken> tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);

        // The low bit of the state marks an open block comment, the rest is the brace depth.
        var (depth, comment) = (state >> 1, (state & 1) != 0);
        var i = comment ? CloseComment(line, 0, 0, ref comment, tokens) : 0;
        var selector = IsSelector(line, i, depth);
        while (i < line.Length)
        {
            var c = line[i];
            if (line[i..].StartsWith("/*"))
            {
                i = CloseComment(line, i, i + 2, ref comment, tokens);
            }
            else if (_lineComments && line[i..].StartsWith("//"))
            {
                i = tokens.Emit(i, line.Length - i, SyntaxKind.Comment);
            }
            else if (c is '{' or '}' or ';')
            {
                depth = Math.Clamp(depth + (c == '{' ? 1 : c == '}' ? -1 : 0), 0, 0xffff);
                i = tokens.Emit(i, 1, SyntaxKind.Punctuation);
                selector = IsSelector(line, i, depth);
            }
            else
            {
                i = Next(line, i, selector, tokens);
            }
        }

        return depth << 1 | (comment ? 1 : 0);
    }

    /// <summary>Whether the text up to the next brace or semicolon is a selector rather than a declaration.</summary>
    static bool IsSelector(ReadOnlySpan<char> line, int i, int depth)
    {
        var end = line[i..].IndexOfAny('{', ';', '}');
        return end < 0 ? depth == 0 : line[i + end] == '{';
    }

    static int CloseComment(ReadOnlySpan<char> line, int start, int i, ref bool comment, List<SyntaxToken> tokens)
    {
        var close = line[i..].IndexOf("*/", StringComparison.Ordinal);
        comment = close < 0;
        var end = close < 0 ? line.Length : i + close + 2;
        return tokens.Emit(start, end - start, SyntaxKind.Comment);
    }

    static int Next(ReadOnlySpan<char> line, int i, bool selector, List<SyntaxToken> tokens)
    {
        if (Quoted().LengthAt(line, i) is > 0 and var quoted)
        {
            return tokens.Emit(i, quoted, SyntaxKind.String);
        }

        if (Url().LengthAt(line, i) is > 0 and var url)
        {
            tokens.Emit(i, 3, SyntaxKind.Function);
            tokens.Emit(i + 3, 1, SyntaxKind.Punctuation);
            return tokens.Emit(i + 4, url - 4, SyntaxKind.String);
        }

        if (Named(line, i, selector) is var (length, kind))
        {
            return tokens.Emit(i, length, kind);
        }

        var name = Name().LengthAt(line, i);
        if (name > 0)
        {
            return tokens.Emit(i, name, KindOf(line, i, name, selector));
        }

        return tokens.Emit(i, 1, Symbol(line[i]));
    }

    /// <summary>A token recognised by its leading character: at-rule, variable, colour, selector or number.</summary>
    static (int Length, SyntaxKind Kind)? Named(ReadOnlySpan<char> line, int i, bool selector)
    {
        if (AtRule().LengthAt(line, i) is > 0 and var rule)
        {
            return (rule, SyntaxKind.Preprocessor);
        }

        if (Variable().LengthAt(line, i) is > 0 and var variable)
        {
            return (variable, SyntaxKind.Constant);
        }

        if (selector && Selector().LengthAt(line, i) is > 0 and var chosen)
        {
            return (chosen, SyntaxKind.Type);
        }

        if (Color().LengthAt(line, i) is > 0 and var color)
        {
            return (color, SyntaxKind.Number);
        }

        if (Number().LengthAt(line, i) is > 0 and var number)
        {
            return (number, SyntaxKind.Number);
        }

        return Important().LengthAt(line, i) is > 0 and var important ? (important, SyntaxKind.Keyword) : null;
    }

    static SyntaxKind KindOf(ReadOnlySpan<char> line, int i, int length, bool selector)
    {
        var after = line[(i + length)..].TrimStart();
        if (after is [':', ..] && (!selector || line[..i].TrimEnd() is [.., '(']))
        {
            return SyntaxKind.Keyword;
        }

        if (line[(i + length)..] is ['(', ..])
        {
            return SyntaxKind.Function;
        }

        if (selector)
        {
            return SyntaxKind.Type;
        }

        return line.Slice(i, length) is "inherit" or "initial" or "unset" or "auto" or "none"
            ? SyntaxKind.Constant
            : SyntaxKind.Plain;
    }

    static SyntaxKind Symbol(char c) => c switch
    {
        '(' or ')' or '[' or ']' or ',' or ':' or '.' => SyntaxKind.Punctuation,
        '>' or '+' or '~' or '*' or '=' or '&' or '-' or '/' or '%' => SyntaxKind.Operator,
        _ => SyntaxKind.Plain,
    };

    [GeneratedRegex("""\G(?:"(?:[^"\\]|\\.)*"?|'(?:[^'\\]|\\.)*'?)""")]
    private static partial Regex Quoted();

    [GeneratedRegex("""\Gurl\([^'")\s]+""", RegexOptions.IgnoreCase)]
    private static partial Regex Url();

    [GeneratedRegex("""\G@[\w-]+""")]
    private static partial Regex AtRule();

    [GeneratedRegex("""\G\$[\w-]+""")]
    private static partial Regex Variable();

    [GeneratedRegex("""\G[.\#%]-?[A-Za-z_][\w-]*""")]
    private static partial Regex Selector();

    [GeneratedRegex("""\G\#[0-9a-fA-F]{3,8}(?![\w-])""")]
    private static partial Regex Color();

    [GeneratedRegex("""\G[+-]?(?:\d+(?:\.\d+)?|\.\d+)(?:%|[A-Za-z]+)?""")]
    private static partial Regex Number();

    [GeneratedRegex("""\G!\s*[A-Za-z]+""")]
    private static partial Regex Important();

    [GeneratedRegex("""\G(?:--|-?[A-Za-z_])[\w-]*""")]
    private static partial Regex Name();
}
