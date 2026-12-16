using Autoformers;
using Guinevere.Tests.Mocks;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class TabGroupAttributeTests
{
    [Fact]
    public void TabSetsHoldTheirPagesAndStayIndependent()
    {
        var sets = FormBuilder.Build(new TabSettings()).Sections[0].Layout.Select(static item => item.Group!).ToArray();

        Assert.All(sets, static set => Assert.Equal(FormGroupKind.Tab, set.Kind));
        Assert.Equal(["_DefaultTabGroup", "Other"], sets.Select(static set => set.Name));
        Assert.Equal(["General", "Audio"], sets[0].Items.Select(static item => item.Group!.Name));
        Assert.Equal(["General", "Audio"], sets[1].Items.Select(static item => item.Group!.Name));
        Assert.All(sets[0].Items, static item => Assert.Equal(FormGroupKind.TabPage, item.Group!.Kind));
    }

    [Fact]
    public void ConstructorsMapToOdinParameters()
    {
        var single = new TabGroupAttribute("Tab", true, 3f);
        var named = new TabGroupAttribute("Set", "Tab", true, 2f);
        var iconic = new TabGroupAttribute("Set", "Tab", "*", order: 1f);
        var slashed = new TabGroupAttribute("Set/Tab");

        Assert.Equal(("_DefaultTabGroup", "Tab", true, 3f), (single.Group, single.TabName, single.UseFixedHeight, single.Order));
        Assert.Equal(("Set", "Tab", true, 2f), (named.Group, named.TabName, named.UseFixedHeight, named.Order));
        Assert.Equal(("*", 1f), (iconic.Icon, iconic.Order));
        Assert.Equal(("Set", "Tab"), (slashed.Group, slashed.TabName));
    }

    [Fact]
    public void GroupArgumentSlashesNestTheTabSetInsideParentGroups()
    {
        var layout = FormBuilder.Build(new NestedTabs()).Sections[0].Layout;
        var title = Assert.Single(layout).Group!;
        var split = Assert.Single(title.Items).Group!;
        var set = Assert.Single(split.Items).Group!;

        Assert.Equal((FormGroupKind.Title, "Tabs"), (title.Kind, title.Name));
        Assert.Equal((FormGroupKind.Horizontal, "Split"), (split.Kind, split.Name));
        Assert.Equal((FormGroupKind.Tab, "Parameters"), (set.Kind, set.Name));
        Assert.Equal(["A", "B"], set.Items.Select(static item => item.Group!.Name));
    }

    [Fact]
    public void StackedTabAttributesPutAMemberOnEveryTabAndNestInsideAContainingTab()
    {
        var layout = FormBuilder.Build(new StackedTabs()).Sections[0].Layout;
        var set = layout.Single(static item => item.Group!.Name == "Main").Group!;
        var inner = set.Items.Single(static item => item.Group!.Name == "Outer").Group!;
        var sub = Assert.Single(inner.Items).Group!;

        Assert.Equal(["One", "Two"], layout.Single(static item => item.Group!.Name == "Shared").Group!.Items
            .Select(static item => item.Group!.Name));
        Assert.All(layout.Single(static item => item.Group!.Name == "Shared").Group!.Items, static page =>
            Assert.Equal("Both", Assert.Single(page.Group!.Items).Field!.Name));
        Assert.Equal((FormGroupKind.Tab, "Sub"), (sub.Kind, sub.Name));
        Assert.Equal("Deep", Assert.Single(Assert.Single(sub.Items).Group!.Items).Field!.Name);
    }

    [Fact]
    public void SettingsMergeAcrossMembersOfOneTabSet()
    {
        var set = Assert.Single(FormBuilder.Build(new TabOptions()).Sections[0].Layout).Group!;

        Assert.True(set.Style.FixedHeight);
        Assert.True(set.Style.Paddingless);
        Assert.Equal(TabLayouting.Shrink, set.Style.TabLayout);
        Assert.Equal("*", set.Items[0].Group!.Style.TabIcon);
        Assert.Equal("red", set.Items[0].Group!.Style.TabColor);
    }

    [Fact]
    public void TabStripSwitchesPagesAndKeepsTheSelectionPerSet()
    {
        using var harness = new FrameHarness(800, 800);
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(new TabSettings()), "t", context);

        harness.Frame(Draw);
        Assert.NotNull(Find(harness.Gui, "t/s0/group0/group0/f0"));
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "t/s0/group0/head0/Audio")!));
        harness.Frame(Draw);

        Assert.NotNull(Find(harness.Gui, "t/s0/group0/group1/f0"));
        Assert.Null(Find(harness.Gui, "t/s0/group0/group0/f0"));
        Assert.NotNull(Find(harness.Gui, "t/s0/group2/group2/f0"));
    }

    [Fact]
    public void SinglePageGroupCanDropItsStrip()
    {
        using var harness = new FrameHarness(800, 800);
        static void Draw(Gui gui) => gui.Form(FormBuilder.Build(new OnePage()), "one", new FormRenderContext());

        harness.Frame(Draw);

        Assert.NotNull(Find(harness.Gui, "one/s0/group0/body"));
        Assert.Null(Find(harness.Gui, "one/s0/group0/head0"));
    }

    [Fact]
    public void InvalidTextColorIsReportedAndDrawsTheTabWithTheDefaultColor()
    {
        using var harness = new FrameHarness(800, 800);
        var failures = new List<FormFailure>();
        var target = new BadColor();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(target, new FormOptions { FailureReporter = failures.Add }), "c",
            new FormRenderContext());

        harness.Frame(Draw);

        Assert.NotEmpty(failures);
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
    sealed class TabSettings
    {
        [TabGroup("General")] public int General { get; set; }
        [TabGroup("Audio")] public int Audio { get; set; }
        [TabGroup("Other", "General")] public int OtherGeneral { get; set; }
        [TabGroup("Other/Audio")] public int OtherAudio { get; set; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class NestedTabs
    {
        [TitleGroup("Tabs")]
        [HorizontalGroup("Tabs/Split")]
        [TabGroup("Tabs/Split/Parameters", "A")]
        public int NameA { get; set; }

        [TabGroup("Tabs/Split/Parameters", "B")] public int ValueA { get; set; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class StackedTabs
    {
        [TabGroup("Shared", "One")]
        [TabGroup("Shared", "Two")]
        public int Both { get; set; }

        [TabGroup("Main", "Outer")]
        [TabGroup("Main/Outer/Sub", "Inner")]
        public int Deep { get; set; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class TabOptions
    {
        [TabGroup("Set", "A", "*", TextColor = "red", UseFixedHeight = true)] public int First { get; set; }
        [TabGroup("Set", "B", Paddingless = true, TabLayouting = TabLayouting.Shrink)] public int Second { get; set; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class OnePage
    {
        [TabGroup("Only", "Page", HideTabGroupIfTabGroupOnlyHasOneTab = true)] public int Value { get; set; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class BadColor
    {
        [TabGroup("Set", "A", TextColor = "not-a-color")] public int Value { get; set; }
    }
}
