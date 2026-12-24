using System.Collections.Frozen;

namespace Guinevere;

/// <summary>
/// A configurable tokenizer for brace-and-semicolon languages: keywords, types, constants, line and block comments,
/// quoted and multi-line strings, numbers, directives, function calls and operators. Block comments and multi-line
/// strings carry over lines through the returned state.
/// </summary>
public sealed class CLikeSyntax : ISyntaxHighlighter
{
    const int Code = 0;
    const int InBlockComment = 1;
    const int InMultilineString = 2;
    const int InVerbatimString = 3;
    const string Operators = "+-*/%=<>!&|^~?:";
    const string Punctuation = "(){}[];,.";

    readonly FrozenSet<string> _keywords;
    readonly FrozenSet<string> _types;
    readonly FrozenSet<string> _constants;
    readonly string? _lineComment;
    readonly string? _blockOpen;
    readonly string? _blockClose;
    readonly string? _multilineString;
    readonly string _quotes;
    readonly char? _directive;
    readonly bool _capitalizedTypes;

    /// <summary>Creates a tokenizer for one language.</summary>
    /// <param name="keywords">Reserved words.</param>
    /// <param name="types">Built-in type names.</param>
    /// <param name="constants">Named constants such as <c>true</c>.</param>
    /// <param name="lineComment">Starts a comment to the end of the line, or null.</param>
    /// <param name="blockOpen">Opens a comment that may span lines, or null for none.</param>
    /// <param name="blockClose">Closes a comment opened by <paramref name="blockOpen"/>.</param>
    /// <param name="quotes">Characters that open and close one-line strings.</param>
    /// <param name="multilineString">Opens and closes a string that may span lines, or null.</param>
    /// <param name="directive">A character that, first on a line, makes the line a directive, or null.</param>
    /// <param name="capitalizedTypes">Whether capitalized identifiers are taken as type names.</param>
    public CLikeSyntax(IEnumerable<string> keywords, IEnumerable<string>? types = null,
        IEnumerable<string>? constants = null, string? lineComment = "//", string? blockOpen = "/*",
        string blockClose = "*/", string quotes = "\"'", string? multilineString = null, char? directive = '#',
        bool capitalizedTypes = true)
    {
        ArgumentNullException.ThrowIfNull(keywords);
        ArgumentNullException.ThrowIfNull(quotes);
        _keywords = keywords.ToFrozenSet(StringComparer.Ordinal);
        _types = (types ?? []).ToFrozenSet(StringComparer.Ordinal);
        _constants = (constants ?? []).ToFrozenSet(StringComparer.Ordinal);
        _lineComment = lineComment;
        _blockOpen = blockOpen;
        _blockClose = blockClose;
        _quotes = quotes;
        _multilineString = multilineString;
        _directive = directive;
        _capitalizedTypes = capitalizedTypes;
    }

    /// <summary>C#, including raw string literals.</summary>
    public static CLikeSyntax CSharp { get; } = new(
        Words("abstract as async await base break case catch checked class const continue default delegate do else "
            + "enum event explicit extern finally fixed for foreach get global goto if implicit in init interface "
            + "internal is lock nameof namespace new not operator or and out override params partial private "
            + "protected public readonly record ref required return scoped sealed set sizeof stackalloc static "
            + "struct switch this throw try typeof unchecked unsafe using value var virtual volatile when where while "
            + "with yield file managed unmanaged notnull from select group into join let orderby ascending "
            + "descending on equals by"),
        Words("bool byte char decimal double dynamic float int long nint nuint object sbyte short string uint ulong "
            + "ushort void"),
        Words("true false null"), multilineString: "\"\"\"");

    /// <summary>JavaScript and TypeScript, including template strings.</summary>
    public static CLikeSyntax JavaScript { get; } = new(
        Words("abstract as async await break case catch class const continue debugger declare default delete do "
            + "else enum export extends finally for from function get if implements import in instanceof interface "
            + "let namespace new of private protected public readonly return set static super switch this throw try "
            + "type typeof var void while with yield"),
        Words("any bigint boolean never number object string symbol unknown"),
        Words("true false null undefined NaN Infinity"), multilineString: "`");

    /// <summary>GLSL, HLSL and SkSL shaders.</summary>
    public static CLikeSyntax Shader { get; } = new(
        Words("attribute break case cbuffer const continue default discard do else for highp if in inout layout "
            + "lowp mediump out precision register return static struct switch uniform varying while"),
        Words("blender bool bvec2 bvec3 bvec4 colorFilter double float float2 float2x2 float3 float3x3 float4 "
            + "float4x4 half half2 half3 half4 int int2 int3 int4 ivec2 ivec3 ivec4 mat2 mat3 mat4 sampler2D "
            + "SamplerState shader Texture2D uint vec2 vec3 vec4 void"),
        Words("true false"), capitalizedTypes: false);

    /// <summary>JSON, tolerating comments.</summary>
    public static CLikeSyntax Json { get; } = new([], null, Words("true false null"), quotes: "\"", directive: null,
        capitalizedTypes: false);

    /// <summary>PSS selectors, properties, literals and comments.</summary>
    public static CLikeSyntax Pss { get; } = new(Words("inherit initial unset auto none"),
        constants: Words("true false"), directive: null, capitalizedTypes: false);

    /// <summary>Python, including triple-quoted strings and decorators.</summary>
    public static CLikeSyntax Python { get; } = new(
        Words("and as assert async await break case class continue def del elif else except finally for from "
            + "global if import in is lambda match nonlocal not or pass raise return try while with yield"),
        Words("bool bytes dict float int list object set str tuple"),
        Words("True False None"), lineComment: "#", blockOpen: null, multilineString: "\"\"\"", directive: '@',
        capitalizedTypes: false);

    const string CKeywords = "auto break case const continue default do else enum extern for goto if inline register "
        + "restrict return sizeof static struct switch typedef union volatile while";
    const string CTypes = "bool char double float int long short signed size_t unsigned void";

    /// <summary>C.</summary>
    public static CLikeSyntax C { get; } = new(Words(CKeywords), Words(CTypes), Words("true false NULL"),
        capitalizedTypes: false);

    /// <summary>C++.</summary>
    public static CLikeSyntax Cpp { get; } = new(
        Words(CKeywords + " catch class concept consteval constexpr constinit co_await co_return co_yield "
            + "decltype delete explicit export final friend mutable namespace new noexcept operator override private "
            + "protected public requires static_assert static_cast dynamic_cast reinterpret_cast const_cast template "
            + "this throw try typename using virtual"),
        Words(CTypes + " auto char8_t char16_t char32_t wchar_t"), Words("true false nullptr NULL"));

    /// <summary>Java, including text blocks.</summary>
    public static CLikeSyntax Java { get; } = new(
        Words("abstract assert break case catch class const continue default do else enum extends final finally for "
            + "goto if implements import instanceof interface native new package permits private protected public "
            + "record return sealed static strictfp super switch synchronized this throw throws transient try var "
            + "volatile while yield"),
        Words("boolean byte char double float int long short void"), Words("true false null"),
        multilineString: "\"\"\"", directive: null);

    /// <summary>Go, including raw string literals.</summary>
    public static CLikeSyntax Go { get; } = new(
        Words("break case chan const continue default defer else fallthrough for func go goto if import interface "
            + "map package range return select struct switch type var"),
        Words("any bool byte comparable complex64 complex128 error float32 float64 int int8 int16 int32 int64 rune "
            + "string uint uint8 uint16 uint32 uint64 uintptr"),
        Words("true false nil iota"), multilineString: "`", directive: null, capitalizedTypes: false);

    /// <summary>Rust; a single quote is left plain because it also starts a lifetime.</summary>
    public static CLikeSyntax Rust { get; } = new(
        Words("as async await break const continue crate dyn else enum extern fn for if impl in let loop match mod "
            + "move mut pub ref return self Self static struct super trait type unsafe use where while"),
        Words("bool char f32 f64 i8 i16 i32 i64 i128 isize str u8 u16 u32 u64 u128 usize"),
        Words("true false"), quotes: "\"");

    static string[] Words(string words) => words.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <inheritdoc />
    public int Tokenize(ReadOnlySpan<char> line, int state, List<SyntaxToken> tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        var i = 0;
        if (state != Code)
        {
            (i, state) = Continue(line, state, tokens);
        }

        if (state == Code && i == 0 && IsDirective(line))
        {
            tokens.Add(new SyntaxToken(i, line.Length - i, SyntaxKind.Preprocessor));
            return Code;
        }

        while (i < line.Length && state == Code)
        {
            (i, state) = Next(line, i, tokens);
        }

        return state;
    }

    bool IsDirective(ReadOnlySpan<char> line) =>
        _directive is { } directive && line.TrimStart() is [var first, ..] && first == directive;

    /// <summary>Finishes a comment or string that started on an earlier line.</summary>
    (int End, int State) Continue(ReadOnlySpan<char> line, int state, List<SyntaxToken> tokens)
    {
        if (state == InVerbatimString)
        {
            return Verbatim(line, 0, 0, tokens);
        }
        var (close, kind) = state == InBlockComment ? (_blockClose, SyntaxKind.Comment) : (_multilineString,
            SyntaxKind.String);
        var at = close is null ? -1 : line.IndexOf(close, StringComparison.Ordinal);
        var end = at < 0 ? line.Length : at + close!.Length;
        if (end > 0)
        {
            tokens.Add(new SyntaxToken(0, end, kind));
        }

        return (end, at < 0 ? state : Code);
    }

    (int End, int State) Next(ReadOnlySpan<char> line, int i, List<SyntaxToken> tokens)
    {
        var rest = line[i..];
        if (char.IsWhiteSpace(line[i]))
        {
            return (i + 1, Code);
        }

        if (TryComment(line, i, tokens, out var comment))
        {
            return comment;
        }

        if (ReferenceEquals(this, CSharp) && TryCSharpString(line, i, tokens, out var result))
        {
            return result;
        }

        if (_multilineString is not null && rest.StartsWith(_multilineString, StringComparison.Ordinal))
        {
            return Spanning(line, i, _multilineString, _multilineString, SyntaxKind.String, InMultilineString, tokens);
        }

        return (Single(line, i, tokens), Code);
    }

    bool TryComment(ReadOnlySpan<char> line, int i, List<SyntaxToken> tokens,
        out (int End, int State) result)
    {
        var rest = line[i..];
        if (_lineComment is not null && rest.StartsWith(_lineComment, StringComparison.Ordinal))
        {
            tokens.Add(new SyntaxToken(i, line.Length - i, SyntaxKind.Comment));
            result = (line.Length, Code);
            return true;
        }
        if (_blockOpen is not null && rest.StartsWith(_blockOpen, StringComparison.Ordinal))
        {
            result = Spanning(line, i, _blockOpen, _blockClose!, SyntaxKind.Comment, InBlockComment, tokens);
            return true;
        }
        result = default;
        return false;
    }

    static bool TryCSharpString(ReadOnlySpan<char> line, int i, List<SyntaxToken> tokens,
        out (int End, int State) result)
    {
        var rest = line[i..];
        var prefix = rest.StartsWith("$@\"") || rest.StartsWith("@$\"") ? 3
            : rest.StartsWith("@\"") ? 2 : 0;
        if (prefix > 0)
        {
            result = Verbatim(line, i, i + prefix, tokens);
            return true;
        }
        if (rest.StartsWith("$\"") && !rest.StartsWith("$\"\"\""))
        {
            var end = Quoted(line, i + 1);
            tokens.Add(new SyntaxToken(i, end - i, SyntaxKind.String));
            result = (end, Code);
            return true;
        }
        result = default;
        return false;
    }

    static (int End, int State) Verbatim(ReadOnlySpan<char> line, int start, int i, List<SyntaxToken> tokens)
    {
        while (i < line.Length)
        {
            if (line[i++] != '"') { continue; }
            if (i < line.Length && line[i] == '"') { i++; continue; }
            tokens.Add(new SyntaxToken(start, i - start, SyntaxKind.String));
            return (i, Code);
        }
        if (i > start) { tokens.Add(new SyntaxToken(start, i - start, SyntaxKind.String)); }
        return (i, InVerbatimString);
    }

    /// <summary>A comment or string that may close later on this line or continue onto the next.</summary>
    static (int End, int State) Spanning(ReadOnlySpan<char> line, int i, string open, string close, SyntaxKind kind,
        int openState, List<SyntaxToken> tokens)
    {
        var at = line[(i + open.Length)..].IndexOf(close, StringComparison.Ordinal);
        var end = at < 0 ? line.Length : i + open.Length + at + close.Length;
        tokens.Add(new SyntaxToken(i, end - i, kind));
        return (end, at < 0 ? openState : Code);
    }

    /// <summary>A token that ends on this line: string, number, word, operator or punctuation.</summary>
    int Single(ReadOnlySpan<char> line, int i, List<SyntaxToken> tokens)
    {
        var c = line[i];
        var (end, kind) = c switch
        {
            _ when _quotes.Contains(c) => (Quoted(line, i), SyntaxKind.String),
            _ when char.IsAsciiDigit(c) => (Number(line, i), SyntaxKind.Number),
            _ when char.IsLetter(c) || c == '_' => Word(line, i),
            _ when Operators.Contains(c) => (i + 1, SyntaxKind.Operator),
            _ when Punctuation.Contains(c) => (i + 1, SyntaxKind.Punctuation),
            _ => (i + 1, SyntaxKind.Plain)
        };
        if (kind != SyntaxKind.Plain)
        {
            tokens.Add(new SyntaxToken(i, end - i, kind));
        }

        return end;
    }

    static int Quoted(ReadOnlySpan<char> line, int i)
    {
        var quote = line[i];
        var end = i + 1;
        while (end < line.Length && line[end] != quote)
        {
            end += line[end] == '\\' ? 2 : 1;
        }

        return Math.Min(line.Length, end + 1);
    }

    static int Number(ReadOnlySpan<char> line, int i)
    {
        var end = i;
        while (end < line.Length && (char.IsAsciiLetterOrDigit(line[end]) || line[end] is '.' or '_'))
        {
            end++;
        }

        return end;
    }

    (int End, SyntaxKind Kind) Word(ReadOnlySpan<char> line, int i)
    {
        var end = i;
        while (end < line.Length && (char.IsLetterOrDigit(line[end]) || line[end] == '_'))
        {
            end++;
        }

        var word = line[i..end].ToString();
        return (end, KindOf(word, line[end..].TrimStart()));
    }

    SyntaxKind KindOf(string word, ReadOnlySpan<char> after) => word switch
    {
        _ when _keywords.Contains(word) => SyntaxKind.Keyword,
        _ when _types.Contains(word) => SyntaxKind.Type,
        _ when _constants.Contains(word) => SyntaxKind.Constant,
        _ when after is ['(', ..] => SyntaxKind.Function,
        _ when _capitalizedTypes && char.IsUpper(word[0]) => SyntaxKind.Type,
        _ => SyntaxKind.Plain
    };
}
