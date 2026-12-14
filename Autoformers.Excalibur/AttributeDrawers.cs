namespace Autoformers;

/// <summary>Draws a <c>[Title]</c> heading, optional subtitle and separating line above the field.</summary>
sealed class TitleDrawer : IAttributeDrawer
{
    internal static readonly TitleDrawer Instance = new();

    /// <summary>Outermost, so the heading sits above every other decoration.</summary>
    public int Order => -100;

    public void Draw(Gui gui, FormField field, Attribute attribute, string id, FormRenderContext context, Action next)
    {
        var title = (TitleAttribute)attribute;
        var style = new FormStyle(gui);

        using (gui.Node(-1, -1, $"{id}/title").ExpandWidth().Direction(Axis.Vertical).Gap(2f).Enter())
        {
            using (gui.Node(-1, style.RowHeight, $"{id}/title/text").ExpandWidth().AlignContentY(0.5f).Enter())
            {
                gui.DrawText(title.Title, style.FontSize + 1f, style.Ink, centerInRect: false,
                    effects: FormControls.Emphasis(title.Bold, style.Ink));
            }

            if (title.Subtitle is { } subtitle)
            {
                using (gui.Node(-1, style.FontSize + 4f, $"{id}/title/subtitle").ExpandWidth().Enter())
                {
                    gui.DrawText(subtitle, style.FontSize - 1f, style.InkDim, centerInRect: false);
                }
            }

            if (title.HorizontalLine)
            {
                using (gui.Node(-1, 1f, $"{id}/title/line").ExpandWidth().Enter())
                {
                    if (gui.Pass == Pass.Pass2Render)
                    {
                        gui.DrawBackgroundRect(style.Divider);
                    }
                }
            }

            next();
        }
    }
}

/// <summary>Draws an error under a <c>[Required]</c> field while its value is missing.</summary>
sealed class RequiredDrawer : IAttributeDrawer
{
    internal static readonly RequiredDrawer Instance = new();

    /// <summary>Innermost, so the error sits directly under the field it is about.</summary>
    public int Order => 100;

    public void Draw(Gui gui, FormField field, Attribute attribute, string id, FormRenderContext context, Action next)
    {
        using (gui.Node(-1, -1, $"{id}/required").ExpandWidth().Direction(Axis.Vertical).Gap(2f).Enter())
        {
            next();
            if (!context.RequiredMissing(id, field, gui.Pass))
            {
                return;
            }

            var style = new FormStyle(gui);
            using (gui.Node(-1, style.RowHeight, $"{id}/required/error").ExpandWidth().Padding(0f, 6f, 0f, 6f)
                       .AlignContentY(0.5f).Enter())
            {
                var negative = style.Negative;
                if (gui.Pass == Pass.Pass2Render)
                {
                    gui.DrawBackgroundRect(Color.FromArgb(40, negative.R, negative.G, negative.B), 3f);
                }

                gui.DrawText(Message(field, (RequiredAttribute)attribute), style.FontSize, negative,
                    centerInRect: false);
            }
        }
    }

    /// <summary>Null, an empty string or an empty collection.</summary>
    internal static bool IsMissing(object? value) => value switch
    {
        null => true,
        string text => text.Length == 0,
        System.Collections.ICollection collection => collection.Count == 0,
        _ => false,
    };

    internal static string Message(FormField field, RequiredAttribute required) =>
        required.Message ?? $"{field.Label} is required";
}

/// <summary>Shows localized validation feedback below the field without rejecting its edits.</summary>
sealed class ValidateInputDrawer : IAttributeDrawer
{
    internal static readonly ValidateInputDrawer Instance = new();

    public int Order => 110;

    public void Draw(Gui gui, FormField field, Attribute attribute, string id, FormRenderContext context, Action next) =>
        DrawResults(gui, field, id, context, next);

    internal static void DrawResults(Gui gui, FormField field, string id, FormRenderContext context, Action next)
    {
        using (gui.Node(-1, -1, $"{id}/validate-input").ExpandWidth().Direction(Axis.Vertical).Gap(2f).Enter())
        {
            next();
            var results = context.ValidationResults(id, field, gui.Pass);
            if (results.Count == 0)
            {
                return;
            }

            var style = new FormStyle(gui);
            for (var index = 0; index < results.Count; index++)
            {
                var result = results[index];
                var severity = SeverityColor(gui, result.Severity);
                using (gui.Node(-1, style.RowHeight, $"{id}/validate-input/error/{index}")
                           .ExpandWidth().Padding(0f, 6f, 0f, 6f).AlignContentY(0.5f).Enter())
                {
                    if (gui.Pass == Pass.Pass2Render)
                    {
                        gui.DrawBackgroundRect(Color.FromArgb(40, severity.R, severity.G, severity.B), 3f);
                    }

                    gui.DrawText(Message(result.Message, context), style.FontSize, severity, centerInRect: false);
                }
            }
        }
    }

    internal static string Message(string message, FormRenderContext context) =>
        context.Translate?.Invoke(message) ?? message;

    internal static Color SeverityColor(Gui gui, ValidationSeverity severity) =>
        ExcaliburStyles.TokenColor(gui, severity switch
        {
            ValidationSeverity.Information => "text",
            ValidationSeverity.Warning => "warning",
            ValidationSeverity.Error => "negative",
            _ => "negative",
        });
}

/// <summary>
/// Tints a <c>[GUIColor]</c> field: its text takes the color and its surfaces blend toward it. The tint is set on
/// the field's style scope, so nested content inherits it.
/// </summary>
sealed class GuiColorDrawer : IAttributeDrawer
{
    internal static readonly GuiColorDrawer Instance = new();

    /// <summary>Inside the title, around everything else.</summary>
    public int Order => -50;

    public void Draw(Gui gui, FormField field, Attribute attribute, string id, FormRenderContext context, Action next)
    {
        var tint = (GuiColorAttribute)attribute;
        var color = Color.FromArgb(Channel(tint.A), Channel(tint.R), Channel(tint.G), Channel(tint.B));
        if (tint.Reference is { } reference && PresentationMember.TryRead(field, reference, out var resolved))
        {
            color = resolved switch
            {
                Color value => value,
                System.Drawing.Color value => Color.FromArgb(value.A, value.R, value.G, value.B),
                _ => color,
            };
            if (resolved is not Color and not System.Drawing.Color)
            {
                field.Options.FailureReporter?.Invoke(new FormFailure(FormFailureKind.Presentation, field.Target,
                    field.Name, new InvalidOperationException($"Color member '{reference}' must return a color.")));
            }
        }

        // Read from the parent: the node keeps its scope across both passes, so reading inside would blend twice.
        var surface = new FormStyle(gui).Field;
        using (gui.Node(-1, -1, $"{id}/tint").ExpandWidth().Direction(Axis.Vertical).Enter())
        {
            var tinted = Blend(surface, color, 0.25f);
            gui.SetStyleToken("text", color);
            gui.SetStyleToken("surface", tinted);
            next();
        }
    }

    static int Channel(float value) => (int)MathF.Round(Math.Clamp(value, 0f, 1f) * 255f);

    internal static Color Blend(Color from, Color to, float amount) => Color.FromArgb(
        Mix(from.A, to.A, amount), Mix(from.R, to.R, amount), Mix(from.G, to.G, amount), Mix(from.B, to.B, amount));

    static int Mix(byte from, byte to, float amount) => (int)MathF.Round(from + (to - from) * amount);
}
