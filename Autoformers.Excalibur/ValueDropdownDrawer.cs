namespace Autoformers;

/// <summary>Draws fields with owner supplied typed dropdown options.</summary>
sealed class ValueDropdownDrawer : IPropertyDrawer
{
    internal static readonly ValueDropdownDrawer Instance = new();
    static readonly IReadOnlyList<Content> EmptyOptions = [];

    public void Draw(Gui gui, FormField field, string id, FormRenderContext context)
    {
        FormControls.Row(gui, field.Label, id, () => DrawValue(gui, field, id, context), context.Modified(field),
            inlineField: field, context: context,
            suffix: field.Attribute<SuffixLabelAttribute>()?.Text);
    }

    public bool DrawValue(Gui gui, FormField field, string id, FormRenderContext context)
    {
        var options = context.ValueOptions(id, field, gui.Pass);
        var selectedIndex = SelectedIndex(field, options);
        var initialIndex = selectedIndex;
        var settings = field.DropdownSettings;
        if (settings is { AppendNextDrawer: true })
        {
            DrawAppended(gui, field, id, context, options, settings, ref selectedIndex);
        }
        else
        {
            DrawDropdown(gui, field, id, context, options, ref selectedIndex);
        }

        ApplySelection(gui, field, options, selectedIndex, initialIndex);
        return true;
    }

    /// <summary>
    /// The popup rules of a field's dropdown attribute, with its title read once per frame; null when the field has
    /// no attribute, which keeps the plain list.
    /// </summary>
    internal static DropdownPopup? Popup(Gui gui, FormField field, string id, FormRenderContext context, int count)
    {
        if (field.DropdownSettings is not { } settings)
        {
            return null;
        }

        var title = context.Presented($"{id}/title", gui.Pass, () => field.DropdownTitle(settings.DropdownTitle));
        return new DropdownPopup
        {
            Title = title,
            SearchThreshold = settings.NumberOfItemsBeforeEnablingSearch,
            Width = settings.DropdownWidth,
            Height = settings.DropdownHeight,
            TreeSeparator = settings.FlattenTreeView ? null : '/',
            ExpandAll = settings.ExpandAllMenuItems,
            ConfirmOnDoubleClick = settings.DoubleClickToConfirm
        };
    }

    static int SelectedIndex(FormField field, IReadOnlyList<FormValueOption> options) =>
        field.HasMixedValue ? -1 : IndexOf(options, field.GetValue());

    static void DrawDropdown(Gui gui, FormField field, string id, FormRenderContext context,
        IReadOnlyList<FormValueOption> options, ref int selectedIndex)
    {
        var popup = Popup(gui, field, id, context, options.Count);
        var placeholder = field.HasMixedValue ? "—" : popup?.Title ?? "Select an option...";
        var style = new FormStyle(gui);
        gui.CurrentNodeScope.Set(ControlStyles.Value<ControlFontSize, float>(style.FontSize));
        gui.Dropdown(Contents(options), ref selectedIndex, placeholder, enabled: !field.IsReadOnly,
                id: $"{id}/value", popup: popup)
            .Width(Size.Expand()).Height(style.RowHeight);
    }

    /// <summary>The normal editor, then a compact selector that never shows a selection, so every pick is a change.</summary>
    static void DrawAppended(Gui gui, FormField field, string id, FormRenderContext context,
        IReadOnlyList<FormValueOption> options, ValueDropdownAttribute settings, ref int selectedIndex)
    {
        var editor = settings.DisableGUIInAppendedDrawer
            ? BuiltinDrawers.Summary
            : context.Drawers.TypeDrawer(field.ValueType) ?? BuiltinDrawers.For(field.ValueType);
        using (gui.Node(-1, -1, $"{id}/appended").ExpandWidth().Direction(Axis.Horizontal).Gap(4f).Enter())
        {
            editor.DrawValue(gui, field, $"{id}/editor", context);
            var popup = Popup(gui, field, id, context, options.Count)!;
            if (popup.Width <= 0)
            {
                popup = popup with { Width = 200f };
            }

            var style = new FormStyle(gui);
            var picked = -1;
            gui.CurrentNodeScope.Set(ControlStyles.Value<ControlFontSize, float>(style.FontSize));
            gui.Dropdown(Contents(options), ref picked, "▾", enabled: !field.IsReadOnly, id: $"{id}/value",
                    popup: popup)
                .Width(style.RowHeight * 1.5f).Height(style.RowHeight);
            selectedIndex = picked;
        }
    }

    static IReadOnlyList<Content> Contents(IReadOnlyList<FormValueOption> options) =>
        options.Count == 0 ? EmptyOptions : [.. options.Select(static option => (Content)option.Label)];

    static void ApplySelection(Gui gui, FormField field, IReadOnlyList<FormValueOption> options, int selectedIndex,
        int initialIndex)
    {
        if (gui.Pass == Pass.Pass1Build && selectedIndex != initialIndex
            && selectedIndex >= 0 && selectedIndex < options.Count)
        {
            field.SetPicked(options[selectedIndex].Value);
        }
    }

    static int IndexOf(IReadOnlyList<FormValueOption> options, object? value)
    {
        for (var i = 0; i < options.Count; i++)
        {
            if (Equals(options[i].Value, value))
            {
                return i;
            }
        }

        return -1;
    }
}
