namespace Autoformers;

/// <summary>Foldable groups: collections of entries and nested objects, drawn with the same field drawers.</summary>
static partial class FormGroups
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
            && (collection.AddsByDropdown ? AddPicker(gui, collection, id, context)
                : FormControls.SmallButton(gui, "+", $"{id}/add") && collection.Add()))
        {
            context.Pages[id] = count / Math.Max(1, settings.NumberOfItemsPerPage);
        }
    }

    /// <summary>
    /// The add control of a list that picks its new element: a dropdown that always shows its placeholder, and whose
    /// pick is appended at once. Disabled when no option is left to add.
    /// </summary>
    /// <returns>True when an element was added.</returns>
    static bool AddPicker(Gui gui, CollectionField collection, string id, FormRenderContext context)
    {
        // Read once per frame, so both passes list the same choices even though the pick changes the list.
        var options = context.Presented($"{id}/add/options", gui.Pass, () => collection.AddOptions());
        var picked = -1;
        var style = new FormStyle(gui);
        gui.CurrentNodeScope.Set(ControlStyles.Value<ControlFontSize, float>(style.FontSize));
        gui.Dropdown([.. options.Select(static option => (Content)option.Label)], ref picked, "Add...",
            enabled: options.Count > 0, id: $"{id}/add").Height(style.RowHeight);
        return gui.Pass == Pass.Pass1Build && picked >= 0 && picked < options.Count
            && collection.AddValue(options[picked].Value);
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
}
