using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class AttributeTests
{
    [Fact]
    public void TextAreaKeepsAtLeastOneLineAndMaxNotBelowMin()
    {
        var defaults = new TextAreaAttribute();
        var inverted = new TextAreaAttribute(5, 2);
        var degenerate = new TextAreaAttribute(0, 0);

        Assert.Equal((3, 10), (defaults.MinLines, defaults.MaxLines));
        Assert.Equal((5, 5), (inverted.MinLines, inverted.MaxLines));
        Assert.Equal((1, 1), (degenerate.MinLines, degenerate.MaxLines));
    }

    [Fact]
    public void ListDrawerSettingsDefaults()
    {
        var settings = new ListDrawerSettingsAttribute();

        Assert.Equal(10, settings.NumberOfItemsPerPage);
        Assert.True(settings.DraggableItems);
        Assert.False(settings.ShowIndexLabels);
        Assert.True(settings.ShowPaging);
        Assert.True(settings.ShowFoldout);
        Assert.False(settings.IsReadOnly);
        Assert.False(settings.HideAddButton);
        Assert.False(settings.HideRemoveButton);
        Assert.True(settings.ShowItemCount);
        Assert.Null(settings.ListElementLabelName);
    }

    [Theory]
    [InlineData("#FF8000", 1f, 128 / 255f, 0f, 1f)]
    [InlineData("FF800040", 1f, 128 / 255f, 0f, 64 / 255f)]
    [InlineData("#XYZ", 1f, 0f, 1f, 1f)]
    [InlineData("#12345", 1f, 0f, 1f, 1f)]
    [InlineData(null, 1f, 0f, 1f, 1f)]
    public void GuiColorParsesHexOrFallsBackToMagenta(string? hex, float r, float g, float b, float a)
    {
        var color = new GuiColorAttribute(hex!);

        Assert.Equal((r, g, b, a), (color.R, color.G, color.B, color.A));
    }

    [Fact]
    public void GuiColorKeepsChannels()
    {
        var color = new GuiColorAttribute(0.1f, 0.2f, 0.3f);

        Assert.Equal((0.1f, 0.2f, 0.3f, 1f), (color.R, color.G, color.B, color.A));
    }

    [Fact]
    public void GuiColorAcceptsNamedAndRgbColors()
    {
        var orange = new GuiColorAttribute("orange");
        var rgba = new GuiColorAttribute("RGBA(0, 1, 0, 0.5)");

        Assert.Equal((1f, 165f / 255f, 0f, 1f), (orange.R, orange.G, orange.B, orange.A));
        Assert.Equal((0f, 1f, 0f, 0.5f), (rgba.R, rgba.G, rgba.B, rgba.A));
    }

    [Theory]
    [InlineData("RGB(0.5, 0.25, 1)", 0.5f, 0.25f, 1f, 1f)]
    [InlineData("rgba(0, 1, 0, 0.5)", 0f, 1f, 0f, 0.5f)]
    [InlineData("RGB(1, 0, 0, 0.5)", 1f, 0f, 1f, 1f)]
    [InlineData("RGBA(1, 0, 0)", 1f, 0f, 1f, 1f)]
    [InlineData("RGB(NaN, 0, 0)", 1f, 0f, 1f, 1f)]
    [InlineData("RGB(x, 0, 0)", 1f, 0f, 1f, 1f)]
    [InlineData("RGB(1, 0, 0", 1f, 0f, 1f, 1f)]
    [InlineData("RGB", 1f, 0f, 1f, 1f)]
    public void GuiColorParsesRgbFunctionsAndRejectsMalformedOnes(string text, float r, float g, float b, float a)
    {
        var color = new GuiColorAttribute(text);

        Assert.Equal((r, g, b, a), (color.R, color.G, color.B, color.A));
        Assert.Null(color.Reference);
    }

    [Fact]
    public void TitleAndRequiredKeepTheirArguments()
    {
        var title = new TitleAttribute("Audio");
        var custom = new TitleAttribute("Audio", "Mixer", bold: false, horizontalLine: false);

        Assert.Equal(("Audio", null, true, true), (title.Title, title.Subtitle, title.Bold, title.HorizontalLine));
        Assert.Equal(("Mixer", false, false), (custom.Subtitle, custom.Bold, custom.HorizontalLine));
        Assert.Null(new RequiredAttribute().Message);
        Assert.Equal("Pick one", new RequiredAttribute("Pick one").Message);
    }

    [Fact]
    public void ProgressBarKeepsItsValueBounds()
    {
        var defaults = new ProgressBarAttribute();
        var custom = new ProgressBarAttribute(-1, 1);

        Assert.Equal((0f, 100f), (defaults.Min, defaults.Max));
        Assert.Equal((-1f, 1f), (custom.Min, custom.Max));
    }

    [Fact]
    public void ConditionalAttributesKeepTheReferencedMemberName()
    {
        Assert.Equal("Visible", new ShowIfAttribute("Visible").MemberName);
        Assert.Equal("Hidden", new HideIfAttribute("Hidden").MemberName);
        Assert.Equal("Enabled", new EnableIfAttribute("Enabled").MemberName);
        Assert.Equal("Disabled", new DisableIfAttribute("Disabled").MemberName);
    }

    [Fact]
    public void InfoBoxKeepsMessageAndSeverity()
    {
        var info = new InfoBoxAttribute("Helpful note");
        var error = new InfoBoxAttribute("Invalid value", InfoBoxType.Error);

        Assert.Equal(("Helpful note", InfoBoxType.Info), (info.Message, info.Type));
        Assert.Equal(("Invalid value", InfoBoxType.Error), (error.Message, error.Type));
    }

    [Fact]
    public void PropertySpaceKeepsAndValidatesPixelDistances()
    {
        var defaults = new PropertySpaceAttribute();
        var custom = new PropertySpaceAttribute(8, 12);

        Assert.Equal((8f, 0f), (defaults.SpaceBefore, defaults.SpaceAfter));
        Assert.Equal((8f, 12f), (custom.SpaceBefore, custom.SpaceAfter));
        Assert.Equal(-1, new PropertySpaceAttribute(-1).SpaceBefore);
        Assert.Throws<ArgumentOutOfRangeException>(static () => new PropertySpaceAttribute(float.NaN));
    }

    [Fact]
    public void PresentationAttributesKeepValidatedValues()
    {
        Assert.Equal(8f, new IndentAttribute(8f).Amount);
        Assert.Equal((1f, 10f), (new MinMaxSliderAttribute(1f, 10f).Min,
            new MinMaxSliderAttribute(1f, 10f).Max));
        Assert.Equal("Hint", new DecoratorAttribute("Hint").Text);
        Assert.Throws<ArgumentOutOfRangeException>(static () => new IndentAttribute(float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(static () => new MinMaxSliderAttribute(2f, 2f));
    }
}
