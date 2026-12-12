using Guinevere;
using JetBrains.Annotations;

namespace Controls01;

public abstract partial class Program
{
    static int _dropdown1 = -1;
    static int _dropdown2 = 1;
    static int _radioChoice = 1;
    static readonly string[] DropdownOptions = ["Option 1", "Option 2", "Option 3", "Option 4", "Option 5"];
    static readonly FileDialogState OpenFileState = new();
    static readonly FileDialogState SelectFolderState = new();
    static IReadOnlyList<string> _multiSelection = ["Option 2"];
    static DemoPermissions _permissions = DemoPermissions.Read;
    static DemoMode _enumMode;
    static int _groupAlignment = 1;
    static int _groupLayer;
    static string _groupAction = "none yet";
    static readonly HashSet<int> GroupFormats = [0];
    static readonly ButtonGroupItem[] GroupActions = ["Cut", "Copy", new("Paste", Enabled: false), "Delete"];
    static readonly ButtonGroupItem[] GroupAlignments = ["Left", "Center", "Right"];
    static readonly ButtonGroupItem[] GroupFormatItems = ["Bold", "Italic", "Underline", new("Strike", Enabled: false)];
    static readonly ButtonGroupItem[] GroupLayers = ["Front", "Middle", "Back"];

    [Flags, PublicAPI]
    enum DemoPermissions
    {
        None = 0,
        Read = 1,
        Write = 2,
        Execute = 4,
        All = Read | Write | Execute
    }

    [PublicAPI]
    enum DemoMode
    {
        Preview,
        Edit,
        Play
    }


    static Color _fieldColor;
    static Color _fieldColor2;
    static bool _fieldColorsInitialized;
    static Hsva _compact;
    static readonly ColorPickerOptions WheelPicker = new()
    {
        Shape = ColorPickerShapes.Wheel
    };
    static readonly ColorPickerOptions CompactPicker = new()
    {
        Width = 180,
        Body = static (gui, ref value, _) =>
        {
            var changed = gui.ColorArea(ref value).Width(Size.Expand()).Height(150).Changed;
            changed |= gui.ColorStrip(ref value, HsvChannel.Hue).Width(Size.Expand()).Changed;
            changed |= gui.ColorStrip(ref value, HsvChannel.Alpha).Width(Size.Expand()).Changed;
            return changed;
        }
    };

    // Choice controls take no colors: this class restyles a toggle's track from a sheet over the default one.
    static readonly StyleSheet SelectionSheet = StyleSheet.Parse(ReadGallerySheet("Selection.pss"));

    internal static void SelectionContent(Gui gui)
    {
        if (!_fieldColorsInitialized)
        {
            _fieldColor = Token(gui, "accent");
            _fieldColor2 = Token(gui, "positive");
            _compact = Hsva.FromColor(_fieldColor2);
            _fieldColorsInitialized = true;
        }

        using (gui.Node().Expand().Padding(10).Enter())
        {
            gui.ScrollY();
            if (!gui.StyleSheets.Contains(SelectionSheet))
            {
                gui.StyleSheets.Add(SelectionSheet);
            }

            Section(gui, "Checkboxes", () => CheckboxRow(gui));
            Section(gui, "Toggles", () => ToggleRow(gui));
            Section(gui, "Radio Buttons", () => RadioButtonRow(gui));
            Section(gui, "Button groups", () => ButtonGroupRow(gui));
            Section(gui, "Dropdowns", () => DropdownRow(gui));
            Section(gui, "Multiple selection and enums", () => MultiDropdownRow(gui));
            Section(gui, "Color fields", () =>
            {
                ColorFieldRow(gui, "Accent", ref _fieldColor, null);
                ColorFieldRow(gui, "Overlay", ref _fieldColor2, WheelPicker);

                gui.ColorPicker(ref _compact, CompactPicker);
                gui.ColorPicker(ref _compact, WheelPicker);
            });
        }
    }

    static void CheckboxRow(Gui gui)
    {
        using (gui.Node().Height(30).Direction(Axis.Horizontal).Gap(20).Enter())
        {
            gui.Checkbox(ref _checkbox1, "Enable notifications");
            gui.Checkbox(ref _checkbox2, "Auto-save documents");
            gui.Checkbox(ref _checkbox1, "Disabled checkbox", enabled: false);
        }
    }

    static void ToggleRow(Gui gui)
    {
        using (gui.Node().Height(30).Direction(Axis.Horizontal).Gap(20).Enter())
        {
            gui.Toggle(ref _toggle1, "Dark mode");
            gui.Toggle(ref _toggle2, "High contrast", classes: ["purple"]);
            gui.Toggle(ref _toggle1, "Disabled toggle", enabled: false);
        }
    }

    static void RadioButtonRow(Gui gui)
    {
        using (gui.Node().Height(120).Direction(Axis.Horizontal).Gap(40).Enter())
        {
            gui.DrawText("DockTheme:", 14, Token(gui, "text"));

            gui.RadioGroup(ref _radioChoice,
                [(0, "Light"), (1, "Dark"), (2, "Mono Light"), (3, "Mono Dark")]);
            gui.RadioButton(ref _radioChoice, 4, "Disabled radio", enabled: false);
        }
    }

    static void ButtonGroupRow(Gui gui)
    {
        using (gui.Node().Height(40).Direction(Axis.Horizontal).Gap(20).Enter())
        {
            // Action mode: nothing is selected, the clicked item is reported. Tab enters the group once and the
            // arrow keys move between enabled items.
            if (gui.ButtonGroup(GroupActions, out var clicked))
            {
                _groupAction = GroupActions[clicked].Content.Label ?? "";
            }

            // Single selection (a segmented control): Space or Enter selects the item the arrows moved to.
            gui.ButtonGroup(ref _groupAlignment, GroupAlignments);

            // Multiple selection: each item toggles in the caller's set.
            gui.ButtonGroup(GroupFormats, GroupFormatItems);
        }

        using (gui.Node().Height(100).Direction(Axis.Horizontal).Gap(20).Enter())
        {
            gui.ButtonGroup(ref _groupLayer, GroupLayers, Axis.Vertical);
            var align = GroupAlignments[_groupAlignment].Content.Label;
            var formats = string.Join(", ", GroupFormats.Order().Select(static i => GroupFormatItems[i].Content.Label));
            var layer = GroupLayers[_groupLayer].Content.Label;
            gui.DrawText($"Action: {_groupAction}   Align: {align}   Formats: {formats}   Layer: {layer}", 14,
                Token(gui, "text"));
        }
    }

    static void DropdownRow(Gui gui)
    {
        using (gui.Node().Height(40).Direction(Axis.Horizontal).Gap(10).Enter())
        {
            using (gui.Node().Width(200).Enter())
            {
                gui.Dropdown([.. DropdownOptions], ref _dropdown1, placeholder: "Choose an option...");
            }

            using (gui.Node().Width(200).Enter())
            {
                // A token set on a node themes its whole subtree, including the dropdown's option list.
                gui.SetStyleToken("selected", Token(gui, "positive"));
                gui.Dropdown([.. DropdownOptions], ref _dropdown2);
            }

            gui.Dropdown([.. DropdownOptions], ref _dropdown1, placeholder: "Disabled dropdown", enabled: false);
        }
    }

    static void MultiDropdownRow(Gui gui)
    {
        using (gui.Node().Height(40).Direction(Axis.Horizontal).Gap(10).Enter())
        {
            gui.MultiDropdown(DropdownOptions, _multiSelection, out var selection, chips: true).Width(240);
            if (selection.Changed)
            {
                _multiSelection = selection.Selected;
            }

            gui.EnumDropdown(ref _permissions);
            gui.EnumDropdown(ref _enumMode, EnumPresentation.Paging);
        }

        using (gui.Node().Height(40).Direction(Axis.Horizontal).Enter())
        {
            gui.EnumDropdown(ref _permissions, EnumPresentation.ToggleButtons).Width(480);
        }
    }

    static void ColorFieldRow(Gui gui, string label, ref Color color, ColorPickerOptions? options)
    {
        using (gui.Node().ExpandWidth().Height(30).Direction(Axis.Horizontal).Gap(8).AlignContent(0f, 0.5f).Enter())
        {
            using (gui.Node().Width(70).Height(24).Enter())
            {
                gui.DrawText(label, 14, Token(gui, "text"), centerInRect: false);
            }

            gui.ColorField(ref color, options);
        }
    }
}
