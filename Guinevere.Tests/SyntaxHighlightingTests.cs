namespace Guinevere.Tests;

/// <summary>Line-incremental tokenizing and conversion of highlighted code to rich text.</summary>
public class SyntaxHighlightingTests
{
    static (List<SyntaxToken> Tokens, int State) Tokenize(ISyntaxHighlighter highlighter, string line, int state = 0)
    {
        var tokens = new List<SyntaxToken>();
        var end = highlighter.Tokenize(line, state, tokens);
        return (tokens, end);
    }

    static SyntaxKind KindAt(List<SyntaxToken> tokens, string line, string word)
    {
        var at = line.IndexOf(word, StringComparison.Ordinal);
        return tokens.Single(token => token.Start <= at && at < token.Start + token.Length).Kind;
    }

    [Fact]
    public void CSharpLineYieldsEveryKind()
    {
        const string Line = "public static int Count(string name) => name.Length + 42; // done";
        var (tokens, state) = Tokenize(CLikeSyntax.CSharp, Line);

        Assert.Equal(0, state);
        Assert.Equal(SyntaxKind.Keyword, KindAt(tokens, Line, "public"));
        Assert.Equal(SyntaxKind.Type, KindAt(tokens, Line, "int"));
        Assert.Equal(SyntaxKind.Function, KindAt(tokens, Line, "Count"));
        Assert.Equal(SyntaxKind.Type, KindAt(tokens, Line, "Length"));
        Assert.Equal(SyntaxKind.Number, KindAt(tokens, Line, "42"));
        Assert.Equal(SyntaxKind.Operator, KindAt(tokens, Line, "+"));
        Assert.Equal(SyntaxKind.Punctuation, KindAt(tokens, Line, ";"));
        Assert.Equal(SyntaxKind.Comment, KindAt(tokens, Line, "// done"));
        Assert.DoesNotContain(tokens, static token => Line.Substring(token.Start, token.Length) == "name");
    }

    [Fact]
    public void StringsHonourEscapesAndConstantsAreRecognised()
    {
        const string Line = "var s = \"a\\\"b\" + 'c' ?? null;";
        var (tokens, _) = Tokenize(CLikeSyntax.CSharp, Line);

        Assert.Contains(tokens, static token => token.Kind == SyntaxKind.String && token.Length == 6);
        Assert.Equal(SyntaxKind.String, KindAt(tokens, Line, "'c'"));
        Assert.Equal(SyntaxKind.Constant, KindAt(tokens, Line, "null"));
    }

    [Fact]
    public void BlockCommentsAndRawStringsCarryAcrossLines()
    {
        var (open, inComment) = Tokenize(CLikeSyntax.CSharp, "x /* start");
        var (middle, stillInComment) = Tokenize(CLikeSyntax.CSharp, "still", inComment);
        var (close, afterComment) = Tokenize(CLikeSyntax.CSharp, "end */ y", stillInComment);
        var (_, inString) = Tokenize(CLikeSyntax.CSharp, "var s = \"\"\"");
        var (closing, afterString) = Tokenize(CLikeSyntax.CSharp, "text\"\"\";", inString);

        Assert.Equal(SyntaxKind.Comment, open[^1].Kind);
        Assert.NotEqual(0, inComment);
        Assert.Equal(new SyntaxToken(0, 5, SyntaxKind.Comment), Assert.Single(middle));
        Assert.Equal(inComment, stillInComment);
        Assert.Equal(new SyntaxToken(0, 6, SyntaxKind.Comment), close[0]);
        Assert.Equal(0, afterComment);
        Assert.NotEqual(inComment, inString);
        Assert.Equal(SyntaxKind.String, closing[0].Kind);
        Assert.Equal(0, afterString);
    }

    [Fact]
    public void SingleLineBlockCommentClosesOnTheSameLine()
    {
        var (tokens, state) = Tokenize(CLikeSyntax.Shader, "float /* c */ x");

        Assert.Equal(0, state);
        Assert.Contains(new SyntaxToken(6, 7, SyntaxKind.Comment), tokens);
    }

    [Fact]
    public void DirectivesTakeTheWholeLine()
    {
        var (tokens, _) = Tokenize(CLikeSyntax.Shader, "  #version 300 es");

        Assert.Equal(new SyntaxToken(0, 17, SyntaxKind.Preprocessor), Assert.Single(tokens));
    }

    [Fact]
    public void PythonUsesHashCommentsDecoratorsAndTripleQuotes()
    {
        var (comment, _) = Tokenize(CLikeSyntax.Python, "x = None  # note");
        var (decorator, _) = Tokenize(CLikeSyntax.Python, "@dataclass");
        var (_, inDoc) = Tokenize(CLikeSyntax.Python, "\"\"\"doc");

        Assert.Equal(SyntaxKind.Comment, comment[^1].Kind);
        Assert.Contains(comment, static token => token.Kind == SyntaxKind.Constant);
        Assert.Equal(SyntaxKind.Preprocessor, Assert.Single(decorator).Kind);
        Assert.NotEqual(0, inDoc);
    }

    [Fact]
    public void JsonHasConstantsButNoCapitalizedTypes()
    {
        const string Line = "{\"Key\": true, \"n\": 1.5e3, \"x\": Value}";
        var (tokens, _) = Tokenize(CLikeSyntax.Json, Line);

        Assert.Equal(SyntaxKind.Constant, KindAt(tokens, Line, "true"));
        Assert.Equal(SyntaxKind.Number, KindAt(tokens, Line, "1.5e3"));
        Assert.DoesNotContain(tokens, static token => token.Kind == SyntaxKind.Type);
    }

    [Fact]
    public void LanguagesResolveByNameOrAlias()
    {
        var custom = new CLikeSyntax(["fn"]);

        SyntaxHighlighting.Register("rustish", custom);

        Assert.Same(CLikeSyntax.CSharp, SyntaxHighlighting.ForLanguage(" CS "));
        Assert.Same(CLikeSyntax.JavaScript, SyntaxHighlighting.ForLanguage("ts"));
        Assert.Same(CLikeSyntax.Shader, SyntaxHighlighting.ForLanguage("glsl"));
        Assert.Same(XmlSyntax.Instance, SyntaxHighlighting.ForLanguage("xml"));
        Assert.Same(MarkdownSyntax.Instance, SyntaxHighlighting.ForLanguage("md"));
        Assert.Same(IniSyntax.Instance, SyntaxHighlighting.ForLanguage("ini"));
        Assert.Same(CLikeSyntax.Pss, SyntaxHighlighting.ForLanguage("pss"));
        Assert.Same(custom, SyntaxHighlighting.ForLanguage("rustish"));
        Assert.Null(SyntaxHighlighting.ForLanguage("cobol"));
        Assert.Null(SyntaxHighlighting.ForLanguage(null));
        Assert.Throws<ArgumentException>(() => SyntaxHighlighting.Register(" ", custom));
    }

    /// <summary>XML comments and quoted attributes keep lexical state across line boundaries.</summary>
    [Fact]
    public void XmlCarriesCommentsAndAttributeQuotesAcrossLines()
    {
        var (_, tag) = Tokenize(XmlSyntax.Instance, "<Project name=\"start");
        var (value, afterValue) = Tokenize(XmlSyntax.Instance, "end\">&amp;<!-- open", tag);
        var (comment, afterComment) = Tokenize(XmlSyntax.Instance, "close --> <Item/>", afterValue);
        Assert.Equal(SyntaxKind.String, value[0].Kind);
        Assert.Contains(value, static token => token.Kind == SyntaxKind.Constant);
        Assert.NotEqual(0, afterValue);
        Assert.Equal(SyntaxKind.Comment, comment[0].Kind);
        Assert.Equal(0, afterComment);
        Assert.Contains(comment, static token => token.Kind == SyntaxKind.Type);
    }

    /// <summary>Markdown fences close only with a compatible marker and delimiter length.</summary>
    [Fact]
    public void MarkdownFenceRequiresMatchingMarkerAndLength()
    {
        var (_, fence) = Tokenize(MarkdownSyntax.Instance, "````csharp");
        var (_, stillOpen) = Tokenize(MarkdownSyntax.Instance, "```", fence);
        var (_, closed) = Tokenize(MarkdownSyntax.Instance, "````", stillOpen);
        var (heading, _) = Tokenize(MarkdownSyntax.Instance, "# Title", closed);
        var (inline, _) = Tokenize(MarkdownSyntax.Instance, "a `code` and [link](url)");
        Assert.Equal(fence, stillOpen);
        Assert.Equal(0, closed);
        Assert.Equal(SyntaxKind.Keyword, Assert.Single(heading).Kind);
        Assert.Contains(inline, static token => token.Kind == SyntaxKind.String);
        Assert.Contains(inline, static token => token.Kind == SyntaxKind.Function);
    }

    /// <summary>C# verbatim strings recognize escaped quotes and resume keyword coloring after closure.</summary>
    [Fact]
    public void CSharpVerbatimStringsCarryAcrossLinesAndEscapeQuotes()
    {
        var (_, state) = Tokenize(CLikeSyntax.CSharp, "var s = $@\"a\"\"b");
        var (tokens, end) = Tokenize(CLikeSyntax.CSharp, "end\"; file class C {}", state);
        Assert.NotEqual(0, state);
        Assert.Equal(0, end);
        Assert.Equal(SyntaxKind.String, tokens[0].Kind);
        Assert.Equal(SyntaxKind.Keyword, KindAt(tokens, "end\"; file class C {}", "file"));
    }

    /// <summary>INI sections, keys and strings keep comment markers in quoted values intact.</summary>
    [Theory]
    [InlineData("[section] ; comment", SyntaxKind.Type, SyntaxKind.Comment)]
    [InlineData("name = \"value;#\" # comment", SyntaxKind.Keyword, SyntaxKind.Comment)]
    [InlineData("# comment = value", SyntaxKind.Comment, SyntaxKind.Comment)]
    [InlineData("   ", SyntaxKind.Plain, SyntaxKind.Plain)]
    [InlineData("name='unfinished", SyntaxKind.Keyword, SyntaxKind.String)]
    public void IniHighlightsSectionsKeysAndComments(string line, SyntaxKind first, SyntaxKind last)
    {
        var (tokens, state) = Tokenize(IniSyntax.Instance, line);
        Assert.Equal(0, state);
        if (first == SyntaxKind.Plain)
        {
            Assert.Empty(tokens);
        }
        else
        {
            Assert.Equal(first, tokens[0].Kind);
            Assert.Equal(last, tokens[^1].Kind);
        }
    }

    /// <summary>PSS ids remain selectors while literals and comments receive their own colors.</summary>
    [Fact]
    public void PssSelectorsAreNotPreprocessorDirectives()
    {
        var (tokens, _) = Tokenize(CLikeSyntax.Pss, "#editor { width: 12; color: \"red\"; } /* theme */");
        Assert.DoesNotContain(tokens, static token => token.Kind == SyntaxKind.Preprocessor);
        Assert.Contains(tokens, static token => token.Kind == SyntaxKind.Number);
        Assert.Contains(tokens, static token => token.Kind == SyntaxKind.String);
        Assert.Contains(tokens, static token => token.Kind == SyntaxKind.Comment);
    }

    [Fact]
    public void ToRichTextStylesTokensWithTheTheme()
    {
        const string Code = "int x = 1;\n/* a\nb */ return x;";
        var text = SyntaxHighlighting.ToRichText(Code, CLikeSyntax.CSharp, SyntaxTheme.Light);
        var ranges = text.Content.Ranges;
        Color? ColorAt(int offset) => ranges.Single(range => range.Start <= offset && offset < range.End).Style.Color;

        Assert.Equal(SyntaxTheme.Light.StyleOf(SyntaxKind.Type)!.Value.Color, ColorAt(0));
        Assert.Equal(SyntaxTheme.Light.StyleOf(SyntaxKind.Comment)!.Value.Color, ColorAt(Code.IndexOf('b')));
        Assert.Equal(SyntaxTheme.Light.StyleOf(SyntaxKind.Keyword)!.Value.Color, ColorAt(Code.IndexOf("return",
            StringComparison.Ordinal)));
        Assert.Null(SyntaxTheme.Light.StyleOf(SyntaxKind.Plain));
        Assert.Single(SyntaxHighlighting.ToRichText(Code, null, SyntaxTheme.Dark).Content.Ranges);
    }
}
