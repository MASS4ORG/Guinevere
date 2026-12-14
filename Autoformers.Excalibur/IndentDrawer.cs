namespace Autoformers;

/// <summary>Indents a field row while preserving its normal decorator chain.</summary>
sealed class IndentDrawer : IAttributeDrawer
{
    internal static readonly IndentDrawer Instance = new();
    public int Order => -130;

    public void Draw(Gui gui, FormField field, Attribute attribute, string id, FormRenderContext context, Action next)
    {
        var amount = Math.Max(0f, ((IndentAttribute)attribute).Amount);
        using (gui.Node(-1, -1, $"{id}/indent").ExpandWidth().Margin(0f, 0f, 0f, amount).Enter())
        {
            next();
        }
    }
}
