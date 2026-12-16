namespace Autoformers;

/// <summary>Adds fixed vertical space above and below a field without changing its editor.</summary>
sealed class PropertySpaceDrawer : IAttributeDrawer
{
    internal static readonly PropertySpaceDrawer Instance = new();

    public int Order => -120;

    public void Draw(Gui gui, FormField field, Attribute attribute, string id, FormRenderContext context, Action next)
    {
        var space = (PropertySpaceAttribute)attribute;
        if (Math.Abs(space.SpaceBefore) < 0.001f && Math.Abs(space.SpaceAfter) < 0.001f)
        {
            next();
            return;
        }

        using (gui.Node(-1, -1, $"{id}/space").ExpandWidth().Direction(Axis.Vertical)
                   .Margin(Math.Min(0f, space.SpaceBefore), 0f, Math.Min(0f, space.SpaceAfter), 0f).Enter())
        {
            if (space.SpaceBefore > 0f)
            {
                using (gui.Node(-1, space.SpaceBefore, $"{id}/space/before").ExpandWidth().Enter())
                {
                }
            }

            next();

            if (space.SpaceAfter > 0f)
            {
                using (gui.Node(-1, space.SpaceAfter, $"{id}/space/after").ExpandWidth().Enter())
                {
                }
            }
        }
    }
}
