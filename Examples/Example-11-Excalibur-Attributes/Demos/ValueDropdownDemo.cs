using Autoformers;
using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

/// <summary>Demonstrates owner-supplied dropdown options, tree paths and the Odin popup settings.</summary>
public sealed class ValueDropdownDemo
{
    /// <summary>The window title shown as the popup header of <see cref="Sorted"/>.</summary>
    public string PickerTitle => "Choose a creature";

    /// <summary>Plain typed options.</summary>
    [ValueDropdown(nameof(Numbers))]
    public int Number { get; set; } = 2;

    /// <summary>Labels with slashes form a tree; groups expand when clicked.</summary>
    [ValueDropdown(nameof(Weapons), DropdownTitle = "Weapons")]
    public string Weapon { get; set; } = "Longsword";

    /// <summary>The same options as a flat list of full paths, with every group expanded.</summary>
    [ValueDropdown(nameof(Weapons), FlattenTreeView = true)]
    public string FlatWeapon { get; set; } = "Longsword";

    /// <summary>Sorted by label, titled by a member, with search from three options and a double-click confirm.</summary>
    [ValueDropdown(nameof(Creatures), SortDropdownItems = true, DropdownTitle = "$PickerTitle",
        NumberOfItemsBeforeEnablingSearch = 3, DoubleClickToConfirm = true, DropdownWidth = 260, DropdownHeight = 220)]
    public string Sorted { get; set; } = "Wolf";

    /// <summary>The number keeps its normal editor and the dropdown sits at the end of the row.</summary>
    [ValueDropdown(nameof(Numbers), AppendNextDrawer = true)]
    public int Appended { get; set; } = 4;

    /// <summary>The list's add control is a dropdown over the tree; elements draw plainly.</summary>
    [ValueDropdown(nameof(Weapons), DrawDropdownForListElements = false)]
    public List<string> Loadout { get; set; } = ["Longsword"];

    IEnumerable<ValueOption<int>> Numbers() => [new("One", 1), new("Two", 2), new("Four", 4), new("Eight", 8)];

    IEnumerable<ValueOption<string>> Weapons() =>
    [
        new("Weapons/Swords/Longsword", "Longsword"), new("Weapons/Swords/Dagger", "Dagger"),
        new("Weapons/Ranged/Bow", "Bow"), new("Shield", "Shield")
    ];

    IEnumerable<string> Creatures() => ["Wolf", "Bear", "Dragon", "Cat", "Owl"];
}
