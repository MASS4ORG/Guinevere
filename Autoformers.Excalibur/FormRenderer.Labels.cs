namespace Autoformers;

public static partial class FormRenderer
{
    /// <summary>
    /// Widens the label column of everything in the current node to the widest label of <paramref name="fields"/>.
    /// The column never gets narrower than the enclosing one, so nested members line up with their owner's rows.
    /// </summary>
    static void FitLabels(Gui gui, IReadOnlyList<FormField> fields)
    {
        // The node keeps its scope for the render pass.
        if (gui.Pass == Pass.Pass1Build)
        {
            var style = new FormStyle(gui);
            SetLabelColumn(gui, Math.Max(style.LabelColumn.Widest, WidestLabel(gui, fields, style)));
        }
    }

    /// <summary>
    /// Gives a cell that shares its row with others a label column of its own, unless the row sets the width.
    /// </summary>
    static void FitCellLabels(Gui gui, FormLayoutItem item)
    {
        var style = new FormStyle(gui);
        if (gui.Pass == Pass.Pass1Build && !style.LabelColumn.Fixed)
        {
            SetLabelColumn(gui, WidestLabel(gui, Flatten([item]), style));
        }
    }

    static void SetLabelColumn(Gui gui, float widest) =>
        gui.CurrentNodeScope.Set(ControlStyles.Value<FormLabelColumn, LabelColumn>(new LabelColumn(widest)));

    static float WidestLabel(Gui gui, IReadOnlyList<FormField> fields, FormStyle style)
    {
        var widest = 0f;
        for (var i = 0; i < fields.Count; i++)
        {
            if (!HidesLabel(fields[i]))
            {
                widest = Math.Max(widest, LabelWidth(gui, fields[i], style));
            }
        }

        return widest;
    }

    /// <summary>The width of a field's label as its row draws it, from the same cached layout.</summary>
    static float LabelWidth(Gui gui, FormField field, FormStyle style)
    {
        var label = field.Label;
        var icon = 0f;
        // shortcut: a "$member" label counts with the field's own name, so a longer text may be shortened. Resolve it
        // here once fields know the id their row is drawn with.
        if (field.Attribute<LabelTextAttribute>() is { } attribute)
        {
            icon = string.IsNullOrEmpty(attribute.Icon) ? 0f : style.FontSize * 1.5f;
            label = attribute.Text.StartsWith('$') ? label
                : attribute.NicifyText ? Autoformers.FormField.Humanize(attribute.Text) : attribute.Text;
        }

        return typeof(System.Collections.ICollection).IsAssignableFrom(field.ValueType)
            ? FormGroups.HeadingWidth(gui, label, style)
            : gui.LayoutPlainText(label, size: style.FontSize).Width + icon;
    }
}
