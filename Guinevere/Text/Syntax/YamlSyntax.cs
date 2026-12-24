using System.Text.RegularExpressions;

namespace Guinevere;

/// <summary>Line-incremental highlighting for YAML, including block scalars.</summary>
public sealed partial class YamlSyntax : ISyntaxHighlighter
{
    /// <summary>The shared YAML highlighter.</summary>
    public static YamlSyntax Instance { get; } = new();

    /// <inheritdoc />
    public int Tokenize(ReadOnlySpan<char> line, int state, List<SyntaxToken> tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        var indent = line.Length - line.TrimStart(' ').Length;

        // A block scalar's state is its parent's indentation plus one.
        if (state > 0 && (indent == line.Length || indent >= state))
        {
            tokens.Emit(indent, line.Length - indent, SyntaxKind.String);
            return state;
        }

        if (line.StartsWith("%"))
        {
            tokens.Emit(0, line.Length, SyntaxKind.Preprocessor);
            return 0;
        }

        var parent = indent - 1;
        var i = ScanMarkers(line, ref parent, tokens);
        var key = Key().LengthAt(line, i);
        if (key > 0)
        {
            parent = i;
            i = EmitKey(line, i, key, tokens);
        }

        return ScanValue(line, i, Math.Max(parent + 1, 1), tokens);
    }

    /// <summary>Consumes a document marker and list dashes, noting the column of the last dash.</summary>
    static int ScanMarkers(ReadOnlySpan<char> line, ref int parent, List<SyntaxToken> tokens)
    {
        var i = DocumentMarker().LengthAt(line, 0);
        tokens.Emit(0, i, SyntaxKind.Preprocessor);
        while (i < line.Length)
        {
            if (char.IsWhiteSpace(line[i]))
            {
                i++;
            }
            else if (ListMarker().LengthAt(line, i) > 0)
            {
                parent = i;
                i = tokens.Emit(i, 1, SyntaxKind.Punctuation);
            }
            else
            {
                break;
            }
        }

        return i;
    }

    static int EmitKey(ReadOnlySpan<char> line, int i, int length, List<SyntaxToken> tokens)
    {
        tokens.Emit(i, line.Slice(i, length - 1).TrimEnd().Length, SyntaxKind.Keyword);
        return tokens.Emit(i + length - 1, 1, SyntaxKind.Punctuation);
    }

    static int ScanValue(ReadOnlySpan<char> line, int i, int blockState, List<SyntaxToken> tokens)
    {
        var flow = 0;
        while (i < line.Length)
        {
            var c = line[i];
            if (char.IsWhiteSpace(c))
            {
                i++;
            }
            else if (c == '#' && (i == 0 || char.IsWhiteSpace(line[i - 1])))
            {
                tokens.Emit(i, line.Length - i, SyntaxKind.Comment);
                break;
            }
            else if (c is '|' or '>' && BlockHeader().LengthAt(line, i) is > 0 and var header)
            {
                i = tokens.Emit(i, header, SyntaxKind.Operator);
                ScanValue(line, i, blockState, tokens);
                return blockState;
            }
            else if (c is '[' or '{' || flow > 0 && c is ']' or '}' or ',')
            {
                flow += c is '[' or '{' ? 1 : c == ',' ? 0 : -1;
                i = tokens.Emit(i, 1, SyntaxKind.Punctuation);
            }
            else
            {
                i = ScanScalar(line, i, flow > 0, tokens);
            }
        }

        return 0;
    }

    static int ScanScalar(ReadOnlySpan<char> line, int i, bool flow, List<SyntaxToken> tokens)
    {
        if (flow && FlowKey().LengthAt(line, i) is > 0 and var key)
        {
            return EmitKey(line, i, key, tokens);
        }

        if (Quoted().LengthAt(line, i) is > 0 and var quoted)
        {
            return tokens.Emit(i, quoted, SyntaxKind.String);
        }

        if (line[i] is '"' or '\'')
        {
            return tokens.Emit(i, line.Length - i, SyntaxKind.String);
        }

        if (Property().LengthAt(line, i) is > 0 and var property)
        {
            return tokens.Emit(i, property, SyntaxKind.Type);
        }

        var length = Math.Max(1, (flow ? FlowPlain() : Plain()).LengthAt(line, i));
        var text = line.Slice(i, length).TrimEnd();
        var kind = Constant().IsMatch(text) ? SyntaxKind.Constant
            : Number().IsMatch(text) ? SyntaxKind.Number
            : SyntaxKind.Plain;
        tokens.Emit(i, text.Length, kind);
        return i + length;
    }

    [GeneratedRegex("""\G(?:---|\.\.\.)(?=\s|$)""")]
    private static partial Regex DocumentMarker();

    [GeneratedRegex("""\G-(?=\s|$)""")]
    private static partial Regex ListMarker();

    [GeneratedRegex("""
        \G(?:"(?:[^"\\]|\\.)*"\s*|'[^']*'\s*|[^\s#'"\[\]{}&*!|>%@`](?:[^#:]|:(?!\s|$)|(?<!\s)\#)*):(?=\s|$)
        """)]
    private static partial Regex Key();

    [GeneratedRegex("""
        \G(?:"(?:[^"\\]|\\.)*"\s*|'[^']*'\s*|[^\s#'"\[\]{},&*!|>%@`](?:[^#:,\[\]{}]|:(?!\s|$)|(?<!\s)\#)*):(?=\s|$)
        """)]
    private static partial Regex FlowKey();

    [GeneratedRegex("""\G(?:"(?:[^"\\]|\\.)*"|'(?:[^']|'')*')""")]
    private static partial Regex Quoted();

    [GeneratedRegex("""\G[&*!][^\s,\[\]{}]*""")]
    private static partial Regex Property();

    [GeneratedRegex("""\G[|>][+\-0-9]*(?=\s*$|\s+\#)""")]
    private static partial Regex BlockHeader();

    [GeneratedRegex("""\G(?:[^\#]|(?<!\s)\#)+""")]
    private static partial Regex Plain();

    [GeneratedRegex("""\G(?:[^\#,\[\]{}]|(?<!\s)\#)+""")]
    private static partial Regex FlowPlain();

    [GeneratedRegex("""^(?:true|false|null|yes|no|~)$""", RegexOptions.IgnoreCase)]
    private static partial Regex Constant();

    [GeneratedRegex("""
        ^(?:[+-]?(?:0x[0-9a-fA-F_]+|0o[0-7_]+|(?:\d[\d_]*(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?|\.inf)|\.nan)$
        """)]
    private static partial Regex Number();
}
