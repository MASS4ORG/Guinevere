using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>Callers that pass no <see cref="FormRenderContext"/> keep fold state per GUI.</summary>
public sealed class FormRendererFallbackTests
{
    sealed class FoldSettings
    {
        [FoldoutGroup("Audio")] public float Volume { get; set; } = 0.5f;
    }

    [Fact]
    public void FallbackFoldStateBelongsToOneGui()
    {
        using var first = new FrameHarness(400, 600);
        using var second = new FrameHarness(400, 600);
        var firstModel = FormBuilder.Build(new FoldSettings());
        var secondModel = FormBuilder.Build(new FoldSettings());
        void DrawFirst(Gui gui) => gui.Form(firstModel, "fold");
        void DrawSecond(Gui gui) => gui.Form(secondModel, "fold");

        first.Frame(DrawFirst);
        Assert.NotNull(Find(first.Gui, "fold/s0/group0/body"));
        first.Click(DrawFirst, FrameHarness.Center(Find(first.Gui, "fold/s0/group0/head/label")!));
        first.Frame(DrawFirst);
        Assert.Null(Find(first.Gui, "fold/s0/group0/body"));

        second.Frame(DrawSecond);
        Assert.NotNull(Find(second.Gui, "fold/s0/group0/body"));
    }

    static LayoutNode? Find(Gui gui, string id) => Walk(gui.RootNode!).FirstOrDefault(node => node.Id == id);

    static IEnumerable<LayoutNode> Walk(LayoutNode node) => node.Children.SelectMany(Walk).Prepend(node);
}
