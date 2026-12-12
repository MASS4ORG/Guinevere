using Guinevere.Tests.Mocks;

namespace Guinevere.Tests;

/// <summary>Line wrapping reshapes contextual runs with only the text that remains on that line.</summary>
public class TextLineShapingTests
{
    [Fact]
    public void ArabicLineRetainsInlineImageWidth()
    {
        using var surface = SKSurface.Create(new SKImageInfo(4, 4));
        using var image = surface.Snapshot();
        var content = new RichText().Append("لا").AppendImage(image, 20, 10).Append("لا");
        var font = Font.FromFile(Path.Combine(AppContext.BaseDirectory, "Fonts", "LocalText-Arabic.ttf"));
        using var harness = new FrameHarness();
        harness.Gui.TextShaper = ComplexTextShaper.Instance;
        TextLayout? layout = null;
        harness.Frame(gui => layout = gui.LayoutText(content, 100, 20, font,
            new TextLayoutOptions { WrapMode = TextWrapMode.Character }));

        var run = Assert.Single(layout!.Runs, run => run.Image is not null);
        Assert.Equal(20, run.Width, 2);
        font.Dispose();
    }

    [Theory]
    [InlineData(TextWrapMode.Character)]
    [InlineData(TextWrapMode.WordThenCharacter)]
    public void ArabicBreakInsideLamAlefUsesEachLinesIsolatedShape(TextWrapMode mode)
    {
        const string text = "لا";
        var font = Font.FromFile(Path.Combine(AppContext.BaseDirectory, "Fonts", "LocalText-Arabic.ttf"));
        var drawingFont = font.Resized(20);
        var shaper = ComplexTextShaper.Instance;
        var joined = shaper.Shape(drawingFont, text, 0, text.Length, true, TextRunDirection.RightToLeft);
        using var harness = new FrameHarness();
        harness.Gui.TextShaper = shaper;
        TextLayout? layout = null;
        TextLayout? unwrapped = null;
        harness.Frame(gui =>
        {
            layout = gui.LayoutText(text, 0.1f, 20, font, new TextLayoutOptions { WrapMode = mode });
            unwrapped = gui.LayoutText(text, size: 20, font: font);
        });

        Assert.Equal(2, layout!.Lines.Count);
        var drawnGlyphs = new List<ushort>();
        for (var lineIndex = 0; lineIndex < layout.Lines.Count; lineIndex++)
        {
            var line = layout.Lines[lineIndex];
            var source = text[line.Start..line.End];
            var expected = shaper.Shape(drawingFont, source, 0, source.Length, true,
                TextRunDirection.RightToLeft);
            var run = Assert.Single(layout.Runs, run => run.Start == line.Start && run.End == line.End);

            Assert.Equal(expected.Glyphs, run.Glyphs!.Ids);
            Assert.Equal(expected.Advances.Sum(), run.Width, 2);
            drawnGlyphs.AddRange(run.Glyphs.Ids);
        }

        Assert.False(joined.Glyphs.SequenceEqual(drawnGlyphs));
        Assert.NotEqual(unwrapped!.CaretBounds(0).X, unwrapped.CaretBounds(1).X);
        Assert.NotEqual(unwrapped.CaretBounds(1).X, unwrapped.CaretBounds(2).X);
        var last = layout.Lines[^1];
        Assert.Equal(last.Start, layout.OffsetAt(new Vector2(100, last.Y + 1)));
        Assert.Equal(last.End, layout.OffsetAt(new Vector2(-100, last.Y + 1)));
        font.Dispose();
        drawingFont.Dispose();
    }

    [Fact]
    public void LatinLigatureKeepsCaretPositionsAtBothGraphemes()
    {
        const string text = "fi";
        var font = Font.FromFile(FontRegistryTests.FontPath());
        var shaper = ComplexTextShaper.Instance;
        var shaped = shaper.Shape(font, text, 0, text.Length, true, TextRunDirection.LeftToRight);
        using var harness = new FrameHarness();
        harness.Gui.TextShaper = shaper;
        TextLayout? layout = null;
        harness.Frame(gui => layout = gui.LayoutText(text, size: font.Size, font: font));

        Assert.Single(shaped.Glyphs);
        Assert.NotEqual(layout!.CaretBounds(0).X, layout.CaretBounds(1).X);
        Assert.NotEqual(layout.CaretBounds(1).X, layout.CaretBounds(2).X);
        font.Dispose();
    }

    [Fact]
    public void CombiningMarkKeepsItsCaretOffsetZeroWidth()
    {
        const string text = "a\u0301";
        var font = Font.FromFile(FontRegistryTests.FontPath());
        using var harness = new FrameHarness();
        harness.Gui.TextShaper = ComplexTextShaper.Instance;
        TextLayout? layout = null;
        harness.Frame(gui => layout = gui.LayoutText(text, size: font.Size, font: font));

        Assert.Equal(layout!.CaretBounds(1).X, layout.CaretBounds(2).X, 3);
        font.Dispose();
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.1f)]
    public void ArabicStyleBoundariesKeepLineContext(float maxWidth)
    {
        const string text = "لا";
        var font = Font.FromFile(Path.Combine(AppContext.BaseDirectory, "Fonts", "LocalText-Arabic.ttf"));
        var shaper = ComplexTextShaper.Instance;
        var content = new RichText()
            .Append("ل", new TextSpanStyle { Color = Color.Red })
            .Append("ا", new TextSpanStyle { Color = Color.Blue });
        using var harness = new FrameHarness();
        harness.Gui.TextShaper = shaper;
        TextLayout? layout = null;
        harness.Frame(gui => layout = gui.LayoutText(content, maxWidth, 20, font,
            new TextLayoutOptions { WrapMode = TextWrapMode.Character }));

        foreach (var run in layout!.Runs)
        {
            var line = layout.Lines[layout.LineOf(run.Start)];
            var lineText = text[line.Start..line.End];
            var itemStart = run.Start - line.Start;
            var expected = shaper.Shape(run.Font, lineText, itemStart, run.End - run.Start, true,
                TextRunDirection.RightToLeft);
            Assert.Equal(expected.Glyphs, run.Glyphs!.Ids);
        }

        font.Dispose();
    }
}
