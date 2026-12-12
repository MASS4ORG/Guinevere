namespace Autoformers;

/// <summary>Draws an information, warning, or error callout above its field.</summary>
sealed class InfoBoxDrawer : IAttributeDrawer
{
    internal static readonly InfoBoxDrawer Instance = new();

    public int Order => -90;

    public void Draw(Gui gui, FormField field, Attribute attribute, string id, FormRenderContext context, Action next)
    {
        var info = (InfoBoxAttribute)attribute;
        var style = new FormStyle(gui);
        var color = SeverityColor(gui, info.Type);

        using (gui.Node(-1, -1, $"{id}/info").ExpandWidth().Direction(Axis.Vertical).Gap(4f).Enter())
        {
            using (gui.Node(-1, -1, $"{id}/info/message").ExpandWidth().Padding(8f).Enter())
            {
                if (gui.Pass == Pass.Pass2Render)
                {
                    gui.DrawBackgroundRect(Color.FromArgb(32, color.R, color.G, color.B), 4f);
                    gui.DrawRect(new Rect(gui.CurrentNode.Rect.X, gui.CurrentNode.Rect.Y, 3f,
                        gui.CurrentNode.Rect.H), color);
                }

                gui.SetTextColor(color);
                gui.WrappedLabel(Message(info, context), style.FontSize, copyable: false, id: $"{id}/info/text");
            }

            next();
        }
    }

    internal static string Message(InfoBoxAttribute info, FormRenderContext context) =>
        context.Translate?.Invoke(info.Message) ?? info.Message;

    internal static Color SeverityColor(Gui gui, InfoBoxType type) => ExcaliburStyles.TokenColor(gui, type switch
    {
        InfoBoxType.Warning => "warning",
        InfoBoxType.Error => "negative",
        _ => "info",
    });
}
