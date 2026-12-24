namespace Guinevere.Tests;

/// <summary>Lexical boundaries and incremental state for lightweight syntax highlighters.</summary>
public class SyntaxBoundaryTests
{
    static (List<SyntaxToken> Tokens, int State) Scan(ISyntaxHighlighter syntax, string line, int state = 0)
    {
        var tokens = new List<SyntaxToken>();
        return (tokens, syntax.Tokenize(line, state, tokens));
    }

    /// <summary>Multiline XML constructs close at their own delimiter and resume ordinary tokens.</summary>
    [Theory]
    [InlineData("<!--open", "-->", SyntaxKind.Comment)]
    [InlineData("<![CDATA[open", "]]>", SyntaxKind.String)]
    [InlineData("<?open", "?>", SyntaxKind.String)]
    public void XmlDelimitedRegionsCarryAndResume(string opening, string closing, SyntaxKind kind)
    {
        var (start, state) = Scan(XmlSyntax.Instance, opening);
        var (middle, continued) = Scan(XmlSyntax.Instance, "middle", state);
        var (end, finished) = Scan(XmlSyntax.Instance, closing + "&amp;<a/>", continued);

        Assert.Equal(new SyntaxToken(0, opening.Length, kind), Assert.Single(start));
        Assert.NotEqual(0, state);
        Assert.Equal(state, continued);
        Assert.Equal(new SyntaxToken(0, 6, kind), Assert.Single(middle));
        Assert.Equal(new SyntaxToken(0, closing.Length, kind), end[0]);
        Assert.Contains(new SyntaxToken(closing.Length, 5, SyntaxKind.Constant), end);
        Assert.Contains(end, static token => token.Kind == SyntaxKind.Type);
        Assert.Equal(0, finished);
    }

    /// <summary>Both XML attribute quote styles carry across lines and mask entity delimiters.</summary>
    [Theory]
    [InlineData("<a x='one", "two'>&amp;", 4)]
    [InlineData("<a x=\"one", "two\">&amp;", 4)]
    public void XmlAttributeQuotesCarry(string opening, string closing, int quoteLength)
    {
        var (start, state) = Scan(XmlSyntax.Instance, opening);
        var (end, finished) = Scan(XmlSyntax.Instance, closing, state);

        Assert.Equal(SyntaxKind.String, start[^1].Kind);
        Assert.NotEqual(0, state);
        Assert.Equal(new SyntaxToken(0, quoteLength, SyntaxKind.String), end[0]);
        Assert.Contains(new SyntaxToken(quoteLength + 1, 5, SyntaxKind.Constant), end);
        Assert.Equal(0, finished);
    }

    /// <summary>Fence closure respects marker, indentation, length and trailing content.</summary>
    [Fact]
    public void MarkdownFenceCloseRequiresValidDelimiter()
    {
        var (_, state) = Scan(MarkdownSyntax.Instance, "  ~~~~lang");
        Assert.NotEqual(0, state);
        foreach (var line in new[] { "~~~~", "   ~~~~ ", "  ~~~~~" })
        {
            var (tokens, closed) = Scan(MarkdownSyntax.Instance, line, state);
            Assert.Equal(0, closed);
            Assert.Equal(new SyntaxToken(0, line.Length, SyntaxKind.String), Assert.Single(tokens));
        }
        foreach (var line in new[] { "~~~", "````", "    ~~~~", "~~~~ trailing" })
        {
            var (_, continued) = Scan(MarkdownSyntax.Instance, line, state);
            Assert.Equal(state, continued);
        }
        var (_, emptyState) = Scan(MarkdownSyntax.Instance, "", state);
        Assert.Equal(state, emptyState);
        Assert.Equal(0, Scan(MarkdownSyntax.Instance, "    ~~~").State);
        Assert.Equal(0, Scan(MarkdownSyntax.Instance, "```bad`info").State);
    }

    /// <summary>Inline code requires matching backtick runs; escapes and incomplete links stay plain.</summary>
    [Fact]
    public void MarkdownInlineBoundaries()
    {
        const string Line = "a \\`skip ``code ` inside`` [ok](url) [bad](url";
        var (tokens, state) = Scan(MarkdownSyntax.Instance, Line);
        var code = Line.IndexOf("``code", StringComparison.Ordinal);
        var link = Line.IndexOf("[ok]", StringComparison.Ordinal);

        Assert.Equal(0, state);
        Assert.Equal(2, tokens.Count);
        Assert.Equal(new SyntaxToken(code, "``code ` inside``".Length, SyntaxKind.String), tokens[0]);
        Assert.Equal(new SyntaxToken(link, "[ok](url)".Length, SyntaxKind.Function), tokens[1]);
        Assert.Empty(Scan(MarkdownSyntax.Instance, "unmatched ``code`").Tokens);
        Assert.Empty(Scan(MarkdownSyntax.Instance, "[no closing]").Tokens);
    }

    /// <summary>INI quotes protect comment markers and escaped quotes until the actual end.</summary>
    [Theory]
    [InlineData("key=\"a\\\";#b\" ; comment", "\"a\\\";#b\"", "; comment")]
    [InlineData("key='a\\';#b' # comment", "'a\\';#b'", "# comment")]
    public void IniQuotedMarkersAndEscapes(string line, string value, string comment)
    {
        var (tokens, state) = Scan(IniSyntax.Instance, line, 99);

        Assert.Equal(0, state);
        Assert.Contains(new SyntaxToken(line.IndexOf(value, StringComparison.Ordinal), value.Length, SyntaxKind.String),
            tokens);
        Assert.Contains(new SyntaxToken(line.IndexOf(comment, StringComparison.Ordinal), comment.Length,
            SyntaxKind.Comment), tokens);
    }

    /// <summary>Interpolated quoted prefixes remain part of the string, including incomplete input.</summary>
    [Theory]
    [InlineData("$\"hello {name}\"")]
    [InlineData("$\"unfinished")]
    public void CSharpInterpolatedQuotedPrefixes(string line)
    {
        var (tokens, state) = Scan(CLikeSyntax.CSharp, line);
        Assert.Equal(0, state);
        Assert.Equal(new SyntaxToken(0, line.Length, SyntaxKind.String), Assert.Single(tokens));
    }

    /// <summary>Section boundaries leave trailing comments visible and do not carry state.</summary>
    [Fact]
    public void IniSectionAndIncompleteQuote()
    {
        var (section, state) = Scan(IniSyntax.Instance, " [name] # comment");
        Assert.Equal(0, state);
        Assert.Equal(new SyntaxToken(1, 6, SyntaxKind.Type), section[0]);
        Assert.Equal(new SyntaxToken(8, 9, SyntaxKind.Comment), section[1]);
        var (unfinished, end) = Scan(IniSyntax.Instance, "key='unfinished");
        Assert.Equal(SyntaxKind.String, unfinished[^1].Kind);
        Assert.Equal(0, end);
        Assert.Equal(SyntaxKind.Comment, Assert.Single(Scan(IniSyntax.Instance, "# comment = value").Tokens).Kind);
    }

    /// <summary>Whatever the input and incoming state, tokens stay ordered, disjoint and inside their line.</summary>
    [Theory]
    [InlineData("yaml")]
    [InlineData("toml")]
    [InlineData("shellscript")]
    [InlineData("css")]
    [InlineData("scss")]
    [InlineData("html")]
    [InlineData("jsonc")]
    [InlineData("shaderlab")]
    [InlineData("wgsl")]
    [InlineData("c")]
    [InlineData("cpp")]
    [InlineData("java")]
    [InlineData("go")]
    [InlineData("rust")]
    [InlineData("csharp")]
    [InlineData("xml")]
    [InlineData("markdown")]
    [InlineData("ini")]
    public void RandomLinesYieldOrderedTokensInsideTheLine(string language)
    {
        var syntax = SyntaxHighlighting.ForLanguage(language)!;
        string[] pieces =
        [
            "a", "1", " ", "\t", "\"", "'", "`", "\\", "#", "$", "{", "}", "[", "]", "(", ")", "<", ">", "/", "*",
            "-", ":", "=", "|", "&", "!", "@", ".", ",", ";", "%", "~", "?", "\"\"\"", "'''", "<<EOF", "EOF",
            "<script", "</script>", "<!--", "-->", "url(", "${", "$(", "---", "0x", "\r", "é", "\ud83d",
        ];
        var random = new Random(1234);
        var tokens = new List<SyntaxToken>();
        var state = 0;
        for (var n = 0; n < 4000; n++)
        {
            var parts = Enumerable.Range(0, random.Next(12)).Select(_ => pieces[random.Next(pieces.Length)]);
            var line = string.Concat(parts);
            tokens.Clear();
            state = syntax.Tokenize(line, n % 50 == 0 ? 0 : state, tokens);
            var end = 0;
            foreach (var token in tokens)
            {
                Assert.True(token.Start >= end && token.Length > 0 && token.Start + token.Length <= line.Length,
                    $"{language}: '{line}' gave {token}");
                end = token.Start + token.Length;
            }
        }
    }
}
