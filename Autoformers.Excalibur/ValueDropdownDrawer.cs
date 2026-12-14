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
        DrawDropdown(gui, field, id, options, ref selectedIndex);
        ApplySelection(gui, field, options, selectedIndex, initialIndex);
        return true;
    }

    static int SelectedIndex(FormField field, IReadOnlyList<FormValueOption> options) =>
        field.HasMixedValue ? -1 : IndexOf(options, field.GetValue());

    static void DrawDropdown(Gui gui, FormField field, string id, IReadOnlyList<FormValueOption> options,
        ref int selectedIndex)
    {
        var contents = options.Count == 0 ? EmptyOptions : options.Select(static option => (Content)option.Label).ToArray();
        var placeholder = field.HasMixedValue ? "—" : "Select an option...";
        var style = new FormStyle(gui);
        gui.CurrentNodeScope.Set(ControlStyles.Value<ControlFontSize, float>(style.FontSize));
        gui.Dropdown(contents, ref selectedIndex, placeholder, enabled: !field.IsReadOnly, id: $"{id}/value")
            .Width(Size.Expand()).Height(style.RowHeight);
    }

    static void ApplySelection(Gui gui, FormField field, IReadOnlyList<FormValueOption> options, int selectedIndex,
        int initialIndex)
    {
        if (gui.Pass == Pass.Pass1Build && selectedIndex != initialIndex
            && selectedIndex >= 0 && selectedIndex < options.Count)
        {
            field.SetValue(options[selectedIndex].Value);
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
