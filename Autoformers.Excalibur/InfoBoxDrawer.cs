namespace Autoformers;

/// <summary>Draws an information, warning, error or plain callout above its field or button.</summary>
sealed class InfoBoxDrawer : IAttributeDrawer
{
    internal static readonly InfoBoxDrawer Instance = new();

    public int Order => -90;

    public void Draw(Gui gui, FormField field, Attribute attribute, string id, FormRenderContext context, Action next)
    {
        var info = (InfoBoxAttribute)attribute;
        if (info.VisibleIfMemberName is { Length: > 0 } condition
            && !context.PresentationCondition($"{id}/info/{condition}", gui.Pass,
                () => PresentationMember.Flag(field, condition)))
        {
            next();
            return;
        }
        var style = new FormStyle(gui);
        var plain = info.Type == InfoBoxType.None;
        var color = SeverityColor(gui, info.Type);
        var icon = DefaultIcon(info);
        var iconColor = FormIcons.ResolveColor(gui, field, info.IconColor, $"{id}/info", context);

        using (gui.Node(-1, -1, $"{id}/info").ExpandWidth().Direction(Axis.Vertical).Gap(4f).Enter())
        {
            using (gui.Node(-1, -1, $"{id}/info/message").ExpandWidth().Direction(Axis.Horizontal).Gap(6f)
                       .Padding(8f).Enter())
            {
                if (gui.Pass == Pass.Pass2Render)
                {
                    DrawSurface(gui, style, color, plain);
                }

                gui.SetTextColor(color);
                if (!string.IsNullOrEmpty(icon))
                {
                    using (gui.Node(style.FontSize + 2f, style.FontSize + 4f, $"{id}/info/icon")
                               .AlignContentX(0.5f).AlignContentY(0.5f).Enter())
                    {
                        gui.DrawText(icon, style.FontSize, iconColor ?? color);
                    }
                }

                // The text sets the callout's height, so both passes must lay out the same text.
                var text = context.Presented($"{id}/info/text", gui.Pass,
                    () => PresentationMember.Text(field, info.Message));
                gui.WrappedLabel(Message(text, context), style.FontSize, copyable: false, id: $"{id}/info/text");
            }

            next();
        }
    }

    static void DrawSurface(Gui gui, FormStyle style, Color color, bool plain)
    {
        if (plain)
        {
            gui.DrawBackgroundRect(style.Field, 4f);
            return;
        }

        gui.DrawBackgroundRect(Color.FromArgb(32, color.R, color.G, color.B), 4f);
        gui.DrawRect(new Rect(gui.CurrentNode.Rect.X, gui.CurrentNode.Rect.Y, 3f, gui.CurrentNode.Rect.H), color);
    }

    /// <summary>The attribute's glyph; its severity's glyph when unset, none for a plain box or an empty glyph.</summary>
    internal static string? DefaultIcon(InfoBoxAttribute info) => info.Icon ?? info.Type switch
    {
        InfoBoxType.Info => WidgetIcons.CircleInfo,
        InfoBoxType.Warning => WidgetIcons.TriangleExclamation,
        InfoBoxType.Error => WidgetIcons.CircleXmark,
        _ => null,
    };

    internal static string Message(string text, FormRenderContext context) =>
        context.Translate?.Invoke(text) ?? text;

    internal static Color SeverityColor(Gui gui, InfoBoxType type) => ExcaliburStyles.TokenColor(gui, type switch
    {
        InfoBoxType.Warning => "warning",
        InfoBoxType.Error => "negative",
        InfoBoxType.None => "text",
        _ => "info",
    });
}
