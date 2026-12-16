namespace Autoformers;

/// <summary>Draws a <c>[Title]</c> heading, optional subtitle and separating line above the field or button.</summary>
sealed class TitleDrawer : IAttributeDrawer
{
    internal static readonly TitleDrawer Instance = new();

    /// <summary>Outermost, so the heading sits above every other decoration.</summary>
    public int Order => -100;

    public void Draw(Gui gui, FormField field, Attribute attribute, string id, FormRenderContext context, Action next)
    {
        var title = (TitleAttribute)attribute;
        // Resolved once per frame: the text sizes the nodes, so both passes must read the same.
        var text = context.Presented($"{id}/title/title", gui.Pass,
            () => Present(PresentationMember.Text(field, title.Title), context));
        var subtitle = title.Subtitle is { } source
            ? context.Presented($"{id}/title/sub", gui.Pass,
                () => Present(PresentationMember.Text(field, source), context))
            : null;

        using (gui.Node(-1, -1, $"{id}/title").ExpandWidth().Direction(Axis.Vertical).Gap(2f).Enter())
        {
            DrawHeading(gui, id, text, subtitle, title.TitleAlignment, title.HorizontalLine, title.Bold);
            next();
        }
    }

    /// <summary>Draws the title, optional subtitle and separating line into the current vertical node; shared by the
    /// <c>[Title]</c> decoration and the title group.</summary>
    internal static void DrawHeading(Gui gui, string id, string text, string? subtitle, TitleAlignments alignment,
        bool line, bool bold)
    {
        var style = new FormStyle(gui);
        var align = alignment switch
        {
            TitleAlignments.Centered => 0.5f,
            TitleAlignments.Right => 1f,
            _ => 0f,
        };

        if (alignment == TitleAlignments.Split)
        {
            DrawSplit(gui, style, id, text, subtitle, bold);
        }
        else
        {
            DrawLine(gui, $"{id}/title/text", text, style.RowHeight, style.FontSize + 1f, style.Ink, align,
                FormControls.Emphasis(bold, style.Ink));
            if (subtitle is not null)
            {
                DrawLine(gui, $"{id}/title/subtitle", subtitle, style.FontSize + 4f, style.FontSize - 1f,
                    style.InkDim, align, null);
            }
        }

        if (!line)
        {
            return;
        }

        using (gui.Node(-1, 1f, $"{id}/title/line").ExpandWidth().Enter())
        {
            if (gui.Pass == Pass.Pass2Render)
            {
                gui.DrawBackgroundRect(style.Divider);
            }
        }
    }

    static string Present(string text, FormRenderContext context) => context.Translate?.Invoke(text) ?? text;

    static void DrawLine(Gui gui, string id, string text, float height, float size, Color color, float align,
        TextEffects? effects)
    {
        using (gui.Node(-1, height, id).ExpandWidth().Direction(Axis.Horizontal).AlignContentX(align)
                   .AlignContentY(0.5f).Enter())
        {
            gui.DrawText(text, size, color, centerInRect: false, effects: effects);
        }
    }

    /// <summary>The title at the left edge and the subtitle at the right edge of one line.</summary>
    static void DrawSplit(Gui gui, FormStyle style, string id, string text, string? subtitle, bool bold)
    {
        using (gui.Node(-1, style.RowHeight, $"{id}/title/text").ExpandWidth().Direction(Axis.Horizontal).Gap(6f)
                   .AlignContentY(0.5f).Enter())
        {
            using (gui.Node(-1, style.RowHeight, $"{id}/title/text/left").ExpandWidth().AlignContentY(0.5f).Enter())
            {
                gui.DrawText(text, style.FontSize + 1f, style.Ink, centerInRect: false,
                    effects: FormControls.Emphasis(bold, style.Ink));
            }

            if (subtitle is null)
            {
                return;
            }

            using (gui.Node(-1, style.RowHeight, $"{id}/title/subtitle").AlignContentY(0.5f).Enter())
            {
                gui.DrawText(subtitle, style.FontSize - 1f, style.InkDim, centerInRect: false);
            }
        }
    }
}
