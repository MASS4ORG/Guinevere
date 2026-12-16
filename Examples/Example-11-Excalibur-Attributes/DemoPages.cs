namespace Example11ExcaliburAttributes;

/// <summary>Every page of the tour, in sidebar order.</summary>
public static class DemoPages
{
    /// <summary>
    /// The pages: plain types first, then attributes. Attributes still to come stay listed without a demo and are
    /// hidden from the sidebar until they ship.
    /// </summary>
    public static IReadOnlyList<DemoPage> All { get; } =
    [
        new("Types", "Primitives", "Booleans, text, enums and every numeric type get an editor without any attribute.",
            typeof(PrimitivesDemo)),
        new("Types", "Vectors & Colors", "System.Numerics vectors edit per axis; drag an axis letter to scrub it.",
            typeof(VectorsAndColorsDemo)),
        new("Types", "Lists & Arrays", "Lists grow, shrink and reorder by their grip; arrays reorder but keep their size.",
            typeof(ListsAndArraysDemo)),
        new("Types", "Dictionaries", "Entries are edited through their keys; adding invents a fresh key to rename later.",
            typeof(DictionariesDemo)),
        new("Types", "Nested Objects", "A plain class inside another opens as a foldable compartment.",
            typeof(NestedObjectsDemo)),
        new("Types", "Nested Structs", "Edits to a struct are written back to the field that holds it.",
            typeof(NestedStructsDemo)),
        new("Types", "Nullables", "Nullable values edit like their underlying type.", typeof(NullablesDemo)),
        new("Essentials", "FilePath", "Browse for matching file types while keeping the path editable.",
            typeof(FilePathDemo)),

        new("Essentials", "Show", "Shows a private member, or a get-only property as read-only text.", typeof(ShowDemo)),
        new("Essentials", "Hide", "Hides a public member from the form.", typeof(HideDemo)),
        new("Essentials", "Conditions", "Shows, hides and locks fields using bool members and methods.", typeof(ConditionsDemo)),
        new("Essentials", "SetOrder", "Moves members before or after the declaration order.", typeof(SetOrderDemo)),
        new("Essentials", "ReadOnly", "Shows a value without letting it change.", typeof(ReadOnlyDemo)),
        new("Essentials", "Required", "Shows an error while a value is missing; never blocks typing.", typeof(RequiredDemo)),
        new("Essentials", "ValidateInput", "Shows localized feedback from a named bool validator without blocking edits.",
            typeof(ValidateInputDemo)),
        new("Essentials", "Title", "A heading, subtitle and line above a member.", typeof(TitleDemo)),
        new("Essentials", "InfoBox", "Shows localized information, warnings and errors above fields.",
            typeof(InfoBoxDemo)),
        new("Essentials", "PropertySpace", "Adds explicit vertical space around selected fields.",
            typeof(PropertySpaceDemo)),
        new("Essentials", "Tooltip", "Explains a member when its row is hovered.", typeof(TooltipDemo)),
        new("Essentials", "HideLabel", "Lets the editor use the whole row.", typeof(HideLabelDemo)),
        new("Essentials", "LabelText", "Replaces a member's generated label.", typeof(LabelTextDemo)),
        new("Essentials", "GUIColor", "Tints a member's controls; nested content inherits the tint.", typeof(GuiColorDemo)),
        new("Buttons", "Button", "Turns a method into a button: sizes, parameter styles, results, statics.",
            typeof(ButtonDemo)),
        new("Buttons", "InlineButton", "Adds buttons beside a field; the method can take or return the value.",
            typeof(InlineButtonDemo)),
        new("Misc", "InlineEditor", "Frames a nested object as a box, a foldout or inline members.",
            typeof(InlineEditorDemo)),
        new("Numbers", "Range", "A slider with a number field between fixed or member-supplied bounds.",
            typeof(RangeDemo)),
        new("Numbers", "MinMaxSlider", "Edits an interval with one two-handled slider; Delayed vectors.",
            typeof(MinMaxSliderDemo)),
        new("Numbers", "MinValue", "Clamps numeric writes to an inclusive lower bound.", typeof(MinValueDemo)),
        new("Text", "TextArea", "A multi-line box that grows with its text, then scrolls.", typeof(TextAreaDemo)),
        new("Collections", "ListDrawerSettings", "Paging, drag reordering and index labels per list.",
            typeof(ListDrawerSettingsDemo)),
        new("Collections", "ValueDropdown", "Picks a value from options the object supplies: tree paths, search, sorting.",
            typeof(ValueDropdownDemo)),
        new("Collections", "TypeFilter", "Chooses the runtime type of a nested object, per field or list element.",
            typeof(TypeFilterDemo)),
        new("Misc", "EnumLabel", "Friendlier names for enum values.", typeof(EnumLabelDemo)),
        new("Numbers", "ProgressBar", "A draggable bar over configured bounds, with colors and segments.",
            typeof(ProgressBarDemo)),
        new("Essentials", "Groups", "Collects fields under foldable headings or inside titled boxes.",
            typeof(GroupsDemo)),
        new("Essentials", "TabGroup", "Splits members across tabs; also button and toggle groups.",
            typeof(TabsDemo)),
        new("Essentials", "OnValueChanged", "Calls a method when an edited value changes.", typeof(PrimitivesDemo)),
        new("Essentials", "SuffixLabel", "Adds a unit after a member's editor.", typeof(PrimitivesDemo)),

        new("Coming Soon", "HorizontalGroup", "Lays members out side by side."),
        new("Coming Soon", "InlineProperty", "Draws a nested object's members without a compartment."),
        new("Coming Soon", "TableList", "Draws a list of objects as a table."),
        new("Coming Soon", "Searchable", "Filters a long form or list by text."),
    ];
}
