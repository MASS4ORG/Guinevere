namespace Autoformers;

/// <summary>Foldable groups: collections of entries and nested objects, drawn with the same field drawers.</summary>
static class FormGroups
{
    static readonly ListDrawerSettingsAttribute DefaultListSettings = new();

    /// <summary>Keeps entry drags apart from every other drag payload in the frame.</summary>
    static readonly DragDropTag EntryTag = new("autoformers.entry");

    /// <summary>A dragged entry: the collection it belongs to and its index there.</summary>
    sealed record EntryDrag(string CollectionId, int Index);

    /// <summary>The slice of a collection on screen: the page, how many pages, and the entry range.</summary>
    internal readonly record struct PageView(int Page, int Count, int Start, int End);

    /// <summary>
    /// A list, array or dictionary as a foldable group of rows: entry count, page controls and an add button in
    /// the heading; a drag handle and a remove button per entry when the collection allows them. List entries
    /// hide their index labels unless <c>[ListDrawerSettings(ShowIndexLabels = true)]</c>; dictionary keys stay.
    /// </summary>
    internal static void DrawCollection(Gui gui, FormField field, CollectionField collection, string id,
        FormRenderContext context)
    {
        var settings = field.Attribute<ListDrawerSettingsAttribute>() ?? DefaultListSettings;
        var entries = collection.Entries();
        var view = Paging(entries.Count, settings, context.Pages, id);
        var isOpen = Heading(gui, collection.Label, id, context.Collapsed, context.Modified(field),
            actions: () => HeaderActions(gui, collection, entries.Count, view, settings, id, context),
            showFoldout: settings.ShowFoldout);
        if (!isOpen)
        {
            return;
        }

        DrawCollectionEntries(gui, field, collection, id, context, settings, entries, view);
    }

    static void DrawCollectionEntries(Gui gui, FormField field, CollectionField collection, string id,
        FormRenderContext context, ListDrawerSettingsAttribute settings, IReadOnlyList<FormField> entries,
        PageView view)
    {
        var draggable = settings.DraggableItems && collection.CanReorder;
        var hideLabels = !settings.ShowIndexLabels && string.IsNullOrEmpty(settings.ListElementLabelName)
                         && !collection.IsDictionary;
        for (var i = view.Start; i < view.End; i++)
        {
            if (!string.IsNullOrWhiteSpace(settings.ListElementLabelName))
            {
                ApplyElementLabel(gui, field, entries[i], settings.ListElementLabelName);
            }

            if (DrawEntry(gui, collection, entries[i], i, id, context, draggable, hideLabels, settings))
            {
                return;
            }
        }
    }

    static void ApplyElementLabel(Gui gui, FormField collection, FormField entry, string memberName)
    {
        try
        {
            entry.Label = ElementLabel(entry.GetValue(), memberName);
        }
        catch (Exception exception)
        {
            if (gui.Pass == Pass.Pass1Build)
            {
                collection.Options.Report(FormFailureKind.Read, entry.GetValue() ?? collection.Target, memberName,
                    exception);
            }
        }
    }

    /// <summary>The text an element shows for its label member, read from a non-null element and never blank.</summary>
    internal static string ElementLabel(object? element, string memberName)
    {
        if (element is null)
        {
            throw new InvalidOperationException(
                $"List element label member '{memberName}' cannot be read from a null element.");
        }

        var label = ReadLabelMember(ElementLabelMember(element.GetType(), memberName), element, memberName);
        return label?.ToString() is { Length: > 0 } text
            ? text
            : throw new InvalidOperationException($"List element label member '{memberName}' returned no text.");
    }

    static MemberInfo ElementLabelMember(Type type, string memberName)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var members = type.GetMember(memberName, flags)
            .Where(static member => member is PropertyInfo or FieldInfo).ToArray();
        return members.Length == 1 ? members[0] : throw new MissingMemberException(type.FullName, memberName);
    }

    static object? ReadLabelMember(MemberInfo member, object element, string memberName) => member switch
    {
        PropertyInfo { GetMethod: not null } property when property.GetIndexParameters().Length == 0 =>
            property.GetValue(element),
        FieldInfo field => field.GetValue(element),
        _ => throw new InvalidOperationException(
            $"List element label member '{memberName}' must be a readable, non-indexed property or field.")
    };

    /// <summary>The page to show, clamped to the pages that exist; one page holding everything without paging.</summary>
    internal static PageView Paging(int count, ListDrawerSettingsAttribute settings, IDictionary<string, int> pages,
        string id)
    {
        if (!settings.ShowPaging)
        {
            return new PageView(0, 1, 0, count);
        }

        var size = Math.Max(1, settings.NumberOfItemsPerPage);
        var pageCount = Math.Max(1, (count + size - 1) / size);
        var page = Math.Clamp(pages.TryGetValue(id, out var stored) ? stored : 0, 0, pageCount - 1);
        return new PageView(page, pageCount, page * size, Math.Min(count, (page + 1) * size));
    }

    static void HeaderActions(Gui gui, CollectionField collection, int count, PageView view,
        ListDrawerSettingsAttribute settings, string id, FormRenderContext context)
    {
        if (settings.ShowItemCount)
        {
            HeaderText(gui, $"{count}", $"{id}/count");
        }
        if (view.Count > 1)
        {
            PageControls(gui, view, id, context.Pages);
        }

        // A new entry lands at the end, so follow it to the last page.
        if (!settings.HideAddButton && collection.CanResize
            && FormControls.SmallButton(gui, "+", $"{id}/add") && collection.Add())
        {
            context.Pages[id] = count / Math.Max(1, settings.NumberOfItemsPerPage);
        }
    }

    /// <summary>Previous and next buttons around "page/pages"; each click turns one page.</summary>
    static void PageControls(Gui gui, PageView view, string id, IDictionary<string, int> pages)
    {
        if (FormControls.SmallButton(gui, "<", $"{id}/prev") && view.Page > 0)
        {
            pages[id] = view.Page - 1;
        }

        HeaderText(gui, $"{view.Page + 1}/{view.Count}", $"{id}/page");
        if (FormControls.SmallButton(gui, ">", $"{id}/next") && view.Page < view.Count - 1)
        {
            pages[id] = view.Page + 1;
        }
    }

    static void HeaderText(Gui gui, string text, string id)
    {
        var style = new FormStyle(gui);
        using (gui.Node(style.FontSize * (text.Length * 0.6f + 1f), style.RowHeight, id).AlignContentY(0.5f).Enter())
        {
            gui.DrawText(text, style.FontSize - 1f, style.InkDim);
        }
    }

    /// <summary>One entry row: optional drag handle, the entry's own drawer, optional remove button.</summary>
    /// <returns>True when the entry was removed, which shifts every later entry, so the rest of this frame's
    /// rows no longer address what they were built for.</returns>
    static bool DrawEntry(Gui gui, CollectionField collection, FormField entry, int index, string id,
        FormRenderContext context, bool draggable, bool hideLabel, ListDrawerSettingsAttribute settings)
    {
        var entryId = $"{id}/entry{index}";
        using (gui.Node(-1, -1, entryId).ExpandWidth().Direction(Axis.Horizontal).Gap(4f).Enter())
        {
            if (draggable)
            {
                DragHandle(gui, new EntryDrag(id, index), $"{entryId}/handle");
            }

            using (gui.Node(-1, -1, $"{entryId}/slot").Expand().Direction(Axis.Vertical).Enter())
            {
                FormRenderer.FormEntry(gui, entry, entryId, context, hideLabel);
            }

            if (draggable)
            {
                AcceptDrop(gui, collection, id, index);
            }

            if (settings.HideRemoveButton || !collection.CanResize
                || !FormControls.SmallButton(gui, "-", $"{entryId}/remove"))
            {
                return false;
            }

            collection.RemoveAt(index);
            return true;
        }
    }

    /// <summary>A grip that starts dragging its entry; drawn as three short bars.</summary>
    static void DragHandle(Gui gui, EntryDrag payload, string id)
    {
        var style = new FormStyle(gui);
        using (gui.Node(style.FontSize, style.RowHeight, id).Enter())
        {
            gui.DragSource(id, payload, tag: EntryTag, keyboard: false);
            if (gui.Pass != Pass.Pass2Render)
            {
                return;
            }

            var rect = gui.CurrentNode.Rect;
            var width = rect.W * 0.6f;
            for (var bar = -1; bar <= 1; bar++)
            {
                gui.DrawRect(new Rect(rect.X + (rect.W - width) / 2f, rect.Y + rect.H / 2f + bar * 3.5f - 0.75f, width,
                    1.5f), style.InkDim);
            }
        }
    }

    /// <summary>Makes the current entry row accept another entry of the same collection, moving it here once.</summary>
    static void AcceptDrop(Gui gui, CollectionField collection, string id, int index)
    {
        var drop = gui.DropTarget<EntryDrag>($"{id}/entry{index}/drop", EntryTag,
            drag => drag.CollectionId == id && drag.Index != index, keyboard: false);

        if (drop.IsAccepted)
        {
            gui.DrawDropIndicator(drop.State, style: ExcaliburStyles.DroppableArea(gui));
        }

        if (drop.IsDropped)
        {
            collection.Move(drop.Payload!.Index, index);
        }
    }

    /// <summary>
    /// A nested object as a compartment: a bordered panel holding a fold heading and, when open, the object's own
    /// members indented below it. Panels alternate their fill with nesting depth so boxes inside boxes stay
    /// distinct. The form inherits the field's options, so null rules, failure reporting and read-only state carry
    /// through; a struct is written back to its owner after each edit, since the form edits a boxed copy.
    /// </summary>
    internal static void DrawNested(Gui gui, FormField field, object target, string id, FormRenderContext context)
    {
        // Read from the parent: the box keeps its scope across both passes, so depth read inside would grow.
        var style = new FormStyle(gui);
        var depth = style.Depth;
        var padding = style.CompartmentPadding;

        using (gui.Node(-1, -1, $"{id}/box").ExpandWidth().Direction(Axis.Vertical).Gap(2f)
                   .Padding(padding, padding, padding, padding).Enter())
        {
            DrawCompartment(gui, style, depth);
            var isOpen = Heading(gui, FormRenderer.Summary(field, target), id, context.Collapsed,
                context.Modified(field), actions: null);
            if (!isOpen)
            {
                return;
            }

            var forms = field.Sources.Select(static source => (Source: source, Value: source.GetValue()))
                .Where(static entry => entry.Value is not null)
                .Select(
                    entry =>
                        FormBuilder.Build(entry.Value!, NestedOptions(entry.Source, entry.Value!,
                            context.IsReadOnly(id, field, gui.Pass))).Sections[0])
                .ToArray();
            var fields = forms.Length != field.Sources.Count ? [] : SharedFields(forms);

            using (gui.Node(-1, -1, $"{id}/body").ExpandWidth().Direction(Axis.Vertical)
                       .Margin(0f, 0f, 0f, style.Indent).Enter())
            {
                gui.CurrentNodeScope.Set(ControlStyles.Value<FormNestingDepth, int>(depth + 1));
                FormRenderer.DrawFields(gui, fields, id, context);
            }
        }
    }

    /// <summary>The panel behind a compartment, slightly toward the text color, alternating with depth.</summary>
    internal static Color CompartmentFill(Color background, Color ink, int depth) =>
        GuiColorDrawer.Blend(background, ink, depth % 2 == 0 ? 0.04f : 0.08f);

    static void DrawCompartment(Gui gui, FormStyle style, int depth)
    {
        if (gui.Pass != Pass.Pass2Render)
        {
            return;
        }

        gui.DrawBackgroundRect(CompartmentFill(style.Background, style.Ink, depth), style.CornerRadius);
        gui.DrawRectBorder(gui.CurrentNode.Rect, style.Divider, 1, style.CornerRadius);
    }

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

    static IReadOnlyList<FormField> SharedFields(IReadOnlyList<FormSection> sections)
    {
        var fields = new List<FormField>();
        foreach (var field in sections[0].BodyFields)
        {
            var shared = sections.Select(section => section.BodyFields.FirstOrDefault(candidate =>
                candidate.Name == field.Name && candidate.ValueType == field.ValueType)).ToArray();
            if (shared.All(candidate => candidate is not null))
            {
                fields.Add(FormField.Combine(shared.OfType<FormField>()));
            }
        }
        return fields;
    }

    static FormOptions NestedOptions(FormField field, object target, bool readOnly) => field.Options with
    {
        ReadOnly = field.Options.ReadOnly || readOnly,
        ReadOnlyCondition = () => field.IsReadOnly,
        MutationNotifier = target.GetType().IsValueType ? boxed => field.SetValue(boxed) : _ => field.Touch(),
    };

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
