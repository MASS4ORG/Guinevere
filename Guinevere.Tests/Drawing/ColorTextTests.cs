namespace Guinevere.Tests.Drawing;

/// <summary>Color text parsing and formatting shared by every hex field.</summary>
public class ColorTextTests
{
    [Theory]
    [InlineData("#ff0000", 255, 0, 0, 255)]
    [InlineData("ff000080", 255, 0, 0, 128)]
    [InlineData("0xFF0000", 255, 0, 0, 255)]
    [InlineData("  \"#0f0\"  ", 0, 255, 0, 255)]
    [InlineData("'#00f8'", 0, 0, 255, 136)]
    public void ParsesColorsAsCopiedFromOtherTools(string text, int r, int g, int b, int a)
    {
        Assert.True(ColorText.TryParse(text, out var color));

        Assert.Equal((r, g, b, a), (color.R, color.G, color.B, color.A));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a color")]
    [InlineData("#12345")]
    public void RejectsTextThatIsNotAColor(string? text)
    {
        Assert.False(ColorText.TryParse(text, out var color));
        Assert.Equal(default, color);
    }

    [Fact]
    public void FormatsLowercaseHexWithOrWithoutAlpha()
    {
        var color = Color.FromArgb(128, 255, 0, 10);

        Assert.Equal("#ff000a80", ColorText.ToHex(color));
        Assert.Equal("#ff000a80", ColorText.ToHex(color, alpha: true));
        Assert.Equal("#ff000a", ColorText.ToHex(color, alpha: false));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("#ff0000", 6)]
    [InlineData(" # ff 00 00 80 ", 8)]
    [InlineData("#abc", 3)]
    [InlineData("#xyz", -1)]
    [InlineData("0xff0000", -1)]
    public void CountsHexDigitsAndRejectsOtherCharacters(string text, int expected)
    {
        Assert.Equal(expected, ColorText.HexDigitCount(text));
    }
}
