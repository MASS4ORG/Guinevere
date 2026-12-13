namespace Autoformers;

/// <summary>Shows localized, theme-colored helper text above its field.</summary>
sealed class DecoratorDrawer : IAttributeDrawer
{
    internal static readonly DecoratorDrawer Instance = new();
    public int Order => -95;

    public void Draw(Gui gui, FormField field, Attribute attribute, string id, FormRenderContext context, Action next)
    {
        var style = new FormStyle(gui);
        using (gui.Node(-1, -1, $"{id}/decorator").ExpandWidth().Direction(Axis.Vertical).Gap(3f).Enter())
        {
            gui.SetTextColor(ExcaliburStyles.TokenColor(gui, "info"));
            gui.WrappedLabel(context.Translate?.Invoke(((DecoratorAttribute)attribute).Text)
                ?? ((DecoratorAttribute)attribute).Text, style.FontSize, copyable: false, id: $"{id}/decorator/text");
            next();
        }
    }
}
