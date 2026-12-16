namespace Autoformers;

/// <summary>Shows localized, theme-colored helper text above its field; the text may be a <c>$member</c>.</summary>
sealed class DecoratorDrawer : IAttributeDrawer
{
    internal static readonly DecoratorDrawer Instance = new();
    public int Order => -95;

    public void Draw(Gui gui, FormField field, Attribute attribute, string id, FormRenderContext context, Action next)
    {
        var style = new FormStyle(gui);
        // The text sets the node's height, so both passes must lay out the same text.
        var text = context.Presented($"{id}/decorator/text", gui.Pass, () =>
        {
            var resolved = PresentationMember.Text(field, ((DecoratorAttribute)attribute).Text);
            return context.Translate?.Invoke(resolved) ?? resolved;
        });
        using (gui.Node(-1, -1, $"{id}/decorator").ExpandWidth().Direction(Axis.Vertical).Gap(3f).Enter())
        {
            gui.SetTextColor(ExcaliburStyles.TokenColor(gui, "info"));
            gui.WrappedLabel(text, style.FontSize, copyable: false, id: $"{id}/decorator/text");
            next();
        }
    }
}
