using Autoformers;
using Guinevere.Tests.Mocks;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class GroupSettingsTests
{
    [Fact]
    public void FoldoutConstructorsMapOdinParametersAndRememberAnExplicitExpandedValue()
    {
        var plain = new FoldoutGroupAttribute("A", 2f);
        var closed = new FoldoutGroupAttribute("A", false, 3f);
        var named = new FoldoutGroupAttribute("A") { Expanded = false };

        Assert.Equal((true, false, 2f), (plain.Expanded, plain.HasDefinedExpanded, plain.Order));
        Assert.Equal((false, true, 3f), (closed.Expanded, closed.HasDefinedExpanded, closed.Order));
        Assert.True(named.HasDefinedExpanded);
    }

    [Fact]
    public void FoldoutExpandedDefinedOnAnyMemberWins()
    {
        var group = Assert.Single(FormBuilder.Build(new MergedFoldout()).Sections[0].Layout).Group!;

        Assert.False(group.Expanded);
    }

    [Fact]
    public void ButtonAndToggleConstructorsMapOdinParameters()
    {
        var buttons = new ButtonGroupAttribute(order: 4f);
        var toggle = new ToggleGroupAttribute("On", 5f, "Title");
        var legacy = new ToggleGroupAttribute("On", "Legacy");

        Assert.Equal(("_DefaultGroup", 4f, 0, true), (buttons.Name, buttons.Order, buttons.ButtonHeight, buttons.Stretch));
        Assert.Equal((5f, "Title", true), (toggle.Order, toggle.ToggleGroupTitle, toggle.CollapseOthersOnExpand));
        Assert.Equal("Legacy", legacy.Title);
    }

    [Fact]
    public void ButtonGroupSettingsReachTheGroupStyle()
    {
        var group = Assert.Single(FormBuilder.Build(new StyledButtons()).Sections[0].Layout).Group!;

        Assert.Equal((40, 1f, false, IconAlignment.RightEdge),
            (group.Style.ButtonHeight, group.Style.ButtonAlignment, group.Style.Stretch, group.Style.IconAlignment));
    }

    [Fact]
    public void ButtonHeightAndStretchSizeTheButtons()
    {
        using var harness = new FrameHarness(800, 600);
        static void Draw(Gui gui) => gui.Form(FormBuilder.Build(new StyledButtons()), "b", new FormRenderContext());

        harness.Frame(Draw);

        var button = Find(harness.Gui, "b/s0/group0/bRun")!;
        Assert.InRange(button.Rect.H, 39.5f, 40.5f);
        Assert.True(button.Rect.W < 400f);
        Assert.InRange(button.Rect.X + button.Rect.W, 700f, 800.5f);
    }

    [Fact]
    public void StretchedButtonsFillTheRow()
    {
        using var harness = new FrameHarness(800, 600);
        static void Draw(Gui gui) => gui.Form(FormBuilder.Build(new DefaultButtons()), "b", new FormRenderContext());

        harness.Frame(Draw);

        Assert.True(Find(harness.Gui, "b/s0/group0/bRun")!.Rect.W > 300f);
    }

    [Fact]
    public void ToggleGroupFoldsFromItsHeaderAndExpandingCollapsesTheSiblings()
    {
        using var harness = new FrameHarness(800, 800);
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(new TwoToggles()), "t", context);

        harness.Frame(Draw);
        Assert.NotNull(Find(harness.Gui, "t/s0/group2/body"));
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "t/s0/group2/head/arrow")!));
        harness.Frame(Draw);
        Assert.Null(Find(harness.Gui, "t/s0/group2/body"));
        Assert.NotNull(Find(harness.Gui, "t/s0/group3/body"));
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "t/s0/group2/head/arrow")!));
        harness.Frame(Draw);

        Assert.NotNull(Find(harness.Gui, "t/s0/group2/body"));
        Assert.Null(Find(harness.Gui, "t/s0/group3/body"));
    }

    [Fact]
    public void FixedHeightTabsReserveTheTallestPageSeen()
    {
        using var harness = new FrameHarness(800, 800);
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(new FixedTabs()), "f", context);

        harness.Frame(Draw);
        var short_ = Find(harness.Gui, "f/s0/group0/body")!.Rect.H;
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "f/s0/group0/head0/Tall")!));
        harness.Frame(Draw);
        var tall = Find(harness.Gui, "f/s0/group0/body")!.Rect.H;
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "f/s0/group0/head0/Short")!));
        harness.Frame(Draw);

        Assert.True(tall > short_);
        Assert.InRange(Find(harness.Gui, "f/s0/group0/body")!.Rect.H, tall - 0.5f, tall + 0.5f);
    }

    static LayoutNode? Find(Gui gui, string id) => Walk(gui.RootNode!).FirstOrDefault(node => node.Id == id);

    static IEnumerable<LayoutNode> Walk(LayoutNode node)
    {
        yield return node;
        foreach (var child in node.Children.SelectMany(Walk))
        {
            yield return child;
        }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class MergedFoldout
    {
        [FoldoutGroup("G")] public int A { get; set; }
        [FoldoutGroup("G", false)] public int B { get; set; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class StyledButtons
    {
        [ButtonGroup("Row", ButtonHeight = 40, ButtonAlignment = 1f, Stretch = false,
            IconAlignment = IconAlignment.RightEdge)]
        [Button(Icon = "*")]
        public void Run() { }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class DefaultButtons
    {
        [ButtonGroup] public void Run() { }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class TwoToggles
    {
        public bool OnA { get; set; } = true;
        public bool OnB { get; set; } = true;
        [ToggleGroup(nameof(OnA))] public int A { get; set; }
        [ToggleGroup(nameof(OnB))] public int B { get; set; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class FixedTabs
    {
        [TabGroup("T", "Short", UseFixedHeight = true)] public int One { get; set; }
        [TabGroup("T", "Tall")] public int Two { get; set; }
        [TabGroup("T", "Tall")] public int Three { get; set; }
        [TabGroup("T", "Tall")] public int Four { get; set; }
    }
}
