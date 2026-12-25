extern alias Vulkan;
extern alias Raylib;

namespace Guinevere.Tests.Integrations;

/// <summary>Checks GLFW text input conversion for complete Unicode scalars.</summary>
public sealed class GlfwTextInputTests
{
    /// <summary>Preserves BMP and supplementary Unicode text.</summary>
    [Theory]
    [InlineData(0x00E9u, "é")]
    [InlineData(0x1F642u, "🙂")]
    [InlineData(0x10348u, "𐍈")]
    public void TryGetTextPreservesUnicodeScalars(uint codepoint, string expected)
    {
        Assert.True(Vulkan::Guinevere.GuiWindow.TryGetText(codepoint, out var text));
        Assert.Equal(expected, text);
        Assert.True(Guinevere.GuiWindow.TryGetText(codepoint, out text));
        Assert.Equal(expected, text);
        Assert.True(Raylib::Guinevere.GuiWindow.TryGetText(codepoint, out text));
        Assert.Equal(expected, text);
    }

    /// <summary>OpenTK exposes supplementary characters through its text input string.</summary>
    [Fact]
    public void OpenTkTextInputPreservesSupplementaryUnicode()
    {
        var textInput = new OpenTK.Windowing.Common.TextInputEventArgs(0x1F642);

        Assert.Equal("🙂", textInput.AsString);
    }

    /// <summary>Rejects values that are not Unicode scalar values.</summary>
    [Theory]
    [InlineData(0xD800u)]
    [InlineData(0x110000u)]
    public void TryGetTextRejectsInvalidScalars(uint codepoint)
    {
        Assert.False(Vulkan::Guinevere.GuiWindow.TryGetText(codepoint, out var text));
        Assert.Equal(string.Empty, text);
        Assert.False(Guinevere.GuiWindow.TryGetText(codepoint, out text));
        Assert.Equal(string.Empty, text);
        Assert.False(Raylib::Guinevere.GuiWindow.TryGetText(codepoint, out text));
        Assert.Equal(string.Empty, text);
    }
}
