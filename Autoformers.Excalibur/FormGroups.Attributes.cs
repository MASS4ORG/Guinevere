namespace Autoformers;

static partial class FormGroups
{
    const float HeadingArrowWidth = 10f;
    const float HeadingGap = 2f;

    /// <summary>The width a heading needs in the label column to show its arrow and whole title.</summary>
    internal static float HeadingWidth(Gui gui, string title, FormStyle style) => HeadingArrowWidth + HeadingGap
        + gui.LayoutPlainText(title, size: gui.ResolvePart("form-group-title").GetLength("font-size") ?? style.FontSize)
            .Width;

    /// <summary>Draws fields in an attribute group with a stable heading and optional box background.</summary>
    internal static void DrawAttributeGroup(Gui gui, string title, string id, FormGroupKind kind, bool expanded,
        IReadOnlyList<FormField> fields, FormRenderContext context)
        => DrawAttributeGroup(gui, title, id, kind, expanded, fields, context,
            () =>
            {
                for (var i = 0; i < fields.Count; i++)
                {
                    gui.FormField(fields[i], $"{id}/f{i}", context);
                }
            });

    /// <summary>
    /// Draws a group's box. Horizontal, vertical and title groups are unframed like Odin's: no border, and a heading
    /// only for a title group or a horizontal group whose <see cref="FormGroupStyle.Title"/> is set. A horizontal
    /// group spaces its members by its gap and sets their label column from its label width; a vertical group pads
    /// its top and bottom; a title group draws its title, subtitle and line and can indent its members. Other kinds
    /// keep the bordered box and its label settings.
    /// </summary>
    internal static void DrawAttributeGroup(Gui gui, string title, string id, FormGroupKind kind, bool expanded,
        IReadOnlyList<FormField> fields, FormRenderContext context, Action drawContents, bool hasActions = false,
        FormGroupStyle? layout = null)
    {
        if (!hasActions && !AnyGroupFieldVisible(gui, id, fields, context))
        {
            return;
        }

        var style = new FormStyle(gui);
        var depth = style.Depth;
        layout ??= FormGroupStyle.Default;
        var framed = kind is not (FormGroupKind.Horizontal or FormGroupKind.Vertical or FormGroupKind.Title);
        using (GroupNode(gui, id, style, kind, layout).Enter())
        {
            if (framed)
            {
                DrawCompartment(gui, style, depth);
            }

            InitializeGroup(context, id, expanded);
            var controllerName = title;
            var untitled = kind is FormGroupKind.Horizontal or FormGroupKind.Vertical;
            title = ResolveGroupTitle(gui, context, layout.Title ?? (untitled ? string.Empty : title), id, kind,
                fields);
            var isOpen = DrawGroupHeading(gui, title, controllerName, id, kind, fields, context, style, layout);
            if (!isOpen)
            {
                return;
            }

            DrawGroupContents(gui, id, kind, depth, layout, drawContents);
        }
    }

    static void InitializeGroup(FormRenderContext context, string id, bool expanded)
    {
        if (context.InitializedGroups.Add(id) && !expanded)
        {
            context.Collapsed.Add(id);
        }
    }

    static string ResolveGroupTitle(Gui gui, FormRenderContext context, string title, string id,
        FormGroupKind kind, IReadOnlyList<FormField> fields)
    {
        if (fields.Count == 0)
        {
            return title;
        }
        if (kind == FormGroupKind.Toggle
            && fields.Select(static field => field.Attribute<ToggleGroupAttribute>()?.Title)
                .FirstOrDefault(static value => value is not null) is { } toggleTitle)
        {
            title = toggleTitle;
        }
        return GroupTitle(gui, context, title, id, fields[0]);
    }

    static bool AnyGroupFieldVisible(Gui gui, string id, IReadOnlyList<FormField> fields,
        FormRenderContext context)
    {
        if (fields.Count == 0)
        {
            return true;
        }

        for (var i = 0; i < fields.Count; i++)
        {
            if (context.IsVisible($"{id}/f{i}", fields[i], gui.Pass))
            {
                return true;
            }
        }

        return false;
    }

    static bool DrawGroupHeading(Gui gui, string title, string controllerName, string id, FormGroupKind kind,
        IReadOnlyList<FormField> fields, FormRenderContext context, FormStyle style, FormGroupStyle layout)
    {
        var isOpen = kind switch
        {
            FormGroupKind.Toggle => DrawToggleHeading(gui, controllerName, title, id, fields, context, layout),
            FormGroupKind.Foldout => Heading(gui, title, id, context.Collapsed, false, null),
            FormGroupKind.Title => DrawTitleHeading(gui, title, id, fields, context, layout),
            _ => DrawBoxHeading(gui, title, id, style, layout)
        };
        return isOpen;
    }

    /// <summary>Draws a group's members. A horizontal group overrides the label column of every row inside when its
    /// label width is positive, and spaces its members by a pixel gap; a title group indents them when asked.
    /// Otherwise the form's default stands.</summary>
    static void DrawGroupContents(Gui gui, string id, FormGroupKind kind, int depth, FormGroupStyle layout,
        Action drawContents)
    {
        var horizontal = kind == FormGroupKind.Horizontal;
        var labelWidth = horizontal ? layout.LabelWidth : 0f;
        var node = gui.StyledNode("form-group-values", id: $"{id}/body").ExpandWidth()
            .Direction(horizontal ? Axis.Horizontal : Axis.Vertical).Gap(horizontal ? PixelGap(layout.Gap) : 2f);
        if (kind == FormGroupKind.Title && layout.Indent)
        {
            node.Margin(0f, 0f, 0f, new FormStyle(gui).Indent);
        }

        using (node.Enter())
        {
            gui.CurrentNodeScope.Set(ControlStyles.Value<FormNestingDepth, int>(depth + 1));
            if (labelWidth > 0f)
            {
                gui.CurrentNodeScope.Set(
                    ControlStyles.Value<FormLabelColumn, LabelColumn>(new LabelColumn(Fixed: true)));
                gui.CurrentNodeScope.Set(ControlStyles.Value<FormLabelWidth, float>(labelWidth));
            }
            drawContents();
        }
    }

    /// <summary>Draws a toggle group's header, a fold arrow and the controller's checkbox.</summary>
    /// <returns>Whether the group's members are drawn: its controller is valid and the group is expanded.</returns>
    static bool DrawToggleHeading(Gui gui, string memberName, string title, string id, IReadOnlyList<FormField> fields,
        FormRenderContext context, FormGroupStyle layout)
    {
        context.ToggleSiblings(id[..id.LastIndexOf("/group", StringComparison.Ordinal)]).Add(id);
        if (gui.Pass == Pass.Pass2Render && context.ToggleGroupValues.TryGetValue(id, out var snapshot))
        {
            var open = DrawToggleControl(gui, title, id, snapshot.Value, snapshot.Controller, context, layout);
            return snapshot.Controller is not null && open;
        }

        var ownerField = fields.FirstOrDefault();
        if (ownerField is null)
        {
            return false;
        }

        try
        {
            var controllers = ownerField.Sources.Select(source =>
            {
                var member = FindToggleController(source.Target.GetType(), memberName);
                return member switch
                {
                    PropertyInfo property when property.PropertyType == typeof(bool) =>
                        FormField.ForMember(property, source.Target, source.Options),
                    FieldInfo field when field.FieldType == typeof(bool) =>
                        FormField.ForMember(field, source.Target, source.Options),
                    _ => throw new InvalidOperationException(
                        $"Toggle group controller '{memberName}' must be a boolean field or property.")
                };
            }).ToArray();
            var controller = FormField.Combine(controllers);
            var value = !controller.HasMixedValue && controller.GetValue() is true;
            var isOpen = DrawToggleControl(gui, title, id, value, controller, context, layout);
            context.ToggleGroupValues[id] = (value, controller);
            return isOpen;
        }
        catch (Exception exception)
        {
            ownerField.Options.Report(FormFailureKind.Condition, ownerField.Target, memberName, exception);
            context.ToggleGroupValues[id] = (false, null);
            return false;
        }
    }

    static bool DrawToggleControl(Gui gui, string memberName, string id, bool value, FormField? controller,
        FormRenderContext context, FormGroupStyle layout)
    {
        var style = new FormStyle(gui);
        var isOpen = !context.Collapsed.Contains(id);
        using (gui.Node(-1, style.RowHeight, $"{id}/head").ExpandWidth().Direction(Axis.Horizontal).Gap(4f)
                   .AlignContentY(0.5f).Enter())
        {
            using (gui.Node(14f, style.RowHeight, $"{id}/head/arrow").AlignContentX(0.5f).AlignContentY(0.5f).Enter())
            {
                if (gui.Pass == Pass.Pass2Render && gui.GetInteractable().OnClick())
                {
                    ToggleFold(context, id, layout);
                }

                FormControls.FoldArrow(gui, isOpen);
            }

            if (gui.Checkbox(ref value, memberName, mixed: controller?.HasMixedValue == true,
                    enabled: controller is not null && !controller.IsReadOnly, id: $"{id}/enabled")
                && controller is not null)
            {
                controller.SetValue(value);
            }
        }

        return isOpen;
    }

    /// <summary>Folds a toggle group; expanding it collapses the toggle groups beside it when its settings ask.
    /// </summary>
    static void ToggleFold(FormRenderContext context, string id, FormGroupStyle layout)
    {
        if (context.Collapsed.Add(id))
        {
            return;
        }

        context.Collapsed.Remove(id);
        if (layout.CollapseOthers)
        {
            foreach (var sibling in context.ToggleSiblings(id[..id.LastIndexOf("/group", StringComparison.Ordinal)]))
            {
                if (sibling != id)
                {
                    context.Collapsed.Add(sibling);
                }
            }
        }
    }

    static MemberInfo FindToggleController(Type type, string memberName)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
            | BindingFlags.DeclaredOnly;
        for (var current = type; current is not null; current = current.BaseType)
        {
            var candidates = current.GetMember(memberName, flags)
                .Where(static member => member is PropertyInfo or FieldInfo).ToArray();
            if (candidates.Length > 1)
            {
                throw new InvalidOperationException($"Toggle group controller '{memberName}' is ambiguous.");
            }

            if (candidates.Length == 1)
            {
                return candidates[0];
            }
        }

        throw new InvalidOperationException(
            $"Toggle group controller '{memberName}' must be a boolean field or property.");
    }

    /// <summary>Draws a box heading; an empty title, as an unnamed group has, draws none.</summary>
    static bool DrawBoxHeading(Gui gui, string title, string id, FormStyle style, FormGroupStyle layout)
    {
        if (!layout.ShowLabel || title.Length == 0)
        {
            return true;
        }

        using (gui.StyledNode("form-group-title", id: $"{id}/head").ExpandWidth()
                   .Height(style.RowHeight).AlignContentY(0.5f).AlignContentX(layout.CenterLabel ? 0.5f : 0f).Enter())
        {
            var titleStyle = gui.ResolvePart("form-group-title");
            gui.DrawText(title, titleStyle.GetLength("font-size") ?? style.FontSize,
                titleStyle.GetColor("color") ?? style.Ink, centerInRect: false);
        }

        return true;
    }

    static string GroupTitle(Gui gui, FormRenderContext context, string title, string id, FormField field)
    {
        if (title.Length < 2 || title[0] != '$')
        {
            return title;
        }

        if (gui.Pass == Pass.Pass2Render && context.GroupTitles.TryGetValue(id, out var snapshot))
        {
            return snapshot;
        }

        var name = title[1..];
        title = AgreedGroupTitle(field.Sources.Select(source => ReadGroupTitle(source, name)).ToArray(), title);
        context.GroupTitles[id] = title;
        return title;
    }

    /// <summary>The title shared by every source: a dash when the sources disagree, else the first non-blank title,
    /// or the fallback when none has text.</summary>
    internal static string AgreedGroupTitle(IReadOnlyList<string?> titles, string fallback)
    {
        if (titles.Count > 1
            && titles.Skip(1).Any(value => !string.Equals(value, titles[0], StringComparison.Ordinal)))
        {
            return "—";
        }

        return titles.FirstOrDefault(static value => !string.IsNullOrWhiteSpace(value)) ?? fallback;
    }

    static string? ReadGroupTitle(FormField field, string name)
    {
        try
        {
            var target = field.Target;
            var member = target.GetType().GetMember(name,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault();
            var value = member switch
            {
                PropertyInfo { GetMethod: not null } property => property.GetValue(target),
                FieldInfo info => info.GetValue(target),
                _ => throw new MissingMemberException(target.GetType().FullName, name)
            };
            return value?.ToString() is { Length: > 0 } text
                ? text
                : throw new InvalidOperationException($"Group title member '{name}' returned no text.");
        }
        catch (Exception exception)
        {
            field.Options.Report(FormFailureKind.Read, field.Target, name, exception);
            return null;
        }
    }

    /// <summary>
    /// A clickable fold heading: arrow and title in the label column with <paramref name="actions"/> beside it, or
    /// across the whole row when there are none.
    /// </summary>
    /// <returns>Whether the group is open.</returns>
    internal static bool Heading(Gui gui, string title, string id, ISet<string> collapsed, bool modified, Action? actions,
        bool showFoldout = true)
    {
        var style = new FormStyle(gui);
        var isOpen = !collapsed.Contains(id);

        using (gui.StyledNode("form-group-title", id: $"{id}/head").ExpandWidth().Height(style.RowHeight)
                   .Direction(Axis.Horizontal).Gap(6f).Enter())
        {
            FormControls.MarkModified(gui, modified);
            var label = gui.Node(-1, style.RowHeight, $"{id}/head/label");
            using ((actions is null ? label.ExpandWidth() : style.SizeLabel(label)).Direction(Axis.Horizontal)
                   .Gap(HeadingGap).AlignContentY(0.5f).Enter())
            {
                HeadingLabel(gui, title, id, collapsed, modified, showFoldout, isOpen, style);
            }

            if (actions is not null)
            {
                using (gui.Node(-1, style.RowHeight, $"{id}/head/actions").Expand().Direction(Axis.Horizontal).Gap(4f)
                           .AlignContentY(0.5f).Enter())
                {
                    actions();
                }
            }
        }

        return isOpen || !showFoldout;
    }

    static void HeadingLabel(Gui gui, string title, string id, ISet<string> collapsed, bool modified,
        bool showFoldout, bool isOpen, FormStyle style)
    {
        if (showFoldout && gui.Pass == Pass.Pass2Render && gui.GetInteractable().OnClick() && !collapsed.Add(id))
        {
            collapsed.Remove(id);
        }

        if (showFoldout)
        {
            using (gui.Node(HeadingArrowWidth, style.RowHeight, $"{id}/head/arrow").AlignContentX(0.5f)
                       .AlignContentY(0.5f).Enter())
            {
                FormControls.FoldArrow(gui, isOpen);
            }
        }

        var titleStyle = gui.ResolvePart("form-group-title");
        var titleInk = titleStyle.GetColor("color") ?? style.Ink;
        var text = gui.DrawText(title, titleStyle.GetLength("font-size") ?? style.FontSize, titleInk,
            centerInRect: false, effects: FormControls.Emphasis(modified, titleInk));
        FormControls.RevealWhenCut(gui, text, title, style);
    }
}
