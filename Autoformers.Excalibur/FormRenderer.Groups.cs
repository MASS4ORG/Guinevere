namespace Autoformers;

public static partial class FormRenderer
{
    static void DrawGroup(Gui gui, FormGroup group, IReadOnlyList<FormField> identityFields, string id,
        FormRenderContext context)
    {
        var groupId = GroupId(id, group);
        if (!ShownByRule(gui, group, groupId, context))
        {
            return;
        }

        if (group.Kind == FormGroupKind.Tab)
        {
            DrawTabSet(gui, group, groupId, context);
        }
        else if (group.Kind == FormGroupKind.Column)
        {
            DrawColumns(gui, group, identityFields, groupId, context);
        }
        else if (group.Kind == FormGroupKind.Button)
        {
            DrawActionRow(gui, group, identityFields, groupId, context);
        }
        else
        {
            DrawFieldGroup(gui, group, identityFields, groupId, context);
        }
    }

    /// <summary>Whether the group's <c>VisibleIf</c> member allows it, read once per frame; a rule that cannot be
    /// read hides the group and is reported.</summary>
    static bool ShownByRule(Gui gui, FormGroup group, string groupId, FormRenderContext context)
    {
        if (group.Style.VisibleIf is not { } rule || RuleOwner(group.Items) is not { } owner)
        {
            return true;
        }

        return context.Presented($"{groupId}/visibleIf", gui.Pass, () => PresentationMember.Flag(owner, rule));
    }

    /// <summary>The field that resolves a group's member reference: its first member, or an action's owner.</summary>
    static FormField? RuleOwner(IReadOnlyList<FormLayoutItem> items)
    {
        foreach (var item in items)
        {
            var owner = item.Field ?? item.Button?.Owner ?? (item.Group is { } group ? RuleOwner(group.Items) : null);
            if (owner is not null)
            {
                return owner;
            }
        }

        return null;
    }

    static void DrawColumns(Gui gui, FormGroup group, IReadOnlyList<FormField> identityFields, string groupId,
        FormRenderContext context)
    {
        using (gui.Node(-1, -1, groupId).ExpandWidth().Direction(Axis.Horizontal).Gap(4f).Enter())
        {
            for (var column = 0; column < group.Items.Count; column++)
            {
                using (gui.Node(-1, -1, $"{groupId}/c{column}").ExpandWidth().Direction(Axis.Vertical)
                           .Gap(2f).Enter())
                {
                    FitCellLabels(gui, group.Items[column]);
                    DrawLayout(gui, [group.Items[column]], identityFields, groupId, context);
                }
            }
        }
    }

    static void DrawActionRow(Gui gui, FormGroup group, IReadOnlyList<FormField> identityFields, string groupId,
        FormRenderContext context)
    {
        if (!HasVisibleActions(group.Items, groupId, context, gui.Pass))
        {
            return;
        }

        var look = group.Style;
        var row = gui.Node(-1, -1, groupId).ExpandWidth().Direction(Axis.Horizontal).Gap(4f);
        using ((look.Stretch ? row : row.AlignContentX(Math.Clamp(look.ButtonAlignment, 0f, 1f))).Enter())
        {
            gui.CurrentNodeScope.Set(ControlStyles.Value<FormButtonRow, ButtonRowLayout>(
                new ButtonRowLayout(look.ButtonHeight, look.IconAlignment, look.Stretch)));
            DrawLayout(gui, group.Items, identityFields, groupId, context);
        }
    }

    static void DrawFieldGroup(Gui gui, FormGroup group, IReadOnlyList<FormField> identityFields, string groupId,
        FormRenderContext context)
    {
        var members = Flatten(group.Items);
        var actionsVisible = HasVisibleActions(group.Items, groupId, context, gui.Pass);
        var hideWhenEmpty = group.Style.HideWhenEmpty;
        // A group with no fields has nothing else to show, so its hidden actions hide the whole group.
        if (hideWhenEmpty && members.Count == 0 && !actionsVisible)
        {
            return;
        }

        void Contents() => DrawLayout(gui, group.Items, members, groupId, context,
            group.Kind == FormGroupKind.Horizontal ? group.Style : null);

        FormGroups.DrawAttributeGroup(gui, group.Name, groupId, group.Kind, group.Expanded, members, context,
            Contents, actionsVisible || !hideWhenEmpty, group.Style);
    }

    /// <summary>Draws a horizontal group's members, each in its own cell sized by its own attribute. A member that is
    /// not drawn leaves no cell, and a fractional gap becomes a spacer between the cells that are.</summary>
    static void DrawRow(Gui gui, IReadOnlyList<FormLayoutItem> items, IReadOnlyList<FormField> identityFields,
        string id, FormRenderContext context, FormGroupStyle row)
    {
        var drawn = 0;
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            if (!ItemShown(gui, item, identityFields, id, context))
            {
                continue;
            }

            if (drawn++ > 0 && FormGroups.GapNode(gui, $"{id}/gap{index}", row.Gap) is { } gap)
            {
                using (gap.Enter())
                {
                }
            }

            using (FormGroups.CellNode(gui, $"{id}/cell{index}", item.Cell).Enter())
            {
                FitCellLabels(gui, item);
                DrawLayout(gui, [item], identityFields, id, context);
            }
        }
    }

    /// <summary>Whether a row member draws anything this frame, so an empty cell is not left behind.</summary>
    static bool ItemShown(Gui gui, FormLayoutItem item, IReadOnlyList<FormField> identityFields, string id,
        FormRenderContext context)
    {
        if (item.Field is { } field)
        {
            return context.IsVisible($"{id}/f{IndexOf(identityFields, field)}", field, gui.Pass);
        }

        if (item.Button is { } button)
        {
            return context.ButtonVisible(ButtonId(id, button), button, gui.Pass);
        }

        return item.Group is not { } group || GroupShown(gui, group, GroupId(id, group), context);
    }

    static bool GroupShown(Gui gui, FormGroup group, string groupId, FormRenderContext context)
    {
        if (!ShownByRule(gui, group, groupId, context))
        {
            return false;
        }

        if (group.Kind == FormGroupKind.Tab)
        {
            return VisiblePages(gui, group, groupId, context).Count > 0;
        }

        if (!group.Style.HideWhenEmpty || group.Kind == FormGroupKind.Column)
        {
            return true;
        }

        if (HasVisibleActions(group.Items, groupId, context, gui.Pass))
        {
            return true;
        }

        var members = Flatten(group.Items);
        return group.Kind != FormGroupKind.Button
            && members.Select((member, index) => context.IsVisible($"{groupId}/f{index}", member, gui.Pass))
                .Any(static visible => visible);
    }

    /// <summary>Whether an action in the layout is drawn this frame; a group of hidden actions stays hidden.</summary>
    static bool HasVisibleActions(IReadOnlyList<FormLayoutItem> items, string id, FormRenderContext context, Pass pass)
    {
        foreach (var item in items)
        {
            if (item.Button is { } button && context.ButtonVisible(ButtonId(id, button), button, pass))
            {
                return true;
            }

            if (item.Group is { } group && HasVisibleActions(group.Items, GroupId(id, group), context, pass))
            {
                return true;
            }
        }

        return false;
    }
}
