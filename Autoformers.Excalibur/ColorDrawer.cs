namespace Autoformers;

/// <summary>A color as a swatch and four byte fields, one per channel.</summary>
sealed class ColorDrawer : IPropertyDrawer
{
    internal static readonly ColorDrawer Instance = new();

    public void Draw(Gui gui, FormField field, string id, FormRenderContext context) =>
        FormControls.Row(gui, field.Label, id, () => DrawValue(gui, field, id, context), context.Modified(field),
            inlineField: field, context: context,
            suffix: field.Attribute<SuffixLabelAttribute>()?.Text);

    public bool DrawValue(Gui gui, FormField field, string id, FormRenderContext context)
    {
        var style = new FormStyle(gui);
        var color = field.GetValue() is Color value ? value : Color.Black;

        using (gui.Node(style.RowHeight, style.RowHeight, $"{id}/swatch").Enter())
        {
            if (gui.Pass == Pass.Pass2Render)
            {
                gui.DrawBackgroundRect(color, 2);
                gui.DrawRectBorder(gui.CurrentNode.Rect, style.Border, 1, 2);
            }
        }

        int[] channels = [color.R, color.G, color.B, color.A];
        for (var i = 0; i < channels.Length; i++)
        {
            var channel = i;
            var part = field.Project<Color, int>(field.Label, source => Channel(source, channel), (source, updated) =>
            {
                int[] own = [source.R, source.G, source.B, source.A];
                own[channel] = updated;
                return Color.FromArgb(own[3], own[0], own[1], own[2]);
            });
            if (FormControls.NumberEditor(gui, channels[i], $"{id}/c{i}", integral: true, 0, 255,
                    out var next, part.HasMixedValue))
            {
                part.SetValue((int)next);
            }
        }

        return true;
    }

    static int Channel(Color color, int channel) => channel switch
    {
        0 => color.R,
        1 => color.G,
        2 => color.B,
        _ => color.A,
    };
}
