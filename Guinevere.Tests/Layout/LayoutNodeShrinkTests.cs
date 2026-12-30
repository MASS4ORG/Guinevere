using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Layout;

/// <summary>Text keeps inside the width layout gives it, while text nothing limits keeps its natural size.</summary>
public class LayoutNodeShrinkTests
{
    const string Long = "A sentence that is much wider than the box it is drawn in";
    const float Tolerance = 0.6f;

    static void InBox(float width, Axis direction, Action<Gui> draw, int frames = 1)
    {
        using var harness = new FrameHarness(800);
        for (var i = 0; i < frames; i++)
        {
            harness.Frame(gui =>
            {
                using (gui.Node(width, 40).Direction(direction).Enter())
                {
                    draw(gui);
                }
            });
        }
    }

    static string Shown(TextLayout layout) => string.Concat(layout.Runs.Select(static run => run.Text));

    [Theory]
    [InlineData(Axis.Vertical)]
    [InlineData(Axis.Horizontal)]
    public void TextWiderThanItsContainerEndsInAnEllipsisAndKeepsItsWholeSource(Axis direction)
    {
        RichTextResult result = default;
        InBox(120f, direction, gui => result = gui.DrawRichText(Long, size: 14));

        Assert.InRange(result.Node.Rect.W, 1f, 120f + Tolerance);
        Assert.InRange(result.Layout.Width, 1f, 120f + Tolerance);
        Assert.EndsWith("…", Shown(result.Layout), StringComparison.Ordinal);
        Assert.Equal(Long, result.Layout.Text);
        Assert.True(result.Node.IsTextShortened);
    }

    /// <summary>A container sized by its text, at every fractional position, must not shorten it by rounding.</summary>
    [Fact]
    public void TextThatSizesItsContainerKeepsItsNaturalWidth()
    {
        using var harness = new FrameHarness(800);
        for (var step = 0; step < 40; step++)
        {
            RichTextResult result = default;
            var natural = 0f;
            var margin = step * 0.137f;
            harness.Frame(gui =>
            {
                natural = gui.LayoutPlainText(Long, size: 13.3f).Width;
                using (gui.Node().Width(Size.FitContent()).Margin(margin).Padding(margin)
                           .Direction(Axis.Horizontal).Enter())
                {
                    result = gui.DrawRichText(Long, size: 13.3f);
                }
            });

            Assert.Equal(natural, result.Layout.Width);
            Assert.False(result.Node.IsTextShortened);
        }
    }

    [Fact]
    public void LongestTextInARowGivesWayFirst()
    {
        LayoutNode shortText = null!, longText = null!, last = null!;
        InBox(160f, Axis.Horizontal, gui =>
        {
            shortText = gui.DrawText("Short", 14);
            longText = gui.DrawText(Long, 14);
            last = gui.DrawText("end", 14);
        });

        Assert.False(shortText.IsTextShortened);
        Assert.False(last.IsTextShortened);
        Assert.True(longText.IsTextShortened);
        Assert.Equal(last.Rect.X, longText.Rect.X + longText.Rect.W, Tolerance);
        Assert.InRange(last.Rect.X + last.Rect.W, 0f, 160f + Tolerance);
    }

    [Fact]
    public void SizesTheCallerSetAreNotShrunk()
    {
        LayoutNode fixedNode = null!, text = null!;
        InBox(160f, Axis.Horizontal, gui =>
        {
            text = gui.DrawText(Long, 14);
            fixedNode = gui.Node(100, 20);
        });

        Assert.Equal(100f, fixedNode.Rect.W);
        Assert.Equal(60f, text.Rect.W, Tolerance);
    }

    /// <summary>Buttons in a row too narrow for them keep a few letters instead of going blank.</summary>
    [Fact]
    public void TextInsideShrinkingContainersKeepsAFewLetters()
    {
        var shown = new List<string>();
        void Button(Gui gui, string label)
        {
            using (gui.Node().Padding(12f, 0f).Direction(Axis.Horizontal).Enter())
            {
                shown.Add(Shown(gui.DrawRichText(label, size: 14).Layout));
            }
        }

        InBox(100f, Axis.Horizontal, gui =>
        {
            shown.Clear();
            Button(gui, "Overview");
            Button(gui, "Details");
            Button(gui, "History");
        });

        Assert.All(shown, static text => Assert.Matches("^.+…$", text));
    }

    /// <summary>A label a little wider than its button's content box uses the padding before it is cut.</summary>
    [Theory]
    [InlineData(6f, false)]
    [InlineData(30f, true)]
    public void CenteredTextUsesHalfThePaddingBeforeItIsShortened(float missing, bool shortened)
    {
        RichTextResult result = default;
        LayoutNode button = null!;
        InBox(400f, Axis.Horizontal, gui =>
        {
            var natural = gui.LayoutPlainText("Rescan all", size: 14).Width;
            button = gui.Node(natural + 32f - missing, 24).Padding(16f, 0f).Direction(Axis.Horizontal)
                .AlignContent(0.5f);
            using (button.Enter())
            {
                result = gui.DrawRichText("Rescan all", size: 14);
            }
        });

        var left = result.Node.Rect.X - button.Rect.X;
        Assert.Equal(shortened, result.Node.IsTextShortened);
        Assert.Equal(shortened ? 8f : 16f - missing / 2f, left, Tolerance);
        Assert.Equal(left, button.Rect.X + button.Rect.W - result.Node.Rect.X - result.Node.Rect.W, Tolerance);
    }

    [Fact]
    public void OverflowOptionLetsTextRunPastItsContainer()
    {
        RichTextResult option = default, inherited = default;
        InBox(120f, Axis.Vertical, gui =>
            option = gui.DrawRichText(Long, size: 14, layout: new TextLayoutOptions { Overflow = true }));
        InBox(120f, Axis.Vertical, gui =>
        {
            gui.CurrentNode.TextOverflow();
            inherited = gui.DrawRichText(Long, size: 14);
        });

        Assert.All([option, inherited], static result =>
        {
            Assert.InRange(result.Layout.Width, 200f, 800f);
            Assert.Equal(Long, Shown(result.Layout));
        });
    }

    [Fact]
    public void IconsAreNeverReplacedByTheMarker()
    {
        LayoutNode icon = null!, glyph = null!;
        InBox(8f, Axis.Vertical, gui =>
        {
            icon = gui.DrawText("W", 24);
            glyph = gui.DrawGlyph('W', 24);
        });

        Assert.All([icon, glyph], static node => Assert.InRange(node.Rect.W, 12f, 40f));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ContentReachedByScrollingSidewaysKeepsItsWidth(bool scrollX)
    {
        LayoutNode text = null!;
        InBox(120f, Axis.Vertical, gui =>
        {
            gui.ScrollContainer(scrollX, scrollY: false);
            using (gui.Node(-1, 20).ExpandWidth().Direction(Axis.Horizontal).Enter())
            {
                text = gui.DrawText(Long, 14);
            }
        });

        Assert.Equal(scrollX, !text.IsTextShortened);
    }

    /// <summary>Text wrapped wider than its container wraps again, on no more lines than its height allows.</summary>
    [Fact]
    public void WrappedTextWrapsAgainInsideANarrowerContainer()
    {
        RichTextResult result = default;
        InBox(120f, Axis.Vertical, gui => result = gui.DrawRichText(Long, wrapWidth: 220f, size: 14));

        Assert.InRange(result.Layout.Width, 1f, 120f + Tolerance);
        Assert.InRange(result.Layout.Height, 1f, result.Node.Rect.H + Tolerance);
    }

    [Fact]
    public void WidthSetOnATextNodeLimitsItsText()
    {
        LayoutNode narrow = null!, wide = null!;
        InBox(400f, Axis.Vertical, gui =>
        {
            narrow = gui.DrawText(Long, 14).Width(80);
            wide = gui.DrawText("Fits", 14).Width(80);
        });

        Assert.True(narrow.IsTextShortened);
        Assert.False(wide.IsTextShortened);
    }

    /// <summary>What a maximum width takes from a child goes to the expanding child beside it.</summary>
    [Fact]
    public void ExpandingChildTakesTheSpaceAMaximumLeaves()
    {
        LayoutNode rest = null!;
        InBox(200f, Axis.Horizontal, gui =>
        {
            gui.Node(150, 20).MaxWidth(50);
            rest = gui.Node(-1, 20).ExpandWidth();
        });

        Assert.Equal((50f, 150f), (rest.Rect.X, rest.Rect.W));
    }

    [Fact]
    public void ShortenedTextIsLaidOutOnceAndThenReused()
    {
        using var harness = new FrameHarness(800);
        static void Draw(Gui gui)
        {
            using (gui.Node(120, 40).Enter())
            {
                gui.DrawText(Long, 14);
            }
        }

        harness.Frame(Draw);
        var builds = harness.Gui.TextLayoutBuilds;
        harness.Frame(Draw);
        harness.Frame(Draw);

        Assert.Equal(builds, harness.Gui.TextLayoutBuilds);
        Assert.InRange(AllocationProbe.BytesPerFrame(() => harness.Frame(Draw)), 0, 1024);
    }
}
