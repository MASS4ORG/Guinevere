using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Controls;

/// <summary>Verifies the tree, search, title and confirm rules of a dropdown popup.</summary>
public sealed class DropdownPopupTests
{
    static readonly IReadOnlyList<Content> Paths =
        ["Weapons/Swords/Long", "Weapons/Swords/Short", "Weapons/Bow", "Shield"];

    [Fact]
    public void RowsGroupLabelsByPathAndStartCollapsedUnlessExpandAll()
    {
        var collapsed = ControlsExtensions.BuildDropdownRows(Paths, '/', false, new HashSet<string>(), "");
        Assert.Equal(["Weapons", "Shield"], collapsed.Select(static row => row.Text));

        var expanded = ControlsExtensions.BuildDropdownRows(Paths, '/', true, new HashSet<string>(), "");
        Assert.Equal(["Weapons", "Swords", "Long", "Short", "Bow", "Shield"], expanded.Select(static row => row.Text));
        Assert.Equal([0, 1, 2, 2, 1, 0], expanded.Select(static row => row.Depth));

        var toggled = ControlsExtensions.BuildDropdownRows(Paths, '/', true, new HashSet<string> { "Weapons/Swords" }, "");
        Assert.Equal(["Weapons", "Swords", "Bow", "Shield"], toggled.Select(static row => row.Text));
    }

    [Fact]
    public void FlatAndSearchRowsShowFullPaths()
    {
        var flat = ControlsExtensions.BuildDropdownRows(Paths, null, false, new HashSet<string>(), "");
        Assert.Equal(["Weapons/Swords/Long", "Weapons/Swords/Short", "Weapons/Bow", "Shield"],
            flat.Select(static row => row.Text));

        var found = ControlsExtensions.BuildDropdownRows(Paths, '/', false, new HashSet<string>(), "SWORDS");
        Assert.Equal([0, 1], found.Select(static row => row.Option));
    }

    [Fact]
    public void ClickingAGroupExpandsItAndAPickWritesTheLeaf()
    {
        using var harness = new FrameHarness(600, 500);
        var selected = -1;
        var popup = new DropdownPopup { TreeSeparator = '/' };
        void Draw(Gui gui) => gui.Dropdown(Paths, ref selected, id: "d", popup: popup).Width(200).Height(24);

        harness.Frame(Draw);
        EnumDropdownTests.Click(harness, Draw, "/button");
        Assert.Null(EnumDropdownTests.Find(harness, "/list/2"));
        EnumDropdownTests.Click(harness, Draw, "/list/g:Weapons");
        EnumDropdownTests.Click(harness, Draw, "/list/2");

        Assert.Equal(2, selected);
    }

    [Fact]
    public void SearchShowsOnlyFromTheThresholdAndTitleDrawsAHeader()
    {
        using var harness = new FrameHarness(600, 500);
        var selected = -1;
        var low = new DropdownPopup { SearchThreshold = 4, Title = "Pick" };
        var high = new DropdownPopup { SearchThreshold = 5 };
        var popup = low;
        void Draw(Gui gui) => gui.Dropdown(Paths, ref selected, id: "d", popup: popup).Width(200).Height(24);

        harness.Frame(Draw);
        EnumDropdownTests.Click(harness, Draw, "/button");
        Assert.NotNull(EnumDropdownTests.Find(harness, "/search"));
        Assert.NotNull(EnumDropdownTests.Find(harness, "/title"));

        popup = high;
        harness.Frame(Draw);
        Assert.Null(EnumDropdownTests.Find(harness, "/search"));
        Assert.Null(EnumDropdownTests.Find(harness, "/title"));
    }

    [Fact]
    public void ConfirmOnDoubleClickLeavesASingleClickAsAHighlight()
    {
        using var harness = new FrameHarness(600, 500);
        var selected = -1;
        var popup = new DropdownPopup { ConfirmOnDoubleClick = true };
        void Draw(Gui gui) => gui.Dropdown(Paths, ref selected, id: "d", popup: popup).Width(200).Height(24);

        harness.Frame(Draw);
        EnumDropdownTests.Click(harness, Draw, "/button");
        EnumDropdownTests.Click(harness, Draw, "/list/1");
        Assert.Equal(-1, selected);
        EnumDropdownTests.Click(harness, Draw, "/list/1");
        Assert.Equal(1, selected);
    }
}
