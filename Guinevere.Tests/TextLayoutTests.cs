using Guinevere.Tests.Mocks;

namespace Guinevere.Tests;

/// <summary>The shared text layout: measurement, truncation, hit testing and range geometry.</summary>
public class TextLayoutTests
{
    const string Sentence = "The quick brown fox jumps over the lazy dog";

    [Fact]
    public void RightToLeftLineReversesCaretPositionsAndHitTesting()
    {
        var layout = HebrewLayout("אבג");

        Assert.True(layout.CaretBounds(0).X > layout.CaretBounds(3).X);
        Assert.Equal(3, layout.OffsetAt(new Vector2(-10, 1)));
        Assert.Equal(0, layout.OffsetAt(new Vector2(layout.Width + 10, 1)));
        Assert.Equal(1, layout.MoveCaretVisual(0, false));
    }

    [Fact]
    public void MixedDirectionSelectionCanHaveSeparateVisualRectangles()
    {
        var layout = HebrewLayout("abc אבג def");
        var rects = layout.RangeBounds(0, 5);

        Assert.Equal(2, rects.Count);
        Assert.True(rects[0].X + rects[0].W < rects[1].X);
        Assert.Equal(rects, layout.RangeBounds(5, 0));
    }

    [Fact]
    public void MixedDirectionBoundaryKeepsBothCaretPositions()
    {
        var layout = HebrewLayout("abc אבג def");
        var leading = new TextCaret(4, false);
        var trailing = new TextCaret(4, true);
        var left = layout.CaretBounds(trailing);
        var right = layout.CaretBounds(leading);

        Assert.True(right.X > left.X);
        var afterLeft = layout.MoveCaretVisual(trailing, true);
        var afterRight = layout.MoveCaretVisual(leading, false);
        Assert.True(layout.CaretBounds(afterLeft).X > left.X);
        Assert.True(layout.CaretBounds(afterRight).X < right.X);
        Assert.Equal(trailing, layout.CaretAt(new Vector2(left.X - 0.1f, left.Y + 1)));
        Assert.Equal(leading, layout.CaretAt(new Vector2(right.X - 0.1f, right.Y + 1)));
    }

    [Fact]
    public void WordNavigationUsesTheDirectionOfTheNextVisualRun()
    {
        var layout = HebrewLayout("abc אבג def");
        var state = new TextEditState(layout.Text);
        state.MoveTo(new TextCaret(4, true), false);

        var next = TextEditor.VisualWordOffset(layout, state, right: true);
        Assert.Equal(new TextCaret(4, false), next);
        Assert.True(layout.CaretBounds(next).X > layout.CaretBounds(state.Caret).X);
    }

    [Fact]
    public void InsertKeepsTheCaretOnTheInsertedSideOfADirectionBoundary()
    {
        var state = new TextEditState("abc אבג");
        state.MoveTo(4, false);
        state.Insert("X");
        var layout = HebrewLayout(state.Text);

        Assert.True(state.Caret.Trailing);
        Assert.True(layout.CaretBounds(state.Caret).X < layout.CaretBounds(new TextCaret(5, false)).X);
    }

    [Fact]
    public void CollapsingMixedDirectionSelectionUsesItsVisualEdge()
    {
        var layout = HebrewLayout("abc אבג def");
        var state = new TextEditState(layout.Text);
        state.MoveTo(0, false);
        state.MoveTo(5, true);

        var right = TextEditor.VisualSelectionEdge(layout, state, right: true);
        var left = TextEditor.VisualSelectionEdge(layout, state, right: false);

        Assert.Equal(new TextCaret(4, false), right);
        Assert.Equal(0, left.Offset);
    }

    [Fact]
    public void SoftWrapBoundaryRetainsItsLineAffinity()
    {
        var options = new TextLayoutOptions { WrapMode = TextWrapMode.Character };
        var layout = Layout("abcdef", maxWidth: 20, options: options);
        Assert.True(layout.Lines.Count > 1);
        var offset = layout.Lines[0].End;
        Assert.Equal(offset, layout.Lines[1].Start);

        var previous = layout.CaretBounds(new TextCaret(offset, true));
        var next = layout.CaretBounds(new TextCaret(offset, false));
        Assert.True(previous.Y < next.Y);
    }

    [Fact]
    public void RightToLeftCaretContinuesOnTheNextLine()
    {
        var layout = HebrewLayout("אב\nגד");

        Assert.Equal(3, layout.MoveCaretVisual(2, right: false));
        Assert.Equal(2, layout.MoveCaretVisual(3, right: true));
        Assert.Equal(3, layout.MoveCaretVisual(new TextCaret(2, true), right: false).Offset);
        Assert.Equal(2, layout.MoveCaretVisual(new TextCaret(3, false), right: true).Offset);
        Assert.Equal(0, layout.MoveCaretVisual(new TextCaret(0, false), right: true).Offset);
        Assert.Equal(5, layout.MoveCaretVisual(new TextCaret(5, true), right: false).Offset);
    }

    static TextLayout HebrewLayout(string text)
    {
        var latin = Font.FromFile(FontRegistryTests.FontPath());
        var hebrew = Font.FromFile(Path.Combine(AppContext.BaseDirectory, "Fonts", "LocalText-Hebrew.ttf"));
        latin.Fallbacks = [hebrew];
        var layout = Layout(text, font: latin);
        latin.Dispose();
        hebrew.Dispose();
        return layout;
    }

    [Fact]
    public void ExplicitParagraphDirectionChangesNeutralTextAndOptionsIdentity()
    {
        var options = new TextLayoutOptions { Direction = TextDirection.RightToLeft };
        var layout = Layout("...", options: options);

        Assert.NotEqual(new TextLayoutOptions(), options);
        Assert.True(layout.CaretBounds(0).X > layout.CaretBounds(3).X);
    }

    static TextLayout Layout(RichText text, float maxWidth = 0, TextLayoutOptions? options = null,
        TextAlignment alignment = TextAlignment.Start, float size = 14, Font? font = null)
    {
        using var harness = new FrameHarness();
        TextLayout? layout = null;
        harness.Frame(gui => layout = gui.LayoutText(text, maxWidth, size, font, options, alignment));
        return layout!;
    }

    public static TheoryData<TextWrapMode, float, int> Options => new()
    {
        { TextWrapMode.None, 1.2f, 0 },
        { TextWrapMode.Word, 1.2f, 0 },
        { TextWrapMode.Word, 1.5f, 2 },
        { TextWrapMode.Character, 1f, 0 },
        { TextWrapMode.WordThenCharacter, 2f, 3 },
    };

    [Theory]
    [MemberData(nameof(Options))]
    public void DrawTextNodeMatchesTheMeasuredLayout(TextWrapMode mode, float lineHeight, int maxLines)
    {
        var options = new TextLayoutOptions { WrapMode = mode, LineHeight = lineHeight, MaxLines = maxLines };
        using var harness = new FrameHarness();
        LayoutNode? node = null;
        TextLayout? layout = null;
        harness.Frame(gui =>
        {
            node = gui.DrawText(Sentence, size: 14, wrapWidth: 90, layout: options);
            layout = gui.LayoutText(Sentence, 90, 14, options: options);
        });

        Assert.Equal(layout!.Width, node!.Rect.W, 3);
        Assert.Equal(layout.Height, node.Rect.H, 3);
        Assert.Equal(layout.Lines.Count * 14 * lineHeight, layout.Height, 2);
    }

    [Fact]
    public void LinesKeepWrapOffsetsAndText()
    {
        var layout = Layout(Sentence, 90);

        Assert.True(layout.Lines.Count > 1);
        var rebuilt = string.Join(" ", Enumerable.Range(0, layout.Lines.Count).Select(layout.LineText));
        Assert.Equal(Sentence, rebuilt);
        Assert.All(layout.Lines, static line => Assert.True(line.Width <= 90f + 0.01f));
    }

    [Fact]
    public void CaretAfterATrailingSpaceMovesPastTheSpace()
    {
        var layout = Layout("ab c");

        Assert.True(layout.CaretBounds(3).X > layout.CaretBounds(2).X);
    }

    [Fact]
    public void OffsetAtReturnsEachCharacterFromItsCaretPosition()
    {
        var layout = Layout("Hello world");

        for (var offset = 0; offset <= 11; offset++)
        {
            var caret = layout.CaretBounds(offset);
            Assert.Equal(offset, layout.OffsetAt(new Vector2(caret.X + 0.1f, caret.Y + 1f)));
        }
    }

    [Fact]
    public void OffsetAtClampsOutsideTheBlock()
    {
        var layout = Layout("one\ntwo");

        Assert.Equal(0, layout.OffsetAt(new Vector2(-50, -50)));
        Assert.Equal(7, layout.OffsetAt(new Vector2(500, 500)));
        Assert.Equal(3, layout.OffsetAt(new Vector2(500, 1)));
    }

    [Fact]
    public void SoftWrapBoundaryBelongsToTheNextLine()
    {
        var layout = Layout("abcdefgh", 30, new TextLayoutOptions { WrapMode = TextWrapMode.Character });

        Assert.True(layout.Lines.Count > 1);
        Assert.Equal(1, layout.LineOf(layout.Lines[1].Start));
        Assert.Equal(layout.Lines[1].Y, layout.CaretBounds(layout.Lines[1].Start).Y);
    }

    [Fact]
    public void RangeBoundsReturnsOneRectanglePerTouchedLine()
    {
        var layout = Layout(Sentence, 90);

        var bounds = layout.RangeBounds(0, Sentence.Length);

        Assert.Equal(layout.Lines.Count, bounds.Count);
        Assert.Empty(layout.RangeBounds(3, 3));
        Assert.Equal(layout.RangeBounds(0, 5), layout.RangeBounds(5, 0));
    }

    [Fact]
    public void CharacterBoundsCoversOneTextElement()
    {
        var layout = Layout("a🙂b");

        var emoji = layout.CharacterBounds(1);

        Assert.True(emoji.W > 0f);
        Assert.Equal(layout.CaretBounds(3).X, emoji.X + emoji.W, 2);
        Assert.Equal(Rect.Zero, layout.CharacterBounds(-1));
        Assert.Equal(Rect.Zero, layout.CharacterBounds(4));
    }

    [Theory]
    [InlineData(40f)]
    [InlineData(70f)]
    [InlineData(130f)]
    public void EllipsisStaysInsideTheWidthWhileResizing(float width)
    {
        var layout = Layout(Sentence, width, new TextLayoutOptions { MaxLines = 1 });

        Assert.True(layout.IsTruncated);
        Assert.Single(layout.Lines);
        Assert.EndsWith("…", layout.LineText(0), StringComparison.Ordinal);
        Assert.True(layout.Lines[0].Width <= width + 0.01f);
        Assert.Equal(layout.Lines[0].End, layout.OffsetAt(new Vector2(width, 1)));
    }

    [Fact]
    public void VariationSelectorsKeepSourceOffsetsWithoutDrawing()
    {
        var layout = Layout("A️B");

        Assert.Equal(3, layout.OffsetAt(new Vector2(500, 1)));
        Assert.DoesNotContain(layout.Runs, static run => run.Text.Contains('️'));
        Assert.Equal(layout.CaretBounds(1).X, layout.CaretBounds(2).X, 3);
    }

    [Fact]
    public void EmptyTextHasOneLineOfTheFontHeight()
    {
        var layout = Layout("");

        Assert.Single(layout.Lines);
        Assert.Equal(0f, layout.Width);
        Assert.Equal(14f * 1.2f, layout.Height, 3);
        Assert.Equal(0, layout.OffsetAt(new Vector2(10, 10)));
    }

    [Theory]
    [InlineData(TextAlignment.Center, 0.5f)]
    [InlineData(TextAlignment.End, 1f)]
    public void AlignmentOffsetsShorterLines(TextAlignment alignment, float factor)
    {
        var layout = Layout("a\nlonger line", alignment: alignment);

        var first = layout.Lines[0];
        Assert.Equal((layout.Width - first.Width) * factor, first.X, 3);
        Assert.Equal(first.X, layout.Runs[first.FirstRun].X, 3);
        Assert.Equal(0, layout.OffsetAt(new Vector2(first.X - 1f, 1f)));
    }
}
