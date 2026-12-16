namespace Autoformers;

/// <summary>Shows a <c>[Tooltip]</c> when the field's row is hovered.</summary>
sealed class TooltipDrawer : IAttributeDrawer
{
    internal static readonly TooltipDrawer Instance = new();

    public void Draw(Gui gui, FormField field, Attribute attribute, string id, FormRenderContext context, Action next)
    {
        var tooltip = (TooltipAttribute)attribute;
        var text = context.Presented($"{id}/tooltip/text", gui.Pass, () =>
        {
            var resolved = PresentationMember.Text(field, tooltip.Text);
            return context.Translate?.Invoke(resolved) ?? resolved;
        });
        using (gui.Node(-1, -1, $"{id}/tooltip").ExpandWidth().Direction(Axis.Vertical).Enter())
        {
            next();
            gui.Tooltip(gui.CurrentNode, text);
        }
    }
}
