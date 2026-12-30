using Guinevere.Tests.Mocks;

namespace Guinevere.Tests;

public class TextLayoutOptionsTests
{
    /// <summary>Finds the nearest prefix on a measured line and prefers the earlier offset in a tie.</summary>
    [Theory]
    [InlineData("", 9f, 0)]
    [InlineData("im", -2f, 0)]
    [InlineData("im", 1f, 0)]
    [InlineData("im", 3f, 1)]
    [InlineData("im", 6f, 2)]
    public void PositionInLineChoosesTheNearestMeasuredPrefix(string line, float x, int expected)
    {
        Assert.Equal(expected, WrappedTextLayout.PositionInLine(static prefix => prefix.Length switch
        {
            0 => 0f,
            1 => 2f,
            _ => 7f,
        }, line, x));
    }

    static float Measure(string text) => text.Length;

    [Fact]
    public void WordThenCharacterSplitsLongWordsAndPreservesOffsets()
    {
        var lines = WrappedTextLayout.Wrap("abcdefgh", 3f, Measure,
            new TextLayoutOptions { WrapMode = TextWrapMode.WordThenCharacter });

        Assert.Equal(["abc", "def", "gh"], lines.Select(static line => line.Text));
        Assert.Equal([0, 3, 6], lines.Select(static line => line.Start));
    }

    [Fact]
    public void EllipsisFitsTheAvailableWidth()
    {
        var lines = WrappedTextLayout.Wrap("abc def ghi", 5f, Measure,
            new TextLayoutOptions { MaxLines = 1, Ellipsis = ".." });

        Assert.Single(lines);
        Assert.Equal("abc..", lines[0].Text);
    }

    /// <summary>Every unwrapped line that does not fit ends in the marker; one that fits exactly stays whole.</summary>
    [Theory]
    [InlineData("abcdefgh", 5f, "abcd…")]
    [InlineData("abcde", 5f, "abcde")]
    [InlineData("abcdefgh\nabc\nabcdef", 5f, "abcd…|abc|abcd…")]
    [InlineData("a🙂🙂🙂", 5f, "a🙂…")]
    [InlineData("abc", 1f, "…")]
    [InlineData("abc", 0.5f, "")]
    public void UnwrappedLinesAreShortenedToTheWidth(string text, float width, string expected)
    {
        var options = new TextLayoutOptions { WrapMode = TextWrapMode.None };

        Assert.Equal(expected, string.Join('|', WrappedTextLayout.Wrap(text, width, Measure, options)
            .Select(static line => line.Text)));
        Assert.Equal(text.Split('\n'), WrappedTextLayout.Wrap(text, width, Measure, options with { Overflow = true })
            .Select(static line => line.Text));
    }

    [Fact]
    public void WrappingSplitsAWordWiderThanTheWidthByDefault()
    {
        Assert.Equal(["ab", "cdef", "gh"], WrappedTextLayout.Wrap("ab cdefgh", 4f, Measure, new TextLayoutOptions())
            .Select(static line => line.Text));
        Assert.Equal(["ab", "cdefgh"], WrappedTextLayout.Wrap("ab cdefgh", 4f, Measure)
            .Select(static line => line.Text));
    }

    [Fact]
    public void OverflowTakesPartInCacheIdentity()
    {
        var options = new TextLayoutOptions();

        Assert.NotEqual(options, options with { Overflow = true });
        Assert.NotEqual(options.GetHashCode(), (options with { Overflow = true }).GetHashCode());
    }

    [Fact]
    public void CharacterWrapKeepsEmojiSurrogatePairsTogether()
    {
        var lines = WrappedTextLayout.Wrap("🙂🙂", 2f, Measure,
            new TextLayoutOptions { WrapMode = TextWrapMode.Character });

        Assert.Equal(["🙂", "🙂"], lines.Select(static line => line.Text));
        Assert.Equal([0, 2], lines.Select(static line => line.Start));
    }

    [Fact]
    public void ParagraphOfOnlySpacesKeepsItsLine()
    {
        var lines = WrappedTextLayout.Wrap("a\n  \nb", 10f, Measure);

        Assert.Equal(["a", "", "b"], lines.Select(static line => line.Text));
        Assert.Equal([0, 2, 5], lines.Select(static line => line.Start));
    }

    [Fact]
    public void EllipsisTruncationNeverSplitsASurrogatePair()
    {
        var lines = WrappedTextLayout.Wrap("ab🙂 cd", 4f, Measure,
            new TextLayoutOptions { MaxLines = 1, Ellipsis = "." });

        Assert.Equal("ab.", lines[0].Text);
    }

    [Fact]
    public void EllipsisWiderThanTheWidthIsShortenedFirst()
    {
        var lines = WrappedTextLayout.Wrap("abc def", 2f, Measure,
            new TextLayoutOptions { MaxLines = 1, Ellipsis = "..." });

        Assert.Equal("..", Assert.Single(lines).Text);
    }

    [Fact]
    public void MultipleSpacesStayInsideAWrappedLine()
    {
        var lines = WrappedTextLayout.Wrap("a  b c", 4f, Measure);

        Assert.Equal(["a  b", "c"], lines.Select(static line => line.Text));
    }

    [Fact]
    public void CjkWrapUsesUnicodeBreaksAndKeepsOriginalUtf16Offsets()
    {
        const string text = "你好世界";
        var lines = WrappedTextLayout.Wrap(text, 2f, Measure);

        Assert.Equal(["你好", "世界"], lines.Select(static line => line.Text));
        Assert.Equal([0, 2], lines.Select(static line => line.Start));
    }

    [Fact]
    public void WordWrapUsesAsciiHyphenBreaks()
    {
        var lines = WrappedTextLayout.Wrap("abc-def", 4f, Measure);

        Assert.Equal(["abc-", "def"], lines.Select(static line => line.Text));
    }

    [Fact]
    public void HardLineSeparatorsKeepTheFollowingSourceOffsets()
    {
        var lines = WrappedTextLayout.Wrap("甲\r\n乙\u2028丙", 10f, Measure);

        Assert.Equal(["甲", "乙", "丙"], lines.Select(static line => line.Text));
        Assert.Equal([0, 3, 5], lines.Select(static line => line.Start));
    }

    [Fact]
    public void TruncationKeepsCombiningSequencesTogether()
    {
        var options = new TextLayoutOptions { MaxLines = 1, Ellipsis = "…" };
        var lines = WrappedTextLayout.Wrap("a\u0301b c", 2f, static text => text.Length, options);

        Assert.Equal("…", Assert.Single(lines).Text);
    }

    [Fact]
    public void CjkLineBreakDoesNotStartALineWithProhibitedPunctuation()
    {
        const string text = "甲，乙";
        var lines = WrappedTextLayout.Wrap(text, 1f, Measure);

        Assert.Equal(["甲，", "乙"], lines.Select(static line => line.Text));
        Assert.Equal([0, 2], lines.Select(static line => line.Start));
    }

    [Fact]
    public void CjkWrapDoesNotSplitCombiningOrSupplementaryGraphemes()
    {
        const string text = "か\u3099🙂語";
        var lines = WrappedTextLayout.Wrap(text, 1f, Measure,
            new TextLayoutOptions { WrapMode = TextWrapMode.Character });

        Assert.Equal(["か\u3099", "🙂", "語"], lines.Select(static line => line.Text));
        Assert.Equal([0, 2, 4], lines.Select(static line => line.Start));
    }

    [Fact]
    public void InvalidOptionsThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(static () =>
            WrappedTextLayout.Wrap("a", 1f, Measure, new TextLayoutOptions { LineHeight = 0f }));
        Assert.Throws<ArgumentOutOfRangeException>(static () =>
            WrappedTextLayout.Wrap("a", 1f, Measure, new TextLayoutOptions { MaxLines = -1 }));
    }

    [Fact]
    public void UnwrappedLinesKeepOriginalOffsets()
    {
        var lines = WrappedTextLayout.Wrap("one\ntwo", 0f, Measure);

        Assert.Equal([0, 4], lines.Select(static line => line.Start));
    }

    [Fact]
    public void DrawTextUsesTheSameLineLimitAndLineHeightInBothPasses()
    {
        using var harness = new FrameHarness();
        LayoutNode? node = null;
        harness.Frame(gui => node = gui.DrawText("one\ntwo\nthree", size: 10f,
            layout: new TextLayoutOptions { MaxLines = 2, LineHeight = 1.5f }));

        Assert.NotNull(node);
        Assert.Equal(30f, node.Rect.H, 1);
    }

    [Fact]
    public void FluentNodeOptionsReachTextDrawnInside()
    {
        using var harness = new FrameHarness();
        LayoutNode? node = null;
        TextLayoutOptions? options = null;
        harness.Frame(gui =>
        {
            using (gui.Node().TextWrap(TextWrapMode.Character).LineHeight(2f).MaxLines(1, "..").Enter())
            {
                options = gui.CurrentNodeScope.Get<LayoutNodeScopeTextLayout>().Value;
                node = gui.DrawText("one\ntwo", size: 10f);
            }
        });

        Assert.Equal(new TextLayoutOptions
        {
            WrapMode = TextWrapMode.Character,
            LineHeight = 2f,
            MaxLines = 1,
            Ellipsis = ".."
        }, options);
        Assert.Equal(20f, node!.Rect.H, 1);
    }

    [Fact]
    public void FluentNodeOptionsRejectInvalidValues()
    {
        using var harness = new FrameHarness();
        harness.Frame(gui =>
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => gui.Node().LineHeight(0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => gui.Node().MaxLines(-1));
        });
    }

    [Fact]
    public void StyleDeclarationsSetInheritedTextLayout()
    {
        var node = LayoutNode.CreateRoot(new Gui(), 100f, 100f);
        var style = new ResolvedStyle(new Dictionary<string, string>
        {
            ["text-wrap"] = "word-then-character",
            ["line-height"] = "1.5",
            ["max-lines"] = "2",
            ["text-ellipsis"] = "'..'",
            ["text-overflow"] = "visible"
        });

        StyleLayout.Apply(node, style);

        var options = node.Scope.Get<LayoutNodeScopeTextLayout>().Value;
        Assert.Equal(TextWrapMode.WordThenCharacter, options.WrapMode);
        Assert.Equal(1.5f, options.LineHeight);
        Assert.Equal(2, options.MaxLines);
        Assert.Equal("..", options.Ellipsis);
        Assert.True(options.Overflow);
    }

    /// <summary>A right-to-left line ends at its left edge, so its marker sits there.</summary>
    [Fact]
    public void ShortenedRightToLeftTextHasItsMarkerAtTheLeft()
    {
        using var harness = new FrameHarness();
        harness.Frame(static gui =>
        {
            var layout = gui.LayoutPlainText("שלום עולם זה טקסט ארוך", 80f, 14f, options: new TextLayoutOptions
            {
                WrapMode = TextWrapMode.None
            });

            var marker = Assert.Single(layout.Runs, static run => run.IsMarker);
            Assert.Equal(0f, marker.X);
            Assert.All(layout.Runs.Where(static run => !run.IsMarker),
                run => Assert.True(run.X >= marker.Width - 0.01f));
            Assert.InRange(layout.Width, 1f, 80f);
        });
    }
}
