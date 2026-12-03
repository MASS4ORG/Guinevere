namespace Guinevere.Tests.Controls.Behavior;

/// <summary>The controlled multi-selection arithmetic behind multi-select dropdowns.</summary>
public class SelectionModelTests
{
    static readonly string[] Options = ["a", "b", "c", "d"];

    [Fact]
    public void ApplyAddsAndRemovesAndOrdersByOptions()
    {
        var result = SelectionModel.Apply(Options, ["c", "a"],
            [new SelectionChange<string>("d", true), new SelectionChange<string>("a", false)],
            EqualityComparer<string>.Default);

        Assert.Equal(["c", "d"], result);
    }

    [Fact]
    public void ApplyKeepsUnknownSelectionsAfterTheOptionsInInputOrder()
    {
        var result = SelectionModel.Apply(Options, ["zz", "b", "yy", "b"], [], EqualityComparer<string>.Default);

        Assert.Equal(["b", "zz", "yy"], result);
    }

    [Fact]
    public void ApplyComparesWithTheSuppliedComparer()
    {
        var result = SelectionModel.Apply(Options, ["A"], [new SelectionChange<string>("B", true)],
            StringComparer.OrdinalIgnoreCase);

        Assert.Equal(["a", "b"], result);
    }

    [Theory]
    [InlineData(false, false, false, true)]
    [InlineData(false, true, false, true)]
    [InlineData(true, false, false, true)]
    [InlineData(true, true, false, false)]
    [InlineData(true, true, true, true)]
    public void ToggleSelectsOnSingleSelectAndFlipsOnMultiSelectUnlessMixed(bool multiple, bool isSelected,
        bool isMixed, bool selects)
    {
        var change = SelectionModel.Toggle("a", isSelected, isMixed, multiple);

        Assert.Equal(new SelectionChange<string>("a", selects), change);
    }
}
