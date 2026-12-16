namespace Autoformers;

static partial class FormGroups
{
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
    /// Draws a group's box. A horizontal group is unframed like Odin's: no border, padding only when set, a heading
    /// only when its <see cref="FormGroupStyle.Title"/> is set, and members spaced by its gap. It takes its width,
    /// margins, padding, width bounds and label width from <paramref name="layout"/>; other kinds keep the bordered
    /// box and its label settings.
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
        var horizontal = kind == FormGroupKind.Horizontal;
        using (GroupNode(gui, id, style, horizontal, layout).Enter())
        {
            if (!horizontal)
            {
                DrawCompartment(gui, style, depth);
            }

            InitializeGroup(context, id, expanded);
            var controllerName = title;
            title = ResolveGroupTitle(gui, context, layout.Title ?? (horizontal ? string.Empty : title), id, kind,
                fields);
            var isOpen = DrawGroupHeading(gui, title, controllerName, id, kind, fields, context, style, layout);
            if (!isOpen)
            {
                return;
            }

            DrawGroupContents(gui, id, kind, depth, layout, drawContents);
        }
    }

    /// <summary>The group's box, not yet entered. A framed group pads by its compartment inset; a horizontal group
    /// takes its width, bounds, margins and padding from <paramref name="layout"/>, in the same units.</summary>
    static LayoutNode GroupNode(Gui gui, string id, FormStyle style, bool horizontal, FormGroupStyle layout)
    {
        var node = gui.Node(-1, -1, $"{id}/group").Direction(Axis.Vertical).Gap(2f);
        if (!horizontal)
        {
            var inset = style.CompartmentPadding;
            return node.Width(Size.Expand()).MinWidth(null).MaxWidth(null).Margin(0f, default, 0f, default)
                .Padding(inset, inset, inset, inset);
        }

        return node.Width(layout.Width > 0f ? GroupSize(layout.Width) : Size.Expand())
            .MinWidth(GroupBound(layout.MinWidth)).MaxWidth(GroupBound(layout.MaxWidth))
            .Margin(0f, GroupSize(layout.MarginRight), 0f, GroupSize(layout.MarginLeft))
            .Padding(0f, GroupSize(layout.PaddingRight), 0f, GroupSize(layout.PaddingLeft));
    }

    /// <summary>Reads an Odin-style size: 0 is unset, 0 to 1 is a fraction of the parent, larger values are pixels.
    /// </summary>
    static Size GroupSize(float value) =>
        value <= 0f ? default : value <= 1f ? Size.Percentage(value) : Size.Pixels(value);

    /// <summary>Reads an optional bound: 0 sets none, otherwise the same units as <see cref="GroupSize"/>.</summary>
    static Size? GroupBound(float value) => value > 0f ? GroupSize(value) : null;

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
            FormGroupKind.Tab => DrawTabHeading(gui, title, id, context),
            FormGroupKind.Toggle => DrawToggleHeading(gui, controllerName, title, id, fields, context),
            FormGroupKind.Foldout => Heading(gui, title, id, context.Collapsed, false, null),
            _ => DrawBoxHeading(gui, title, id, style, layout)
        };
        return isOpen;
    }

    /// <summary>Draws a group's members. A horizontal group spaces them by its gap and overrides the label column of
    /// every row inside when its label width is positive; otherwise the form's default stands.</summary>
    static void DrawGroupContents(Gui gui, string id, FormGroupKind kind, int depth, FormGroupStyle layout,
        Action drawContents)
    {
        var horizontal = kind == FormGroupKind.Horizontal;
        var labelWidth = horizontal ? layout.LabelWidth : 0f;
        using (gui.StyledNode("form-group-values", id: $"{id}/body").ExpandWidth()
                   .Direction(horizontal ? Axis.Horizontal : Axis.Vertical).Gap(horizontal ? layout.Gap : 2f).Enter())
        {
            gui.CurrentNodeScope.Set(ControlStyles.Value<FormNestingDepth, int>(depth + 1));
            if (labelWidth > 0f)
            {
                gui.CurrentNodeScope.Set(ControlStyles.Value<FormLabelWidth, float>(labelWidth));
            }
            drawContents();
        }
    }

    static bool DrawTabHeading(Gui gui, string title, string id, FormRenderContext context)
    {
        var separator = title.IndexOf('/');
        var set = separator < 0 ? title : title[..separator];
        var tab = separator < 0 ? title : title[(separator + 1)..];
        var parent = id[..id.LastIndexOf("/group", StringComparison.Ordinal)];
        var stateId = $"{parent}/tabs/{set}";
        var active = context.TabSelected(stateId, tab, gui.Pass);
        var style = new FormStyle(gui);
        using (gui.StyledNode("form-group-title", id: $"{id}/head").ExpandWidth().Height(style.RowHeight)
                   .AlignContentY(0.5f).Enter())
        {
            var interactable = gui.GetInteractable();
            var hot = interactable.OnHover();
            if (gui.Pass == Pass.Pass2Render && hot && interactable.OnClick())
            {
                context.SelectedTabs[stateId] = tab;
            }

            var titleStyle = gui.ResolvePart("form-group-title");
            gui.DrawText($"{set}: {tab}", titleStyle.GetLength("font-size") ?? style.FontSize,
                hot || active ? style.Accent : titleStyle.GetColor("color") ?? style.Ink, centerInRect: false);
        }

        return active;
    }

    static bool DrawToggleHeading(Gui gui, string memberName, string title, string id, IReadOnlyList<FormField> fields,
        FormRenderContext context)
    {
        if (gui.Pass == Pass.Pass2Render && context.ToggleGroupValues.TryGetValue(id, out var snapshot))
        {
            DrawToggleControl(gui, title, id, snapshot.Value, snapshot.Controller);
            return snapshot.Controller is not null;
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
            DrawToggleControl(gui, title, id, value, controller);
            context.ToggleGroupValues[id] = (value, controller);
            return true;
        }
        catch (Exception exception)
        {
            ownerField.Options.Report(FormFailureKind.Condition, ownerField.Target, memberName, exception);
            context.ToggleGroupValues[id] = (false, null);
            return false;
        }
    }

    static void DrawToggleControl(Gui gui, string memberName, string id, bool value, FormField? controller)
    {
        using (gui.Node(-1, new FormStyle(gui).RowHeight, $"{id}/head").ExpandWidth().Enter())
        {
            if (gui.Checkbox(ref value, memberName, mixed: controller?.HasMixedValue == true,
                    enabled: controller is not null && !controller.IsReadOnly, id: $"{id}/enabled")
                && controller is not null)
            {
                controller.SetValue(value);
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

    /// <summary>A clickable fold heading: arrow and title in the label column, optional actions beside it.</summary>
    /// <returns>Whether the group is open.</returns>
    static bool Heading(Gui gui, string title, string id, ISet<string> collapsed, bool modified, Action? actions,
        bool showFoldout = true)
    {
        var style = new FormStyle(gui);
        var isOpen = !collapsed.Contains(id);

        using (gui.StyledNode("form-group-title", id: $"{id}/head").ExpandWidth().Height(style.RowHeight)
                   .Direction(Axis.Horizontal).Gap(6f).Enter())
        {
            FormControls.MarkModified(gui, modified);
            HeadingLabel(gui, title, id, collapsed, modified, showFoldout, isOpen, style);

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
        using (gui.Node(style.LabelWidth, style.RowHeight, $"{id}/head/label").Direction(Axis.Horizontal).Gap(2f)
                   .AlignContentY(0.5f).Enter())
        {
            if (showFoldout && gui.Pass == Pass.Pass2Render && gui.GetInteractable().OnClick() && !collapsed.Add(id))
            {
                collapsed.Remove(id);
            }
            if (showFoldout)
            {
                using (gui.Node(10f, style.RowHeight, $"{id}/head/arrow").AlignContentX(0.5f)
                           .AlignContentY(0.5f).Enter())
                {
                    FormControls.FoldArrow(gui, isOpen);
                }
            }
            var titleStyle = gui.ResolvePart("form-group-title");
            var titleInk = titleStyle.GetColor("color") ?? style.Ink;
            gui.DrawText(title, titleStyle.GetLength("font-size") ?? style.FontSize, titleInk,
                centerInRect: false, effects: FormControls.Emphasis(modified, titleInk));
        }
    }
}
