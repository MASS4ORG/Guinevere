namespace Autoformers;

/// <summary>Shows a <c>[Tooltip]</c> when the field's row is hovered.</summary>
sealed class TooltipDrawer : IAttributeDrawer
{
    internal static readonly TooltipDrawer Instance = new();

    public void Draw(Gui gui, FormField field, Attribute attribute, string id, FormRenderContext context, Action next)
    {
        using (gui.Node(-1, -1, $"{id}/tooltip").ExpandWidth().Direction(Axis.Vertical).Enter())
        {
            next();
            gui.Tooltip(gui.CurrentNode, ((TooltipAttribute)attribute).Text);
        }
    }
}
