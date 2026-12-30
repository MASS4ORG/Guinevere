namespace Autoformers;

public static partial class FormControls
{
    /// <summary>Colors a button takes in place of the stylesheet's; null keeps the stylesheet's.</summary>
    internal readonly record struct ButtonColors(Color? Background = null, Color? Text = null, Color? Icon = null);

    /// <summary>
    /// Draws a field's inline buttons after its editor. A long button text is shortened before it pushes the editor
    /// away.
    /// </summary>
    internal static void DrawInlineButtons(Gui gui, FormField field, string id, FormRenderContext? context)
    {
        for (var index = 0; index < field.InlineButtons.Count; index++)
        {
            var button = field.InlineButtons[index];
            var buttonId = $"{id}/inline{index}";
            if (!(context?.ButtonVisible(buttonId, button, gui.Pass) ?? button.IsVisible))
            {
                continue;
            }

            var enabled = context?.ButtonEnabled(buttonId, button, gui.Pass) ?? button.IsEnabled;
            var colors = new ButtonColors(
                FormIcons.ResolveColor(gui, field, button.ButtonColor, $"{buttonId}/bg", context),
                FormIcons.ResolveColor(gui, field, button.TextColor, $"{buttonId}/text", context),
                FormIcons.ResolveColor(gui, field, button.IconColor, $"{buttonId}/icon", context));
            var label = context?.Translate?.Invoke(button.Label) ?? button.Label;
            if (TextButton(gui, label, buttonId,
                    enabled && !field.IsReadOnly && context?.IsReadOnly(id, field, gui.Pass) != true,
                    button.Icon, ButtonSize.Small, button.IconAlignment ?? IconAlignment.LeftOfText, 0f, false, colors,
                    new FormStyle(gui).SideWidth))
            {
                button.Invoke();
            }
        }
    }
}
