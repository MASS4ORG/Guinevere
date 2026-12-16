using Autoformers;
using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Autoformers;

public partial class FormGroupsTests
{
    [Fact]
    public void NestedGroupRendersAndRetainsFoldStateAcrossFrames()
    {
        using var harness = new FrameHarness(800, 1200);
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(new NestedLayout()), "nested", context);

        harness.Frame(Draw);
        var innerId = "nested/s0/group0/group0";
        Assert.NotNull(Find(harness.Gui, $"{innerId}/head/label"));
        Assert.NotNull(Find(harness.Gui, $"{innerId}/f0"));

        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, $"{innerId}/head/label")!));
        harness.Frame(Draw);
        Assert.Contains(innerId, context.Collapsed);
        Assert.Null(Find(harness.Gui, $"{innerId}/body"));
    }

    [Fact]
    public void AttributeGroupsCollectMembersAndKeepTwoPassLayoutsStable()
    {
        using var harness = new FrameHarness(800, 1200);
        var target = new GroupedSettings();
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(target), "settings", context);

        harness.Frame(Draw);
        var firstPassShape = Walk(harness.Gui.RootNode!)
            .Select(static node => (node.Id, node.Rect.W, node.Rect.H)).ToArray();
        harness.Frame(Draw);
        var secondPassShape = Walk(harness.Gui.RootNode!)
            .Select(static node => (node.Id, node.Rect.W, node.Rect.H)).ToArray();

        Assert.Equal(firstPassShape, secondPassShape);
        Assert.NotNull(Find(harness.Gui, "settings/s0/group0/head"));
        Assert.NotNull(Find(harness.Gui, "settings/s0/group0/body"));
        Assert.NotNull(Find(harness.Gui, "settings/s0/group0/f0"));
        Assert.NotNull(Find(harness.Gui, "settings/s0/group0/f1"));
        Assert.NotNull(Find(harness.Gui, "settings/s0/group3/group"));
        Assert.NotNull(Find(harness.Gui, "settings/s0/group3/head"));
        Assert.NotNull(Find(harness.Gui, "settings/s0/group3/body"));
    }

    [Fact]
    public void AttributeFoldoutCollapsesAllMembersAsOneGroup()
    {
        using var harness = new FrameHarness(800, 1200);
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(new GroupedSettings()), "settings", context);

        harness.Frame(Draw);
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "settings/s0/group0/head/label")!));

        Assert.Contains("settings/s0/group0", context.Collapsed);
        Assert.NotNull(Find(harness.Gui, "settings/s0/group0/head"));
        Assert.Null(Find(harness.Gui, "settings/s0/group0/body"));
    }

    [Fact]
    public void TabSelectionShowsOnlyTheSelectedPageAndPersistsAcrossFrames()
    {
        using var harness = new FrameHarness(800, 1200);
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(new TabSettings()), "tabs", context);

        harness.Frame(Draw);
        Assert.NotNull(Find(harness.Gui, "tabs/s0/group0/body"));
        Assert.NotNull(Find(harness.Gui, "tabs/s0/group0/group0/f0"));
        Assert.Null(Find(harness.Gui, "tabs/s0/group0/group1/f0"));
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "tabs/s0/group0/head0/Audio")!));
        harness.Frame(Draw);
        Assert.Null(Find(harness.Gui, "tabs/s0/group0/group0/f0"));
        Assert.NotNull(Find(harness.Gui, "tabs/s0/group0/group1/f0"));
    }

    [Fact]
    public void FoldoutCanStartCollapsedAndUsesItsDynamicOwnerTitle()
    {
        using var harness = new FrameHarness(800, 1200);
        var target = new DynamicGroupSettings();
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(target), "dynamic", context);

        harness.Frame(Draw);
        Assert.Contains("dynamic/s0/group1", context.Collapsed);
        Assert.NotNull(Find(harness.Gui, "dynamic/s0/group1/head/label"));
        Assert.Null(Find(harness.Gui, "dynamic/s0/group1/body"));

        target.GroupTitle = "Updated title";
        harness.Frame(Draw);
        Assert.NotNull(Find(harness.Gui, "dynamic/s0/group1/head/label"));
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "dynamic/s0/group1/head/label")!));
        Assert.DoesNotContain("dynamic/s0/group1", context.Collapsed);
        harness.Frame(Draw);
        Assert.NotNull(Find(harness.Gui, "dynamic/s0/group1/body"));
    }

    [Fact]
    public void MissingDynamicGroupTitleReportsReadFailureAndUsesFallback()
    {
        using var harness = new FrameHarness(800, 600);
        var failures = new List<FormFailure>();
        var target = new MissingDynamicTitleSettings();
        var options = new FormOptions { FailureReporter = failures.Add };
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(target, options), "missing-title", context);

        harness.Frame(Draw);

        Assert.NotNull(Find(harness.Gui, "missing-title/s0/group0/head/label"));
        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Read, failure.Kind);
        Assert.Equal("Absent", failure.Member);
        Assert.IsType<MissingMemberException>(failure.Exception);
    }

    [Fact]
    public void HiddenGroupHasNoHeadingAndKeepsItsFoldState()
    {
        using var harness = new FrameHarness(800, 1200);
        var target = new ConditionalGroup();
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(target), "settings", context);

        harness.Frame(Draw);
        Assert.Null(Find(harness.Gui, "settings/s0/group1/head"));
        target.ShowOptions = true;
        harness.Frame(Draw);
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "settings/s0/group1/head/label")!));
        target.ShowOptions = false;
        harness.Frame(Draw);
        target.ShowOptions = true;
        harness.Frame(Draw);
        Assert.Contains("settings/s0/group1", context.Collapsed);
        Assert.Null(Find(harness.Gui, "settings/s0/group1/body"));
    }

    [Fact]
    public void FoldoutTakesPrecedenceRegardlessOfFieldOrder()
    {
        using var harness = new FrameHarness(800, 1200);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new MixedGroups()), "settings", new FormRenderContext()));

        Assert.NotNull(Find(harness.Gui, "settings/s0/group0/f0"));
        Assert.Null(Find(harness.Gui, "settings/s0/group0/f1"));
        Assert.NotNull(Find(harness.Gui, "settings/s0/group0/group1/head/label"));
        Assert.NotNull(Find(harness.Gui, "settings/s0/group0/group1/f0"));
    }
}
