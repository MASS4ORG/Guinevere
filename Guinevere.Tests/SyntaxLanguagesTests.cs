namespace Guinevere.Tests;

/// <summary>Token kinds and carried state of the data, script, style and markup highlighters.</summary>
public class SyntaxLanguagesTests
{
    /// <summary>Tokenizes a snippet and lists every token as its text and kind, one list per line.</summary>
    static (List<(string Text, SyntaxKind Kind)>[] Lines, int State) Scan(string language, params string[] code)
    {
        var syntax = SyntaxHighlighting.ForLanguage(language)!;
        var tokens = new List<SyntaxToken>();
        var lines = new List<(string, SyntaxKind)>[code.Length];
        var state = 0;
        for (var i = 0; i < code.Length; i++)
        {
            tokens.Clear();
            state = syntax.Tokenize(code[i], state, tokens);
            lines[i] = [.. tokens.Select(token => (code[i].Substring(token.Start, token.Length), token.Kind))];
        }

        return (lines, state);
    }

    [Fact]
    public void YamlColoursKeysScalarsAndBlockText()
    {
        var (lines, state) = Scan("yaml",
            "%YAML 1.2",
            "--- # start",
            "name: \"a # b\" # note",
            "items:",
            "  - &first !tag http://x#y",
            "  - *first",
            "  - {on: true, n: -1.5e3, e: ~, s: 'it''s'}",
            "  - run: |-",
            "      echo \"# not a comment",
            "",
            "      done",
            "    next: null",
            "...");

        Assert.Equal(0, state);
        Assert.Equal(("%YAML 1.2", SyntaxKind.Preprocessor), Assert.Single(lines[0]));
        Assert.Equal([("---", SyntaxKind.Preprocessor), ("# start", SyntaxKind.Comment)], lines[1]);
        Assert.Equal([("name", SyntaxKind.Keyword), (":", SyntaxKind.Punctuation), ("\"a # b\"", SyntaxKind.String),
            ("# note", SyntaxKind.Comment)], lines[2]);
        Assert.Equal([("-", SyntaxKind.Punctuation), ("&first", SyntaxKind.Type), ("!tag", SyntaxKind.Type)],
            lines[4]);
        Assert.Contains(("*first", SyntaxKind.Type), lines[5]);
        Assert.Contains(("on", SyntaxKind.Keyword), lines[6]);
        Assert.Contains(("true", SyntaxKind.Constant), lines[6]);
        Assert.Contains(("-1.5e3", SyntaxKind.Number), lines[6]);
        Assert.Contains(("~", SyntaxKind.Constant), lines[6]);
        Assert.Contains(("'it''s'", SyntaxKind.String), lines[6]);
        Assert.Contains(("|-", SyntaxKind.Operator), lines[7]);
        Assert.Equal(("echo \"# not a comment", SyntaxKind.String), Assert.Single(lines[8]));
        Assert.Empty(lines[9]);
        Assert.Equal(("done", SyntaxKind.String), Assert.Single(lines[10]));
        Assert.Contains(("next", SyntaxKind.Keyword), lines[11]);
        Assert.Contains(("null", SyntaxKind.Constant), lines[11]);
    }

    [Fact]
    public void TomlColoursTablesKeysValuesAndMultilineStrings()
    {
        var (lines, state) = Scan("toml",
            "[server.\"a b\"] # main",
            "[[bin]]",
            "a.\"b\" = 'c:\\' # note",
            "when = 1979-05-27T07:32:00Z",
            "text = \"\"\"one \\\"\"\"",
            "[not] # a table",
            "two\"\"\" ",
            "raw = '''",
            "x''' ",
            "list = [",
            "  [1, 2]",
            "]",
            "t = { on = true, n = 0xff }");

        Assert.Equal(0, state);
        Assert.Equal([("[server.\"a b\"]", SyntaxKind.Type), ("# main", SyntaxKind.Comment)], lines[0]);
        Assert.Equal(("[[bin]]", SyntaxKind.Type), Assert.Single(lines[1]));
        Assert.Equal([("a.\"b\"", SyntaxKind.Keyword), ("=", SyntaxKind.Operator), ("'c:\\'", SyntaxKind.String),
            ("# note", SyntaxKind.Comment)], lines[2]);
        Assert.Contains(("1979-05-27T07:32:00Z", SyntaxKind.Number), lines[3]);
        Assert.Equal(("[not] # a table", SyntaxKind.String), Assert.Single(lines[5]));
        Assert.Equal(("two\"\"\"", SyntaxKind.String), Assert.Single(lines[6]));
        Assert.Equal(("x'''", SyntaxKind.String), Assert.Single(lines[8]));
        Assert.DoesNotContain(lines[10], static token => token.Kind == SyntaxKind.Type);
        Assert.Contains(("on", SyntaxKind.Keyword), lines[12]);
        Assert.Contains(("true", SyntaxKind.Constant), lines[12]);
        Assert.Contains(("0xff", SyntaxKind.Number), lines[12]);
    }

    [Fact]
    public void ShellColoursWordsVariablesQuotesAndComments()
    {
        var (lines, state) = Scan("bash",
            "#!/bin/sh",
            "deploy() { # go",
            "  if [ $# -gt 2 ]; then echo a#b \\\" ${name:-x} $(date); fi",
            "  msg=\"hi $USER, \\\"you\\\"",
            "  # still text ${HOME}\"; exit 1",
            "  x='no $escape \\",
            "  done' $'it\\'s' <<<word",
            "}");

        Assert.Equal(0, state);
        Assert.Equal(("#!/bin/sh", SyntaxKind.Comment), Assert.Single(lines[0]));
        Assert.Equal(("deploy", SyntaxKind.Function), lines[1][0]);
        Assert.Equal(("# go", SyntaxKind.Comment), lines[1][^1]);
        Assert.Contains(("if", SyntaxKind.Keyword), lines[2]);
        Assert.Contains(("$#", SyntaxKind.Type), lines[2]);
        Assert.Contains(("2", SyntaxKind.Number), lines[2]);
        Assert.Contains(("${name:-x}", SyntaxKind.Type), lines[2]);
        Assert.Contains(("$(", SyntaxKind.Punctuation), lines[2]);
        Assert.DoesNotContain(lines[2], static token => token.Kind is SyntaxKind.Comment or SyntaxKind.String);
        Assert.Contains(("$USER", SyntaxKind.Type), lines[3]);
        Assert.Equal(("  # still text ", SyntaxKind.String), lines[4][0]);
        Assert.Contains(("${HOME}", SyntaxKind.Type), lines[4]);
        Assert.Contains(("exit", SyntaxKind.Keyword), lines[4]);
        Assert.Equal(("  done'", SyntaxKind.String), lines[6][0]);
        Assert.Contains(("$'it\\'s'", SyntaxKind.String), lines[6]);
    }

    [Fact]
    public void ShellHereDocumentsStayPlainUntilTheirDelimiter()
    {
        var (lines, state) = Scan("sh", "cat <<-'END' > out", "it's \"plain\"", "\tEND", "echo $((1<<n))");

        Assert.Equal(0, state);
        Assert.Empty(lines[1]);
        Assert.Empty(lines[2]);
        Assert.Contains(("<", SyntaxKind.Operator), lines[3]);
    }

    [Fact]
    public void CssColoursSelectorsPropertiesAndValues()
    {
        var (lines, state) = Scan("css",
            "@media (max-width: 600px) {",
            "  a.btn:hover > #main, #fff {",
            "    color: #ff0000; margin: -.5em 10% !important;",
            "    --gap: calc(1px + var(--x));",
            "    background: url(http://x/a.png) none; /* open",
            "    still */ content: \"}\"",
            "  }",
            "}");

        Assert.Equal(0, state);
        Assert.Contains(("@media", SyntaxKind.Preprocessor), lines[0]);
        Assert.Contains(("max-width", SyntaxKind.Keyword), lines[0]);
        Assert.Contains(("600px", SyntaxKind.Number), lines[0]);
        Assert.Contains(("a", SyntaxKind.Type), lines[1]);
        Assert.Contains((".btn", SyntaxKind.Type), lines[1]);
        Assert.Contains(("#main", SyntaxKind.Type), lines[1]);
        Assert.Contains(("color", SyntaxKind.Keyword), lines[2]);
        Assert.Contains(("#ff0000", SyntaxKind.Number), lines[2]);
        Assert.Contains(("-.5em", SyntaxKind.Number), lines[2]);
        Assert.Contains(("10%", SyntaxKind.Number), lines[2]);
        Assert.Contains(("!important", SyntaxKind.Keyword), lines[2]);
        Assert.Contains(("--gap", SyntaxKind.Keyword), lines[3]);
        Assert.Contains(("calc", SyntaxKind.Function), lines[3]);
        Assert.Contains(("http://x/a.png", SyntaxKind.String), lines[4]);
        Assert.Contains(("none", SyntaxKind.Constant), lines[4]);
        Assert.Equal(("    still */", SyntaxKind.Comment), lines[5][0]);
        Assert.Contains(("\"}\"", SyntaxKind.String), lines[5]);
    }

    [Theory]
    [InlineData("scss", true)]
    [InlineData("less", true)]
    [InlineData("css", false)]
    public void OnlyPreprocessedStylesHaveLineComments(string language, bool comments)
    {
        var (lines, _) = Scan(language, "$gap: 2px; // note");

        Assert.Equal(comments, lines[0].Contains(("// note", SyntaxKind.Comment)));
        Assert.Contains(("$gap", SyntaxKind.Constant), lines[0]);
    }

    [Fact]
    public void HtmlColoursTagsAndKeepsScriptTextFromLeaking()
    {
        var (lines, state) = Scan("html",
            "<!DOCTYPE html>",
            "<!-- c --><a href=/x/y?a=1 title='t'>1 < 2, it's</a>",
            "<SCRIPT type=module>",
            "if (a<b && s != \"<\") { x = '",
            "</script><p>&amp;</p>",
            "<style>a::after { content: \"<\" }</style><b>");

        Assert.Equal(0, state);
        Assert.Contains(("DOCTYPE", SyntaxKind.Type), lines[0]);
        Assert.Equal(("<!-- c -->", SyntaxKind.Comment), lines[1][0]);
        Assert.Contains(("/x/y?a=1", SyntaxKind.String), lines[1]);
        Assert.Contains(("'t'", SyntaxKind.String), lines[1]);
        Assert.DoesNotContain(("'s</a>", SyntaxKind.String), lines[1]);
        Assert.Contains(("module", SyntaxKind.String), lines[2]);
        Assert.Empty(lines[3]);
        Assert.Contains(("p", SyntaxKind.Type), lines[4]);
        Assert.Contains(("&amp;", SyntaxKind.Constant), lines[4]);
        Assert.DoesNotContain(lines[5], static token => token.Kind == SyntaxKind.String);
        Assert.Contains(("b", SyntaxKind.Type), lines[5]);
    }

    [Theory]
    [InlineData("c", "static int main(void) { return NULL; } // x", "static", "int", "NULL")]
    [InlineData("cpp", "template <typename T> void f(T* p = nullptr); // x", "template", "void", "nullptr")]
    [InlineData("java", "public boolean ok = true; // x", "public", "boolean", "true")]
    [InlineData("go", "func f() error { return nil } // x", "func", "error", "nil")]
    [InlineData("rust", "fn f<'a>(s: &'a str) -> bool { true } // x", "fn", "str", "true")]
    [InlineData("wgsl", "var<uniform> v: vec4 = vec4(true); // x", "uniform", "vec4", "true")]
    [InlineData("shaderlab", "uniform float4 _Color = false; // x", "uniform", "float4", "false")]
    public void CLikeLanguagesColourTheirWords(string language, string line, string keyword, string type,
        string constant)
    {
        var (lines, state) = Scan(language, line);

        Assert.Equal(0, state);
        Assert.Contains((keyword, SyntaxKind.Keyword), lines[0]);
        Assert.Contains((type, SyntaxKind.Type), lines[0]);
        Assert.Contains((constant, SyntaxKind.Constant), lines[0]);
        Assert.Contains(("// x", SyntaxKind.Comment), lines[0]);
    }

    [Fact]
    public void JsonWithCommentsAndRawStringsCarryAcrossLines()
    {
        var (json, _) = Scan("jsonc", "/* a", "b */ {\"k\": null} // c");
        var (go, state) = Scan("go", "s := `a", "b` // c");

        Assert.Equal(("b */", SyntaxKind.Comment), json[1][0]);
        Assert.Contains(("// c", SyntaxKind.Comment), json[1]);
        Assert.Equal(("b`", SyntaxKind.String), go[1][0]);
        Assert.Equal(0, state);
    }

    [Theory]
    [InlineData("yaml", "#", true)]
    [InlineData("yml", "#", true)]
    [InlineData("toml", "#", false)]
    [InlineData("shellscript", "#", false)]
    [InlineData("shell", "#", false)]
    [InlineData("scss", "//", false)]
    [InlineData("jsonc", "//", false)]
    [InlineData("rust", "//", false)]
    [InlineData("css", null, false)]
    [InlineData("HTML", null, false)]
    [InlineData("json", null, false)]
    [InlineData("md", null, false)]
    [InlineData("ini", ";", false)]
    [InlineData("py", "#", true)]
    [InlineData("csharp", "//", false)]
    public void LanguageServicesFollowTheLanguage(string language, string? comment, bool indented)
    {
        var services = LanguageServices.ForLanguage(language);

        Assert.NotNull(services.Highlighter);
        Assert.Equal(comment, services.LineComment);
        Assert.Equal(indented, services.Folding is IndentationFoldingProvider);
    }
}
