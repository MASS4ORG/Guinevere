namespace Autoformers;

/// <summary>Lets a form assign one of a field's filtered runtime types before expanding its value.</summary>
static class TypeFilterDrawer
{
    static readonly IReadOnlyList<Content> EmptyOptions = [];

    internal static void Draw(Gui gui, FormField field, string id, FormRenderContext context)
    {
        var types = field.SelectableTypes(context.CanInline);
        var contents = types.Count == 0
            ? EmptyOptions
            : types.Select(static type => (Content)type.Name).ToArray();
        var selectedIndex = field.HasMixedValue ? -1 : IndexOf(types, field.GetValue()?.GetType());
        var initialIndex = selectedIndex;
        var style = new FormStyle(gui);

        FormControls.Row(gui, field.Label, $"{id}/type", () =>
        {
            gui.CurrentNodeScope.Set(ControlStyles.Value<ControlFontSize, float>(style.FontSize));
            gui.Dropdown(contents, ref selectedIndex, field.HasMixedValue ? "—" : "Select a type...",
                    enabled: !field.IsReadOnly && types.Count > 0, id: $"{id}/type/value")
                .Width(Size.Expand()).Height(style.RowHeight);
        }, context.Modified(field));

        if (gui.Pass == Pass.Pass1Build && selectedIndex != initialIndex
            && (uint)selectedIndex < (uint)types.Count)
        {
            field.SelectType(types[selectedIndex]);
        }
    }

    /// <summary>The entry for the current type; a null current type matches none and gives -1.</summary>
    static int IndexOf(IReadOnlyList<Type> types, Type? current)
    {
        for (var i = 0; i < types.Count; i++)
        {
            if (types[i] == current)
            {
                return i;
            }
        }

        return -1;
    }
}
