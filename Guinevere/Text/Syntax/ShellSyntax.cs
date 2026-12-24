using System.Collections.Frozen;
using System.Text.RegularExpressions;

namespace Guinevere;

/// <summary>Line-incremental highlighting for POSIX shell and Bash scripts.</summary>
public sealed partial class ShellSyntax : ISyntaxHighlighter
{
    // The low two bits of the state say what is open; a here-document keeps a hash of its delimiter above them.
    const int Double = 1, Single = 2, HereDocument = 3;

    static readonly FrozenSet<string> Keywords = ("if then else elif fi for in do done while until case esac "
        + "function select return exit break continue local export readonly declare typeset set unset shift "
        + "source alias unalias eval exec trap").Split(' ').ToFrozenSet(StringComparer.Ordinal);

    /// <summary>The shared shell highlighter.</summary>
    public static ShellSyntax Instance { get; } = new();

    /// <inheritdoc />
    public int Tokenize(ReadOnlySpan<char> line, int state, List<SyntaxToken> tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        if ((state & 3) == HereDocument)
        {
            // shortcut: here-document bodies stay plain, colour their expansions if scripts need it.
            return Hash(line.TrimStart('\t').TrimEnd()) == state >> 2 ? 0 : state;
        }

        var i = 0;
        var pending = 0;
        while (i < line.Length)
        {
            i = state switch
            {
                Double => InDouble(line, i, i, ref state, tokens),
                Single => InSingle(line, i, i, ref state, tokens),
                _ => Next(line, i, ref state, ref pending, tokens),
            };
        }

        return state == 0 ? pending : state;
    }

    static int Hash(ReadOnlySpan<char> delimiter)
    {
        var hash = 17;
        foreach (var c in delimiter)
        {
            hash = unchecked(hash * 31 + c) & 0xffffff;
        }

        return hash;
    }

    static int Next(ReadOnlySpan<char> line, int i, ref int state, ref int pending, List<SyntaxToken> tokens)
    {
        var c = line[i];
        if (c == '#' && (i == 0 || char.IsWhiteSpace(line[i - 1]) || line[i - 1] is ';' or '&' or '|' or '(' or ')'))
        {
            return tokens.Emit(i, line.Length - i, SyntaxKind.Comment);
        }

        if (c is '"')
        {
            state = Double;
            return InDouble(line, i, i + 1, ref state, tokens);
        }

        if (c is '\'')
        {
            state = Single;
            return InSingle(line, i, i + 1, ref state, tokens);
        }

        return c switch
        {
            '$' => Dollar(line, i, tokens),
            '\\' => Math.Min(line.Length, i + 2),
            '<' => Redirect(line, i, ref pending, tokens),
            _ => Word(line, i, tokens),
        };
    }

    static int InSingle(ReadOnlySpan<char> line, int start, int i, ref int state, List<SyntaxToken> tokens)
    {
        var close = line[i..].IndexOf('\'');
        var end = close < 0 ? line.Length : i + close + 1;
        state = close < 0 ? Single : 0;
        return tokens.Emit(start, end - start, SyntaxKind.String);
    }

    /// <summary>A double-quoted string up to its close or its next expansion, which gets its own token.</summary>
    static int InDouble(ReadOnlySpan<char> line, int start, int i, ref int state, List<SyntaxToken> tokens)
    {
        while (i < line.Length)
        {
            if (line[i] == '"')
            {
                state = 0;
                return tokens.Emit(start, i + 1 - start, SyntaxKind.String);
            }

            if (Variable().LengthAt(line, i) is > 0 and var variable)
            {
                tokens.Emit(start, i - start, SyntaxKind.String);
                return tokens.Emit(i, variable, SyntaxKind.Type);
            }

            i += line[i] == '\\' ? 2 : 1;
        }

        return tokens.Emit(start, line.Length - start, SyntaxKind.String);
    }

    static int Dollar(ReadOnlySpan<char> line, int i, List<SyntaxToken> tokens)
    {
        if (AnsiString().LengthAt(line, i) is > 0 and var quoted)
        {
            return tokens.Emit(i, quoted, SyntaxKind.String);
        }

        if (Variable().LengthAt(line, i) is > 0 and var variable)
        {
            return tokens.Emit(i, variable, SyntaxKind.Type);
        }

        return line[i..].StartsWith("$(") ? tokens.Emit(i, 2, SyntaxKind.Punctuation) : i + 1;
    }

    static int Redirect(ReadOnlySpan<char> line, int i, ref int pending, List<SyntaxToken> tokens)
    {
        if (line[i..].StartsWith("<<<"))
        {
            return tokens.Emit(i, 3, SyntaxKind.Operator);
        }

        var length = HereStart().LengthAt(line, i);
        if (length == 0 || line[..i].Contains("((", StringComparison.Ordinal))
        {
            return tokens.Emit(i, 1, SyntaxKind.Operator);
        }

        pending = Hash(line.Slice(i, length).TrimStart("<-~ \t'\"\\").TrimEnd("'\"")) << 2 | HereDocument;
        tokens.Emit(i, 2, SyntaxKind.Operator);
        return i + length;
    }

    static int Word(ReadOnlySpan<char> line, int i, List<SyntaxToken> tokens)
    {
        var length = Bare().LengthAt(line, i);
        if (length == 0)
        {
            var kind = line[i] is '>' or '&' or '|' or '=' ? SyntaxKind.Operator
                : char.IsWhiteSpace(line[i]) ? SyntaxKind.Plain
                : SyntaxKind.Punctuation;
            return tokens.Emit(i, 1, kind);
        }

        var word = line.Slice(i, length).ToString();
        return tokens.Emit(i, length, KindOf(word, line[(i + length)..]));
    }

    static SyntaxKind KindOf(string word, ReadOnlySpan<char> after) => word switch
    {
        _ when Keywords.Contains(word) => SyntaxKind.Keyword,
        _ when after.TrimStart().StartsWith("()") => SyntaxKind.Function,
        _ when word.All(char.IsAsciiDigit) => SyntaxKind.Number,
        _ => SyntaxKind.Plain,
    };

    [GeneratedRegex("""\G\$(?:\{[^}]*\}|[A-Za-z_]\w*|[0-9\#?$!@*-])""")]
    private static partial Regex Variable();

    [GeneratedRegex("""\G\$'(?:[^'\\]|\\.)*'""")]
    private static partial Regex AnsiString();

    [GeneratedRegex("""\G<<[-~]?[ \t]*(?:'[A-Za-z_]\w*'|"[A-Za-z_]\w*"|\\?[A-Za-z_]\w*)""")]
    private static partial Regex HereStart();

    [GeneratedRegex("""\G[^\s'"$;&|()<>{}=`\\]+""")]
    private static partial Regex Bare();
}
