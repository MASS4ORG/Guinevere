using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class InfoBoxDrawerTests
{
    [Fact]
    public void BuiltinRegistryIncludesInfoBoxDecorator()
    {
        var drawer = FormDrawers.Default.AttributeDrawer(typeof(InfoBoxAttribute));

        Assert.IsType<InfoBoxDrawer>(drawer);
        Assert.Equal(-90, drawer!.Order);
    }

    [Fact]
    public void MessageUsesHostTranslationWhenConfigured()
    {
        var info = new InfoBoxAttribute("Saved locally");
        var context = new FormRenderContext { Translate = static text => $"localized:{text}" };

        Assert.Equal("localized:Saved locally", InfoBoxDrawer.Message(info.Message, context));
    }

    [Fact]
    public void MessageUsesOriginalTextWithoutTranslator()
    {
        var info = new InfoBoxAttribute("Check this value");

        Assert.Equal(info.Message, InfoBoxDrawer.Message(info.Message, new FormRenderContext()));
    }

    [Fact]
    public void SeverityColorsComeFromBaseStylesheetTokens()
    {
        using var harness = new FrameHarness();

        Assert.Equal(ExcaliburStyles.TokenColor(harness.Gui, "info"),
            InfoBoxDrawer.SeverityColor(harness.Gui, InfoBoxType.Info));
        Assert.Equal(ExcaliburStyles.TokenColor(harness.Gui, "warning"),
            InfoBoxDrawer.SeverityColor(harness.Gui, InfoBoxType.Warning));
        Assert.Equal(ExcaliburStyles.TokenColor(harness.Gui, "negative"),
            InfoBoxDrawer.SeverityColor(harness.Gui, InfoBoxType.Error));
    }
}
