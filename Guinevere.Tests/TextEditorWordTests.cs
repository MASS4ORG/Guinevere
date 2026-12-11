namespace Guinevere.Tests;

public class TextEditorWordTests
{
    [Theory]
    [InlineData("alpha beta", 2, 0, 5)]
    [InlineData("alpha beta", 8, 6, 10)]
    [InlineData("one\ntwo", 5, 4, 7)]
    [InlineData("alpha beta", 100, 6, 10)]
    [InlineData("org.MASS4.rimworld", 1, 0, 3)]
    [InlineData("org.MASS4.rimworld", 4, 4, 9)]
    [InlineData("org.MASS4.rimworld", 12, 10, 18)]
    [InlineData("org.MASS4.rimworld", 3, 3, 4)]
    [InlineData("今日は晴れです", 1, 0, 2)]
    [InlineData("今日は晴れです", 3, 3, 5)]
    [InlineData("我爱自然语言处理", 0, 0, 1)]
    [InlineData("cafe\u0301🙂x", 3, 0, 5)]
    [InlineData("a\U0001F600b", 2, 1, 3)]
    [InlineData("한글 테스트", 1, 0, 2)]
    [InlineData("", 0, 0, 0)]
    public void DoubleClickSelectsOnlyTheWordAtTheCaret(string text, int index, int start, int end) =>
        Assert.Equal((start, end), TextEditor.WordAt(text, index));

    [Fact]
    public void CtrlLeftFromInsideAWordMovesToItsStart()
    {
        Assert.Equal(6, UnicodeTextBoundaries.WordLeft("hello brave world", 9));
    }

    [Fact]
    public void CtrlRightMovesFromWhitespaceToTheNextWordStart()
    {
        Assert.Equal(8, UnicodeTextBoundaries.WordRight("hello   brave world", 5));
    }

    [Fact]
    public void CtrlRightStopsAtTheNextDictionaryWordInUnspacedJapanese()
    {
        Assert.Equal(2, UnicodeTextBoundaries.WordRight("今日は晴れです", 0));
    }

    [Fact]
    public void WordSelectionHandlesUnpairedSurrogates()
    {
        const string text = "a\uD800b";

        Assert.Equal((1, 2), TextEditor.WordAt(text, 1));
    }
}
