using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Controls;

/// <summary>Caret and selection rectangles for single- and multi-line text fields.</summary>
public class TextGeometryTests
{
    const float FontSize = 14f;
    static readonly Rect Inner = new(10, 20, 300, 80);

    static void InNode(Action<Gui, SKFont> body)
    {
        using var harness = new FrameHarness();
        harness.Frame(gui =>
        {
            using (gui.Node(300, 100).Enter())
            {
                if (gui.Pass == Pass.Pass2Render)
                {
                    body(gui, TextEditor.MeasuringFont(gui, FontSize));
                }
            }
        });
    }

    [Fact]
    public void LineHeightScalesTheFontSize()
    {
        Assert.Equal(12f, TextGeometry.LineHeight(10f), 3);
        Assert.Equal(16.8f, TextGeometry.LineHeight(14f), 3);
    }

    [Fact]
    public void SingleLineCaretSitsAfterTheTextBeforeIt()
    {
        InNode(static (gui, font) =>
        {
            var state = new TextEditState("hello");
            state.MoveTo(2, extend: false);

            var caret = TextGeometry.CaretRect(gui, state, state.Text, FontSize, Inner);

            Assert.Equal(Inner.X + TextEditor.MeasureWidth(font, "he"), caret.X, 3);
            Assert.Equal(Inner.Y, caret.Y, 3);
            Assert.Equal(TextGeometry.CaretWidth, caret.W, 3);
            Assert.Equal(Inner.H, caret.H, 3);
        });
    }

    [Fact]
    public void SingleLineCaretPastTheEndStaysAtTheEndOfTheText()
    {
        InNode(static (gui, font) =>
        {
            var state = new TextEditState("ab") { CursorPosition = 99 };

            var caret = TextGeometry.CaretRect(gui, state, state.Text, FontSize, Inner);

            Assert.Equal(Inner.X + TextEditor.MeasureWidth(font, "ab"), caret.X, 3);
        });
    }

    [Fact]
    public void SingleLineSelectionSpansTheSelectedRun()
    {
        InNode(static (gui, font) =>
        {
            var state = new TextEditState("hello");
            state.MoveTo(1, extend: false);
            state.MoveTo(4, extend: true);

            var rect = TextGeometry.SelectionRect(gui, state, state.Text, FontSize, Inner);

            Assert.NotNull(rect);
            Assert.Equal(Inner.X + TextEditor.MeasureWidth(font, "h"), rect.Value.X, 3);
            Assert.Equal(TextEditor.MeasureWidth(font, "ell"), rect.Value.W, 3);
            Assert.Equal(Inner.H, rect.Value.H, 3);
        });
    }

    [Fact]
    public void SingleLineSelectionIsNullWithoutASelection()
    {
        InNode(static (gui, _) =>
        {
            var state = new TextEditState("hello");

            Assert.Null(TextGeometry.SelectionRect(gui, state, state.Text, FontSize, Inner));
        });
    }

    [Fact]
    public void MultilineCaretFollowsItsLineAndColumn()
    {
        InNode(static (gui, font) =>
        {
            var state = new TextEditState("ab\ncde");
            state.MoveTo(5, extend: false);

            var caret = TextGeometry.CaretRectMultiline(gui, state, state.Text, FontSize, Inner);

            Assert.NotNull(caret);
            Assert.Equal(Inner.X + TextEditor.MeasureWidth(font, "cd"), caret.Value.X, 3);
            Assert.Equal(Inner.Y + TextGeometry.LineHeight(FontSize) + 2, caret.Value.Y, 3);
            Assert.Equal(2f, caret.Value.W, 3);
            Assert.Equal(TextGeometry.LineHeight(FontSize) - 4, caret.Value.H, 3);
        });
    }

    [Fact]
    public void MultilineCaretBelowTheVisibleAreaIsNull()
    {
        InNode(static (gui, _) =>
        {
            var state = new TextEditState(string.Join('\n', Enumerable.Repeat("x", 20)));
            state.MoveTo(state.Text.Length, extend: false);

            Assert.Null(TextGeometry.CaretRectMultiline(gui, state, state.Text, FontSize, Inner));
        });
    }

    [Fact]
    public void MultilineSelectionYieldsOneRectPerSelectedLine()
    {
        InNode(static (gui, font) =>
        {
            var state = new TextEditState("abc\n\ndef");
            state.MoveTo(1, extend: false);
            state.MoveTo(6, extend: true);

            var rects = TextGeometry.SelectionRectsMultiline(gui, state, state.Text, FontSize, Inner);

            Assert.Equal(2, rects.Count);
            Assert.Equal(Inner.X + TextEditor.MeasureWidth(font, "a"), rects[0].X, 3);
            Assert.Equal(TextEditor.MeasureWidth(font, "bc"), rects[0].W, 3);
            Assert.Equal(Inner.Y, rects[0].Y, 3);
            Assert.Equal(Inner.Y + TextGeometry.LineHeight(FontSize) * 2, rects[1].Y, 3);
            Assert.Equal(TextEditor.MeasureWidth(font, "d"), rects[1].W, 3);
            Assert.Equal(TextGeometry.LineHeight(FontSize), rects[1].H, 3);
        });
    }

    [Fact]
    public void MultilineSelectionIsEmptyWithoutASelection()
    {
        InNode(static (gui, _) =>
        {
            var state = new TextEditState("abc\ndef");

            Assert.Empty(TextGeometry.SelectionRectsMultiline(gui, state, state.Text, FontSize, Inner));
        });
    }

    [Theory]
    [InlineData("", 0, 0, 0, "")]
    [InlineData("ab\ncd", 2, 0, 2, "ab")]
    [InlineData("ab\ncd", 3, 1, 0, "cd")]
    [InlineData("ab\ncd", 99, 1, 2, "cd")]
    [InlineData("ab\n\ncd", 3, 1, 0, "")]
    [InlineData("ab", -4, 0, 0, "ab")]
    public void LineAndColumnClampToTheText(string text, int position, int line, int column, string lineText)
    {
        Assert.Equal((line, column, lineText), TextGeometry.LineAndColumn(text, position));
    }
}
