using Autoformers;
using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Autoformers;

public partial class FormGroupsTests
{
    [Fact]
    public void FormModelDescribesNestedGroupOrderingAndMembership()
    {
        var layout = FormBuilder.Build(new NestedLayout()).Sections[0].Layout;
        var outer = Assert.Single(layout).Group!;
        var inner = Assert.Single(outer.Items).Group!;

        Assert.Equal(FormGroupKind.Box, outer.Kind);
        Assert.Equal("Settings", outer.Name);
        Assert.Equal(FormGroupKind.Foldout, inner.Kind);
        Assert.Equal("Advanced", inner.Name);
        Assert.Equal(nameof(NestedLayout.Value), Assert.Single(inner.Items).Field!.Name);
    }

    [Fact]
    public void LayoutDescribesAllAddedGroupKindsInMemberOrder()
    {
        var layout = FormBuilder.Build(new VarietySettings()).Sections[0].Layout;
        var kinds = layout.Where(static item => item.Group is not null)
            .Select(static item => item.Group!.Kind).ToArray();

        Assert.Equal([FormGroupKind.Tab, FormGroupKind.Horizontal, FormGroupKind.Vertical, FormGroupKind.Column,
            FormGroupKind.Title, FormGroupKind.Toggle, FormGroupKind.Button], kinds);
    }

    [Fact]
    public void GroupPathsJoinDeclaredAncestorsForFieldsAndActions()
    {
        var layout = FormBuilder.Build(new PathGroups()).Sections[0].Layout;
        var outer = Assert.Single(layout).Group!;
        var left = Assert.Single(outer.Items, static item => item.Group?.Name == "Left").Group!;
        var box = Assert.Single(left.Items).Group!;
        var right = Assert.Single(outer.Items, static item => item.Group?.Name == "Right").Group!;

        Assert.Equal((FormGroupKind.Horizontal, "Split"), (outer.Kind, outer.Name));
        Assert.Equal((FormGroupKind.Vertical, "Left"), (left.Kind, left.Name));
        Assert.Equal("Field", Assert.Single(box.Items).Field!.Name);
        Assert.Equal((FormGroupKind.Vertical, "Right"), (right.Kind, right.Name));
        var actionGroup = Assert.Single(right.Items).Group!;
        Assert.Equal((FormGroupKind.Button, "Actions"), (actionGroup.Kind, actionGroup.Name));
        Assert.Equal("Run", Assert.Single(actionGroup.Items).Button!.Identity);
    }

    [Fact]
    public void GroupWithOnlyAnActionIsVisible()
    {
        using var harness = new FrameHarness(800, 600);
        var settings = new ActionOnlySettings();
        var context = new FormRenderContext();
        harness.Frame(gui => gui.Form(FormBuilder.Build(settings), "actions", context));

        Assert.NotNull(Find(harness.Gui, "actions/s0/group0/bRun"));
    }

    [Fact]
    public void UnnamedButtonGroupsShareTheDefaultGroup()
    {
        var group = Assert.Single(FormBuilder.Build(new DefaultButtonGroups()).Sections[0].Layout).Group!;

        Assert.Equal(FormGroupKind.Button, group.Kind);
        Assert.Equal(2, group.Items.Count);
    }

    [Fact]
    public void ButtonNamedOnlyByGroupNameJoinsAButtonGroup()
    {
        var button = new Button("Run", static () => { }) { GroupName = "Actions" };

        var group = Assert.Single(FormLayout.Build([], [button])).Group!;

        Assert.Equal(FormGroupKind.Button, group.Kind);
        Assert.Equal("Actions", group.Name);
        Assert.Same(button, Assert.Single(group.Items).Button);
    }

    [Fact]
    public void UngroupedButtonStaysAtTheLayoutRoot()
    {
        var button = new Button("Run", static () => { });

        Assert.Same(button, Assert.Single(FormLayout.Build([], [button])).Button);
    }

    [Fact]
    public void AgreedGroupTitleShowsSharedTextAndDashesDisagreeingSources()
    {
        Assert.Equal("Shared", FormGroups.AgreedGroupTitle(["Shared", "Shared"], "$Fallback"));
        Assert.Equal("—", FormGroups.AgreedGroupTitle(["First", "Second"], "$Fallback"));
        Assert.Equal("—", FormGroups.AgreedGroupTitle([null, "Shared"], "$Fallback"));
    }

    [Fact]
    public void AgreedGroupTitleFallsBackWhenNoSourceHasText()
    {
        Assert.Equal("$Fallback", FormGroups.AgreedGroupTitle([null, null], "$Fallback"));
        Assert.Equal("$Fallback", FormGroups.AgreedGroupTitle([" ", " "], "$Fallback"));
        Assert.Equal("$Fallback", FormGroups.AgreedGroupTitle([], "$Fallback"));
        Assert.Equal("Only", FormGroups.AgreedGroupTitle(["Only"], "$Fallback"));
    }

    [Fact]
    public void DisplayFieldsWithoutMetadataRemainAtTheLayoutRoot()
    {
        var target = new object();
        var field = FormField.Display("Computed", target, static () => 1);

        var item = Assert.Single(FormLayout.Build([field]));

        Assert.Same(field, item.Field);
        Assert.Null(item.Group);
    }

    [Fact]
    public void UnnamedBoxAndHorizontalMembersEachShareOneGroup()
    {
        var layout = FormBuilder.Build(new UnnamedGroups()).Sections[0].Layout;
        var box = Assert.Single(layout, static item => item.Group?.Kind == FormGroupKind.Box).Group!;
        var row = Assert.Single(layout, static item => item.Group?.Kind == FormGroupKind.Horizontal).Group!;

        Assert.Equal(["A", "B"], box.Items.Select(static item => item.Field!.Name));
        Assert.Equal(["C", "D"], row.Items.Select(static item => item.Field!.Name));
    }

    [Fact]
    public void UnnamedBoxButtonsShareOneGroup()
    {
        var group = Assert.Single(FormBuilder.Build(new UnnamedBoxButtons()).Sections[0].Layout).Group!;

        Assert.Equal(FormGroupKind.Box, group.Kind);
        Assert.Equal(2, group.Items.Count);
    }

    [Fact]
    public void NamedGroupArgumentsSetTheirPresentation()
    {
        var layout = FormBuilder.Build(new NamedGroupArguments()).Sections[0].Layout;
        var box = Assert.Single(layout, static item => item.Group?.Kind == FormGroupKind.Box).Group!;
        var row = Assert.Single(layout, static item => item.Group?.Kind == FormGroupKind.Horizontal).Group!;
        var cell = Assert.Single(row.Items).Cell;

        Assert.False(box.Style.ShowLabel);
        Assert.True(box.Style.CenterLabel);
        Assert.Equal("Shown", box.Style.Title);
        Assert.Equal("Heading", row.Style.Title);
        Assert.Equal(6f, row.Style.Gap);
        Assert.Equal(10f, cell.MarginLeft);
        Assert.Equal(0.5f, cell.Width);
    }
}
