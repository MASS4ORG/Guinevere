using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Examples;

public class LocalizationDemoTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DemoLoadsItsFontsAndRendersAcrossFrames(bool dark)
    {
        using var harness = new FrameHarness(500, 600);
        ExcaliburStyles.SetTheme(harness.Gui, dark ? ExcaliburStyles.Dark : ExcaliburStyles.Light);
        var originalShaper = harness.Gui.TextShaper;

        harness.Frame(Controls01.Program.LocalizationRow);
        harness.Frame(Controls01.Program.LocalizationRow);

        Assert.Same(originalShaper, harness.Gui.TextShaper);
        var font = harness.Gui.Fonts.Resolve("Demo Korean.otf, Demo Arabic.ttf, Demo Hebrew.ttf");
        Assert.NotNull(font);
        Assert.Equal(2, font.Fallbacks.Count);
        var node = Assert.Single(harness.Gui.RootNode!.Children);
        Assert.Equal(ExcaliburStyles.TokenColor(harness.Gui, "text"),
            node.Scope.Get<LayoutNodeScopeTextColor>().Value);
        Assert.Equal(ExcaliburStyles.TokenColor(harness.Gui, "text"),
            node.Children[2].Scope.Get<LayoutNodeScopeTextColor>().Value);
    }
}
