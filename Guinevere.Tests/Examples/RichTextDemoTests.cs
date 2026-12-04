using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Examples;

public class RichTextDemoTests
{
    [Fact]
    public void PageDrawsAndReusesItsLayoutsAcrossFrames()
    {
        using var harness = new FrameHarness(800, 900);
        static void Draw(Gui gui) => Example01.Example01.RichTextDemo(gui, Shared.ColorPalette.Dark);

        harness.Frame(Draw);
        var builds = harness.Gui.TextLayoutBuilds;
        harness.Frame(Draw);

        Assert.Equal(builds, harness.Gui.TextLayoutBuilds);
        Assert.Equal("none", Example01.Example01.RichTextLinks.Hovered);
    }

    [Fact]
    public void HighlighterStylesKeywordsStringsNumbersCommentsAndTypes()
    {
        var p = Shared.ColorPalette.Dark;
        const string source = "// note\npublic Greeter x = \"hi\" + 42;";

        var ranges = Example01.Example01.Highlight(source, p).Content.Ranges;
        Color? ColorAt(int offset) => ranges.Single(range => range.Start <= offset && offset < range.End).Style.Color;

        Assert.Equal(p.TextDim, ColorAt(0));
        Assert.Equal(p.Accent, ColorAt(source.IndexOf("public", StringComparison.Ordinal)));
        Assert.Equal(p.Pick(4), ColorAt(source.IndexOf("Greeter", StringComparison.Ordinal)));
        Assert.Null(ColorAt(source.IndexOf(" x", StringComparison.Ordinal) + 1));
        Assert.Equal(p.Positive, ColorAt(source.IndexOf('"')));
        Assert.Equal(p.Warning, ColorAt(source.IndexOf("42", StringComparison.Ordinal)));
    }
}
