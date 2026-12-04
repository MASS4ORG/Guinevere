namespace Guinevere.Tests;

public class TextLayoutContentRangeTests
{
    [Fact]
    public void PlainTextHasOneRangeCoveringTheText()
    {
        var range = Assert.Single(new TextLayoutContent("abc").Ranges);

        Assert.Equal(3, range.End);
    }

    [Fact]
    public void StyledTextUsesItsOwnRanges()
    {
        var styled = RichTextContent.Plain("abc");

        Assert.Equal(styled.Ranges, new TextLayoutContent("abc", styled).Ranges);
    }
}
