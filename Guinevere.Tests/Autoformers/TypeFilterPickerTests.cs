using Autoformers;
using Guinevere.Tests.Controls;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>Verifies the type picker's None entry, names, list elements and DrawValueNormally layout.</summary>
public sealed class TypeFilterPickerTests
{
    public interface IShape;

    public sealed class Circle : IShape
    {
        public int Radius { get; set; }
    }

    public sealed class Square : IShape
    {
        public int Side { get; set; }
    }

    sealed class Model
    {
        public string Heading => "Pick a shape";
        public IEnumerable<Type> Shapes => [typeof(Circle), typeof(Square)];

        [TypeFilter(nameof(Shapes), DropdownTitle = "$Heading")] public IShape? Single { get; set; } = new Circle();

        [TypeFilter(nameof(Shapes), DrawValueNormally = true)] public IShape? Normal { get; set; } = new Circle();

        [TypeFilter(typeof(Circle), typeof(Square))] public List<IShape?> Many { get; set; } = [new Circle(), null];

        [TypeFilter(typeof(Circle)), Required] public IShape? Needed { get; set; }
    }

    static FormField Field(Model model, string name) =>
        FormField.ForMember(typeof(Model).GetProperty(name)!, model, new FormOptions { AcceptsNull = static _ => true });

    [Fact]
    public void FriendlyNamesShowGenericArgumentsAndNesting()
    {
        Assert.Equal("List<int>", TypeFilterDrawer.FriendlyName(typeof(List<int>)));
        Assert.Equal("Dictionary<string, List<int>>", TypeFilterDrawer.FriendlyName(typeof(Dictionary<string, List<int>>)));
        Assert.Equal("TypeFilterPickerTests.Circle", TypeFilterDrawer.FriendlyName(typeof(Circle)));
    }

    [Fact]
    public void NoneEntryClearsANullableFieldButNotARequiredOne()
    {
        var model = new Model();
        var single = Field(model, nameof(Model.Single));

        Assert.True(single.AllowsNullType);
        Assert.True(single.SelectType(null));
        Assert.Null(model.Single);
        Assert.False(Field(model, nameof(Model.Needed)).AllowsNullType);
    }

    [Fact]
    public void FilterGetterAliasesTheProviderAndTitleResolves()
    {
        var attribute = new TypeFilterAttribute("Shapes");

        Assert.Equal("Shapes", attribute.FilterGetter);
        Assert.Equal("Pick a shape", Field(new Model(), nameof(Model.Single)).DropdownTitle("$Heading"));
    }

    [Fact]
    public void EveryListElementOffersTheTypePicker()
    {
        var model = new Model();
        var collection = CollectionField.TryCreate(Field(model, nameof(Model.Many)))!;
        var entries = collection.Entries();

        Assert.All(entries, static entry => Assert.True(entry.HasTypeFilter));
        Assert.True(entries[1].SelectType(typeof(Square)));
        Assert.IsType<Square>(model.Many[1]);
        Assert.True(entries[0].SelectType(null));
        Assert.Null(model.Many[0]);
    }

    [Fact]
    public void DrawValueNormallyHostsThePickerInTheNestedHeading()
    {
        using var harness = new FrameHarness(600, 500);
        var model = new Model();
        var context = new FormRenderContext();
        var normal = Field(model, nameof(Model.Normal));
        var separate = Field(model, nameof(Model.Single));

        harness.Frame(gui => gui.FormField(normal, "n", context));
        Assert.Null(EnumDropdownTests.Find(harness, "n/type"));
        Assert.NotNull(EnumDropdownTests.Find(harness, "/type/value/button"));

        harness.Frame(gui => gui.FormField(separate, "s", context));
        Assert.NotNull(EnumDropdownTests.Find(harness, "s/type"));
    }
}
