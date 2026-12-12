using Guinevere.Tests.Mocks;

namespace Guinevere.Tests;

/// <summary>Exercises the native text shaper, font fallback, and rendering for localized labels.</summary>
public sealed class LocalizedRenderingTests
{
    [Theory]
    [InlineData("你好世界你")]
    [InlineData("今日は晴れ")]
    public void UnspacedCjkLabelsFitTheAvailableWidth(string text)
    {
        const float size = 24f;
        using var harness = new FrameHarness();
        var font = Font.FromFile(Path.Combine(AppContext.BaseDirectory, "Fonts", "LocalText-Korean.otf"));
        var width = 2 * size + 0.1f;
        harness.Gui.TextShaper = ComplexTextShaper.Instance;

        TextLayout? layout = null;
        harness.Frame(gui => layout = gui.DrawRichText(text, wrapWidth: width, size: size, font: font).Layout);

        Assert.Equal(new[] { 0, 2, 4 }, layout!.Lines.Select(line => line.Start));
        Assert.All(layout.Lines, line => Assert.InRange(line.Width, 1f, width));
        Assert.All(layout.Runs.SelectMany(run => run.Glyphs!.Ids), glyph => Assert.NotEqual((ushort)0, glyph));

        var click = new Vector2(layout.Lines[0].Width - 1f, layout.Lines[0].Height / 2f);
        Assert.Equal(2, layout.OffsetAt(click));
        Assert.Equal(1, layout.ElementOffsetAt(click));
        font.Dispose();
    }

    [Fact]
    public void DecomposedHangulDrawsTheSameGlyphsAsPrecomposedSyllables()
    {
        const string precomposed = "한글";
        const string decomposed = "\u1112\u1161\u11AB\u1100\u1173\u11AF";
        using var harness = new FrameHarness();
        var latin = Font.FromFile(FontRegistryTests.FontPath());
        var korean = Font.FromFile(Path.Combine(AppContext.BaseDirectory, "Fonts", "LocalText-Korean.otf"));
        latin.Fallbacks = [korean];
        harness.Gui.TextShaper = ComplexTextShaper.Instance;

        TextLayout? expected = null;
        TextLayout? actual = null;
        harness.Frame(gui =>
        {
            expected = gui.DrawRichText(precomposed, size: 24, font: latin).Layout;
            actual = gui.DrawRichText(decomposed, size: 24, font: latin).Layout;
        });

        var expectedRun = Assert.Single(expected!.Runs);
        var actualRun = Assert.Single(actual!.Runs);
        Assert.Equal(decomposed, actual.Text);
        Assert.Equal(korean.FamilyName, actualRun.Font.FamilyName);
        Assert.Equal(2, actualRun.Glyphs!.Ids.Length);
        Assert.All(actualRun.Glyphs.Ids, glyph => Assert.NotEqual((ushort)0, glyph));
        Assert.Equal(expectedRun.Glyphs!.Ids, actualRun.Glyphs.Ids);
        Assert.Equal(expected.Width, actual.Width, 3);
        Assert.Equal(expected.Height, actual.Height, 3);

        var line = Assert.Single(actual.Lines);
        Assert.InRange(line.Baseline, 1f, line.Height);
        for (var x = 0f; x <= line.Width; x += 1f)
        {
            Assert.True(actual.OffsetAt(new Vector2(x, line.Height / 2f)) is 0 or 3 or 6);
        }

        latin.Dispose();
        korean.Dispose();
    }
}
