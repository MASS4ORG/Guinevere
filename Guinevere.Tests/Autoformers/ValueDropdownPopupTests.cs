using Autoformers;
using Guinevere.Tests.Controls;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>Verifies the Odin popup, copy and appended-drawer settings of ValueDropdown.</summary>
public sealed class ValueDropdownPopupTests
{
    sealed class Item(string name) : ICloneable
    {
        public string Name { get; set; } = name;
        public object Clone() => new Item(Name);
        public override bool Equals(object? obj) => obj is Item other && other.Name == Name;
        public override int GetHashCode() => Name.GetHashCode();
    }

    sealed class Model
    {
        public string TitleText => "Choose one";

        [ValueDropdown("$Provider", SortDropdownItems = true, DropdownTitle = "$TitleText")]
        public int Sorted { get; set; }

        [ValueDropdown(nameof(Items))] public Item Copied { get; set; } = new("a");

        [ValueDropdown(nameof(Items), CopyValues = false)] public Item Shared { get; set; } = new("a");

        [ValueDropdown(nameof(Items), HideChildProperties = true)] public Item Hidden { get; set; } = new("a");

        [ValueDropdown(nameof(Items))] public Item WithChildren { get; set; } = new("a");

        [ValueDropdown(nameof(Provider), AppendNextDrawer = true, DisableGUIInAppendedDrawer = true)]
        public int Appended { get; set; } = 1;

        [ValueDropdown(nameof(Provider), DrawDropdownForListElements = false, DisableListAddButtonBehaviour = true)]
        public List<int> PlainAdd { get; set; } = [1];

        public IEnumerable<ValueOption<int>> Provider() => [new("Zed", 3), new("alpha", 1), new("Beta", 2)];

        public IEnumerable<ValueOption<Item>> Items() => [new("A", new Item("a")), new("B", new Item("b"))];
    }

    static FormField Field(Model model, string name) =>
        FormField.ForMember(typeof(Model).GetProperty(name)!, model);

    [Fact]
    public void SortDropdownItemsOrdersByLabelIgnoringCaseAndDollarProviderResolves()
    {
        var options = Field(new Model(), nameof(Model.Sorted)).ValueOptions();

        Assert.Equal(["alpha", "Beta", "Zed"], options.Select(static option => option.Label));
    }

    [Fact]
    public void DropdownTitleResolvesMemberReferences()
    {
        Assert.Equal("Choose one", Field(new Model(), nameof(Model.Sorted)).DropdownTitle("$TitleText"));
        Assert.Equal("Literal", Field(new Model(), nameof(Model.Sorted)).DropdownTitle("Literal"));
    }

    [Fact]
    public void PickAssignsACopyUnlessCopyValuesIsOff()
    {
        var model = new Model();
        var option = new Item("b");

        Assert.True(Field(model, nameof(Model.Copied)).SetPicked(option));
        Assert.NotSame(option, model.Copied);
        Assert.Equal("b", model.Copied.Name);

        Assert.True(Field(model, nameof(Model.Shared)).SetPicked(option));
        Assert.Same(option, model.Shared);
    }

    [Fact]
    public void HideChildPropertiesSuppressesTheNestedForm()
    {
        using var harness = new FrameHarness(600, 500);
        var model = new Model();
        var context = new FormRenderContext();
        var hidden = Field(model, nameof(Model.Hidden));
        var shown = Field(model, nameof(Model.WithChildren));

        harness.Frame(gui => gui.FormField(hidden, "hidden", context));
        Assert.Null(EnumDropdownTests.Find(harness, "/body"));
        harness.Frame(gui => gui.FormField(shown, "shown", context));
        Assert.NotNull(EnumDropdownTests.Find(harness, "/body"));
    }

    [Fact]
    public void AppendNextDrawerKeepsTheEditorBesideTheSelector()
    {
        using var harness = new FrameHarness(600, 500);
        var field = Field(new Model(), nameof(Model.Appended));
        var context = new FormRenderContext();

        harness.Frame(gui => gui.FormField(field, "appended", context));

        Assert.NotNull(EnumDropdownTests.Find(harness, "/appended"));
        Assert.NotNull(EnumDropdownTests.Find(harness, "/value/button"));
    }

    [Fact]
    public void DisableListAddButtonBehaviourRestoresThePlainAddButton()
    {
        var collection = CollectionField.TryCreate(Field(new Model(), nameof(Model.PlainAdd)))!;

        Assert.False(collection.AddsByDropdown);
    }
}
