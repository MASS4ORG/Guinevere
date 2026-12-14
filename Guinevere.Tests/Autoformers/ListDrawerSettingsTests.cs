using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class ListDrawerSettingsTests
{
    [Fact]
    public void FoldoutAndItemCountSettingsControlTheRenderedHeading()
    {
        using var harness = new FrameHarness(600, 400);
        var target = new Settings();
        var field = Field(target, nameof(Settings.AlwaysOpen));
        void Draw(Gui gui) => gui.FormField(field, "items");

        harness.Frame(Draw);

        Assert.Null(Find(harness.Gui, "items/head/arrow"));
        Assert.Null(Find(harness.Gui, "items/count"));
        Assert.NotNull(Find(harness.Gui, "items/entry0"));
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "items/head/label")!));
        Assert.NotNull(Find(harness.Gui, "items/entry0"));
    }

    [Fact]
    public void HideAddButtonLeavesRemoveControlAvailable()
    {
        using var harness = new FrameHarness(600, 400);
        var target = new Settings();
        var field = Field(target, nameof(Settings.NoAdd));
        void Draw(Gui gui) => gui.FormField(field, "items");

        harness.Frame(Draw);

        Assert.Null(Find(harness.Gui, "items/add"));
        Assert.NotNull(Find(harness.Gui, "items/entry0/remove"));
    }

    [Fact]
    public void HideRemoveButtonLeavesAddControlAvailable()
    {
        using var harness = new FrameHarness(600, 400);
        var target = new Settings();
        var field = Field(target, nameof(Settings.NoRemove));
        void Draw(Gui gui) => gui.FormField(field, "items");

        harness.Frame(Draw);

        Assert.NotNull(Find(harness.Gui, "items/add"));
        Assert.Null(Find(harness.Gui, "items/entry0/remove"));
    }

    [Fact]
    public void ReadOnlySettingDisablesCollectionAndEntryWrites()
    {
        using var harness = new FrameHarness(600, 400);
        var target = new Settings();
        var field = Field(target, nameof(Settings.NoResize));
        var drawer = new LabelProbe();
        var drawers = new FormDrawers();
        using var registration = drawers.Add(static candidate => candidate.CollectionMember is not null, drawer);
        var context = new FormRenderContext { Drawers = drawers };
        void Draw(Gui gui) => gui.FormField(field, "items", context);

        harness.Frame(Draw);

        Assert.Null(Find(harness.Gui, "items/add"));
        Assert.Null(Find(harness.Gui, "items/entry0/remove"));
        Assert.True(target.NoResize is { Count: 1 });
        Assert.Contains(true, drawer.ReadOnlyStates);
    }

    [Fact]
    public void ElementLabelsUseMemberLookupAndReportInvalidMembers()
    {
        using var harness = new FrameHarness(600, 400);
        var target = new Settings();
        var failures = new List<FormFailure>();
        var field = Field(target, nameof(Settings.NamedItems), new FormOptions { FailureReporter = failures.Add });
        var drawer = new LabelProbe();
        var drawers = new FormDrawers();
        using var registration = drawers.Add(typeof(Item), drawer);
        var context = new FormRenderContext { Drawers = drawers };
        void Draw(Gui gui) => gui.FormField(field, "items", context);

        harness.Frame(Draw);

        Assert.Contains("first item", drawer.Labels);
        Assert.Contains("second item", drawer.Labels);
        Assert.DoesNotContain("[0]", drawer.Labels);

        var invalid = Field(target, nameof(Settings.InvalidLabels), new FormOptions { FailureReporter = failures.Add });
        harness.Frame(gui => gui.FormField(invalid, "invalid", new FormRenderContext()));
        Assert.Contains(failures, failure => failure.Kind == FormFailureKind.Read
            && failure.Member == "MissingLabel" && failure.Exception is MissingMemberException);
    }

    [Fact]
    public void CustomDrawerReceivesListElements()
    {
        using var harness = new FrameHarness(600, 400);
        var target = new Settings();
        var field = Field(target, nameof(Settings.NamedItems));
        var drawer = new LabelProbe();
        var drawers = new FormDrawers();
        using var registration = drawers.Add(typeof(Item), drawer);
        var context = new FormRenderContext { Drawers = drawers };

        harness.Frame(gui => gui.FormField(field, "items", context));

        Assert.Contains("items/entry0", drawer.Ids);
        Assert.Contains("items/entry1", drawer.Ids);
    }

    static FormField Field(object target, string member, FormOptions? options = null) =>
        FormField.ForMember(target.GetType().GetMember(member)[0], target, options);

    static LayoutNode? Find(Gui gui, string id) => Walk(gui.RootNode!).FirstOrDefault(node => node.Id == id);

    static IEnumerable<LayoutNode> Walk(LayoutNode node) => node.Children.SelectMany(Walk).Prepend(node);

    sealed class LabelProbe : IPropertyDrawer
    {
        public List<string> Labels { get; } = [];
        public List<string> Ids { get; } = [];
        public List<bool> ReadOnlyStates { get; } = [];

        public void Draw(Gui gui, FormField field, string id, FormRenderContext context)
        {
            Labels.Add(field.Label);
            Ids.Add(id);
            ReadOnlyStates.Add(field.IsReadOnly);
            using (gui.Node(-1, 20, $"{id}/custom").ExpandWidth().Enter())
            {
                gui.DrawText(field.Label, 12, Color.White, centerInRect: false);
            }
        }

        public bool DrawValue(Gui gui, FormField field, string id, FormRenderContext context) => false;
    }

    sealed class Settings
    {
        [ListDrawerSettings(ShowFoldout = false, ShowItemCount = false)]
        public List<string> AlwaysOpen { get; set; } = ["visible"];

        [ListDrawerSettings(IsReadOnly = true)]
        public List<string> NoResize { get; set; } = ["locked"];

        [ListDrawerSettings(HideAddButton = true)]
        public List<string> NoAdd { get; set; } = ["one"];

        [ListDrawerSettings(HideRemoveButton = true)]
        public List<string> NoRemove { get; set; } = ["one"];

        [ListDrawerSettings(ListElementLabelName = nameof(Item.Title))]
        public List<Item> NamedItems { get; set; } = [new() { Title = "first item" }, new() { Title = "second item" }];

        [ListDrawerSettings(ListElementLabelName = "MissingLabel")]
        public List<Item> InvalidLabels { get; set; } = [new() { Title = "fallback" }];
    }

    [Fact]
    public void ElementLabelReadsFieldsAndPropertiesAndRejectsUnusableMembers()
    {
        var element = new LabelMembers();

        Assert.Equal("field text", FormGroups.ElementLabel(element, nameof(LabelMembers.Text)));
        Assert.Equal("property text", FormGroups.ElementLabel(element, nameof(LabelMembers.Caption)));
        Assert.Throws<InvalidOperationException>(() => FormGroups.ElementLabel(null, nameof(LabelMembers.Text)));
        Assert.Throws<InvalidOperationException>(() => FormGroups.ElementLabel(element, "Item"));
        Assert.Throws<InvalidOperationException>(() => FormGroups.ElementLabel(element, nameof(LabelMembers.Empty)));
        Assert.Throws<MissingMemberException>(() => FormGroups.ElementLabel(element, "Absent"));
    }

    sealed class LabelMembers
    {
        public string Text = "field text";
        public string Caption { get; set; } = "property text";
        public string Empty { get; set; } = string.Empty;
        public string this[int index] => "indexed";
    }

    sealed class Item
    {
        public string Title { get; set; } = string.Empty;
    }
}
