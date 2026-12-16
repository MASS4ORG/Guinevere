namespace Autoformers;

/// <summary>Draws a glyph before a line of text and resolves the glyph's optional color string.</summary>
static class FormIcons
{
    /// <summary>The label and suffix glyphs of a row and their resolved colors.</summary>
    internal readonly record struct RowIcons(string? LabelIcon, Color? LabelIconColor, string? SuffixIcon,
        Color? SuffixIconColor)
    {
        internal static RowIcons For(Gui gui, FormField field, string id, FormRenderContext? context)
        {
            var label = field.Attribute<LabelTextAttribute>();
            var suffix = field.Attribute<SuffixLabelAttribute>();
            return new RowIcons(label?.Icon, ResolveColor(gui, field, label?.IconColor, $"{id}/label", context),
                suffix?.Icon, ResolveColor(gui, field, suffix?.IconColor, $"{id}/suffix", context));
        }
    }

    /// <summary>
    /// The color an <c>IconColor</c> string names, or null for the default. An unparseable string is reported once
    /// per frame and falls back to the default.
    /// </summary>
    internal static Color? ResolveColor(Gui gui, FormField field, string? text, string id, FormRenderContext? context)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        Color? Evaluate()
        {
            if (GuiColorAttribute.TryParseColor(text, out var channels))
            {
                return Color.FromArgb(Channel(channels.A), Channel(channels.R), Channel(channels.G),
                    Channel(channels.B));
            }

            PresentationMember.Report(field, $"Icon color '{text}' is not a color; use hex, RGB(...) or a color name.");
            return null;
        }

        return context is null ? Evaluate() : context.Presented($"{id}/iconcolor", gui.Pass, Evaluate);
    }

    /// <summary>
    /// Draws <paramref name="icon"/> and <paramref name="text"/> as one left-aligned line. Without an icon color the
    /// glyph shares the text's color and run; with one it is drawn beside the text in its own color.
    /// </summary>
    internal static void DrawLine(Gui gui, string id, string? icon, Color? iconColor, string text, float size,
        Color color, TextEffects? effects = null)
    {
        if (string.IsNullOrEmpty(icon))
        {
            gui.DrawText(text, size, color, centerInRect: false, effects: effects);
        }
        else if (iconColor is null)
        {
            gui.DrawText(text.Length == 0 ? icon : $"{icon} {text}", size, color, centerInRect: false,
                effects: effects);
        }
        else
        {
            using (gui.Node(-1, -1, $"{id}/line").Direction(Axis.Horizontal).Gap(4f).AlignContentY(0.5f).Enter())
            {
                gui.DrawText(icon, size, iconColor, centerInRect: false);
                if (text.Length > 0)
                {
                    gui.DrawText(text, size, color, centerInRect: false, effects: effects);
                }
            }
        }
    }

    static int Channel(float value) => (int)MathF.Round(Math.Clamp(value, 0f, 1f) * 255f);
}
