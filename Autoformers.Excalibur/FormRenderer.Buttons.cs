namespace Autoformers;

public static partial class FormRenderer
{
    static void DrawAction(Gui gui, Button button, string id, FormRenderContext context)
    {
        var buttonId = ButtonId(id, button);
        if (!context.ButtonVisible(buttonId, button, gui.Pass))
        {
            return;
        }

        DecorateButton(gui, button, buttonId, context, () => DrawButtonBody(gui, button, buttonId, context));
    }

    /// <summary>
    /// The button with its parameter editors framed by its <see cref="ButtonStyle"/>, then the last value the method
    /// returned. Its label reads a <c>$member</c> once per frame so both passes agree.
    /// </summary>
    static void DrawButtonBody(Gui gui, Button button, string buttonId, FormRenderContext context)
    {
        var enabled = context.ButtonEnabled(buttonId, button, gui.Pass);
        var label = context.Presented($"{buttonId}/label", gui.Pass, () => ButtonLabel(button, context.Translate));
        void Control() => DrawButtonControl(gui, button, label, buttonId, enabled, context);
        void Arguments()
        {
            for (var argument = 0; argument < button.Arguments.Count; argument++)
            {
                gui.FormField(button.Arguments[argument], $"{buttonId}/a{argument}", context);
            }
        }

        if (button.Arguments.Count == 0 || !button.DisplayParameters)
        {
            Control();
        }
        else if (button.Style == ButtonStyle.FoldoutButton)
        {
            DrawFoldoutButton(gui, button, buttonId, context, Arguments, Control);
        }
        else
        {
            DrawBoxedButton(gui, button, label, buttonId, context, Arguments, Control);
        }

        DrawButtonResult(gui, button, buttonId, context);
    }

    static string ButtonLabel(Button button, Func<string, string>? translate) =>
        button.Label.StartsWith('$') && button.Owner is { } owner ? PresentationMember.Text(owner, button.Label)
            : translate?.Invoke(button.Label) ?? button.Label;

    /// <summary>
    /// The parameters in a bordered box with the button below. A box has a fold heading with the label; a compact
    /// box has no heading and is always open.
    /// </summary>
    static void DrawBoxedButton(Gui gui, Button button, string label, string id, FormRenderContext context,
        Action arguments, Action control)
    {
        var style = new FormStyle(gui);
        var padding = style.CompartmentPadding;
        using (gui.Node(-1, -1, $"{id}/box").ExpandWidth().Direction(Axis.Vertical).Gap(2f)
                   .Padding(padding, padding, padding, padding).Enter())
        {
            FormGroups.DrawCompartment(gui, style, style.Depth);
            var open = true;
            if (button.Style == ButtonStyle.Box)
            {
                context.SeedFold($"{id}/fold", button.Expanded);
                open = FormGroups.Heading(gui, label, $"{id}/fold", context.Collapsed, false, null);
            }

            if (open)
            {
                arguments();
            }

            control();
        }
    }

    /// <summary>A toggle beside the button; the parameters fold open under the row, indented.</summary>
    static void DrawFoldoutButton(Gui gui, Button button, string id, FormRenderContext context, Action arguments,
        Action control)
    {
        var style = new FormStyle(gui);
        var foldId = $"{id}/fold";
        context.SeedFold(foldId, button.Expanded);
        var open = !context.Collapsed.Contains(foldId);
        using (gui.Node(-1, -1, $"{id}/foldout").ExpandWidth().Direction(Axis.Vertical).Gap(2f).Enter())
        {
            using (gui.Node(-1, -1, $"{id}/row").ExpandWidth().Direction(Axis.Horizontal).Gap(4f)
                       .AlignContentY(0.5f).Enter())
            {
                if (FormControls.SmallButton(gui, open ? style.CaretOpen : style.CaretClosed, $"{foldId}/toggle")
                    && !context.Collapsed.Add(foldId))
                {
                    context.Collapsed.Remove(foldId);
                }

                control();
            }

            if (open)
            {
                using (gui.Node(-1, -1, $"{id}/args").ExpandWidth().Direction(Axis.Vertical)
                           .Margin(0f, 0f, 0f, style.Indent).Enter())
                {
                    arguments();
                }
            }
        }
    }

    /// <summary>
    /// The button itself. Its own height, stretch, alignment and icon side win; the enclosing button group's apply
    /// where it defines none.
    /// </summary>
    static void DrawButtonControl(Gui gui, Button button, string label, string id, bool enabled,
        FormRenderContext context)
    {
        var row = new FormStyle(gui).ButtonRow;
        var clicked = false;
        void DrawButton() => clicked = FormControls.TextButton(gui, label, id, enabled, button.Icon, button.Size,
            button.IconAlignment ?? row.IconAlignment, button.Height > 0 ? button.Height : row.Height,
            button.Stretch ?? row.Stretch);

        void Tinted()
        {
            if (button.Tint is { } tint && button.TintOwner is { } owner)
            {
                GuiColorDrawer.DrawTint(gui, owner, tint, id, context, DrawButton);
            }
            else
            {
                DrawButton();
            }
        }

        if (button.Stretch == false)
        {
            using (gui.Node(-1, -1, $"{id}/align").ExpandWidth().Direction(Axis.Horizontal)
                       .AlignContentX(Math.Clamp(button.ButtonAlignment ?? 0.5f, 0f, 1f)).Enter())
            {
                Tinted();
            }
        }
        else
        {
            Tinted();
        }

        // The action checks its live rules again, so a disabled button never runs even when called directly.
        if (clicked && enabled)
        {
            button.Invoke();
        }
    }

    /// <summary>
    /// The last value the method returned, read-only under the button. The value is read once per frame, so a click
    /// that produces it shows from the next frame and both passes draw the same rows.
    /// </summary>
    static void DrawButtonResult(Gui gui, Button button, string id, FormRenderContext context)
    {
        if (button.ResultType is not { } type || button.Owner is not { } owner)
        {
            return;
        }

        var (has, value) = context.Presented($"{id}/result", gui.Pass, () => (button.HasResult, button.LastResult));
        if (!has)
        {
            return;
        }

        var field = new FormField("Result", type, owner.Target, () => value, _ => false, null,
            isReadOnly: true)
        { Options = owner.Options };
        gui.FormField(field, $"{id}/result", context);
    }
}
