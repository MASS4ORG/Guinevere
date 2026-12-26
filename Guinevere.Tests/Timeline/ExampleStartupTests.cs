using Example05;
using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks the example's first-frame initialization and repeated preview evaluation.</summary>
public sealed class ExampleStartupTests
{
    /// <summary>The native example draw path initializes curve sources before evaluating its first frame.</summary>
    [Fact]
    public void ExampleInitializesItsFirstAndFollowingFrames()
    {
        using var harness = new FrameHarness(1200, 800);
        harness.Frame(Program.UpdateFrame);
        harness.Frame(Program.UpdateFrame);
        harness.Frame(Program.UpdateFrame);
    }

    /// <summary>The complete workspace builds and renders its header, split panes and timeline controls.</summary>
    [Fact]
    public void ExampleDrawsCompleteWorkspaceAcrossBothPasses()
    {
        using var harness = new FrameHarness(1280, 900);
        harness.Frame(Program.Draw);
        harness.Frame(Program.Draw);
        harness.Frame(Program.Draw);
        Assert.NotEmpty(harness.Gui.RootNode!.Children);
    }

    /// <summary>Switching palettes replaces the old theme and changes the rendered timeline colors.</summary>
    [Fact]
    public void DemoThemesReplaceTheTimelinePalette()
    {
        using var harness = new FrameHarness();
        DemoThemes.Apply(harness.Gui, 0);
        var graphite = harness.Gui.ResolveStyle("timeline-canvas").GetColor("background-color");
        DemoThemes.Apply(harness.Gui, 1);
        Assert.Equal(Color.ParseHex("#fffaf0"), harness.Gui.ResolveStyle("timeline-canvas").GetColor("background-color"));
        DemoThemes.Apply(harness.Gui, 2);
        Assert.Equal(Color.Black, harness.Gui.ResolveStyle("timeline-canvas").GetColor("background-color"));
        DemoThemes.Apply(harness.Gui, 0);
        Assert.Equal(graphite, harness.Gui.ResolveStyle("timeline-canvas").GetColor("background-color"));
    }
}
