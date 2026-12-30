namespace Autoformers;

/// <summary>
/// Draws form models, sections and fields with Excalibur controls. Call from the same call site in both passes:
/// drawers build identical nodes in each and apply input only in the render pass.
/// </summary>
public static partial class FormRenderer
{
    sealed record SummaryMetadata(MemberMetadata? Name, MemberMetadata? Path);

    static readonly ConditionalWeakTable<Type, SummaryMetadata> SummaryMetadataByType = [];

    /// <summary>
    /// The context for callers that pass none: one per GUI, so fold and tab state persists across its frames
    /// and never leaks into another GUI.
    /// </summary>
    static readonly ConditionalWeakTable<Gui, FormRenderContext> Fallbacks = [];

    static FormRenderContext FallbackFor(Gui gui) => Fallbacks.GetValue(gui, static _ => new FormRenderContext());

    /// <summary>
    /// Draws every section of a model: a heading (with the section's enabled switch, if any), its body fields and
    /// its <c>[Button]</c> actions.
    /// </summary>
    /// <param name="gui">The GUI for this frame.</param>
    /// <param name="model">The form to draw.</param>
    /// <param name="id">Optional explicit id; automatic identity uses call site and occurrence.</param>
    /// <param name="context">Drawers, fold state and host rules; keep one per panel.</param>
    /// <param name="filePath">Call site supplied by the compiler.</param>
    /// <param name="lineNumber">Call site supplied by the compiler.</param>
    public static void Form(this Gui gui, FormModel model, string? id = null, FormRenderContext? context = null,
        [CallerFilePath] string filePath = "", [CallerLineNumber] int lineNumber = 0)
    {
        ArgumentNullException.ThrowIfNull(gui);
        ArgumentNullException.ThrowIfNull(model);
        context ??= FallbackFor(gui);
        context.TrackPass(gui.Pass);
        id ??= gui.AutomaticId(filePath, lineNumber);

        using (gui.Node(-1, -1, id).ExpandWidth().Direction(Axis.Vertical).Gap(2f).Enter())
        {
            for (var i = 0; i < model.Sections.Count; i++)
            {
                FitLabels(gui, model.Sections[i].BodyFields);
            }

            for (var i = 0; i < model.Sections.Count; i++)
            {
                DrawSection(gui, model.Sections[i], $"{id}/s{i}", context);
            }
        }
    }

    /// <summary>
    /// Draws a section's groups, fields and <c>[Button]</c> actions without its heading, for a host that draws its
    /// own heading.
    /// </summary>
    /// <param name="gui">The GUI for this frame.</param>
    /// <param name="section">The section to draw.</param>
    /// <param name="id">Optional explicit id; automatic identity uses call site and occurrence.</param>
    /// <param name="context">Drawers, fold state and host rules; keep one per panel.</param>
    /// <param name="filePath">Call site supplied by the compiler.</param>
    /// <param name="lineNumber">Call site supplied by the compiler.</param>
    [PublicAPI]
    public static void FormBody(this Gui gui, FormSection section, string? id = null, FormRenderContext? context = null,
        [CallerFilePath] string filePath = "", [CallerLineNumber] int lineNumber = 0)
    {
        ArgumentNullException.ThrowIfNull(gui);
        ArgumentNullException.ThrowIfNull(section);
        context ??= FallbackFor(gui);
        context.TrackPass(gui.Pass);
        id ??= gui.AutomaticId(filePath, lineNumber);

        using (gui.Node(-1, -1, id).ExpandWidth().Direction(Axis.Vertical).Gap(2f).Enter())
        {
            FitLabels(gui, section.BodyFields);
            DrawLayout(gui, FormLayout.Build(section.BodyFields, section.Buttons), section.BodyFields, id, context);
        }
    }

    /// <summary>Draws one field as a labelled row, or as a group for collections and nested objects.</summary>
    /// <param name="gui">The GUI for this frame.</param>
    /// <param name="field">The value to edit.</param>
    /// <param name="id">Optional explicit id; automatic identity uses call site and occurrence.</param>
    /// <param name="context">Drawers, fold state and host rules; keep one per panel.</param>
    /// <param name="filePath">Call site supplied by the compiler.</param>
    /// <param name="lineNumber">Call site supplied by the compiler.</param>
    public static void FormField(this Gui gui, FormField field, string? id = null, FormRenderContext? context = null,
        [CallerFilePath] string filePath = "", [CallerLineNumber] int lineNumber = 0)
    {
        ArgumentNullException.ThrowIfNull(gui);
        ArgumentNullException.ThrowIfNull(field);
        var resolved = context ?? FallbackFor(gui);
        resolved.TrackPass(gui.Pass);
        id ??= gui.AutomaticId(filePath, lineNumber);

        ResolveLabel(gui, field, id, resolved);

        if (!resolved.IsVisible(id, field, gui.Pass))
        {
            return;
        }

        Decorate(gui, field, id, resolved, () => DrawProperty(gui, field, id, resolved));
    }

    static void ResolveLabel(Gui gui, FormField field, string id, FormRenderContext context)
    {
        if (field.Attribute<LabelTextAttribute>() is not { } attribute)
        {
            return;
        }
        var text = context.Presented($"{id}/label", gui.Pass, () => PresentationMember.Text(field, attribute.Text));
        field.Label = attribute.NicifyText ? Autoformers.FormField.Humanize(text) : text;
    }

    /// <summary>Draws only a field's editor, for a caller that lays out the label itself.</summary>
    /// <param name="gui">The GUI for this frame.</param>
    /// <param name="field">The value to edit.</param>
    /// <param name="id">Optional explicit id; automatic identity uses call site and occurrence.</param>
    /// <param name="context">Drawers and host rules; its <see cref="FormRenderContext.Translate"/> applies to enums.</param>
    /// <param name="filePath">Call site supplied by the compiler.</param>
    /// <param name="lineNumber">Call site supplied by the compiler.</param>
    public static void FormFieldEditor(this Gui gui, FormField field, string? id = null,
        FormRenderContext? context = null,
        [CallerFilePath] string filePath = "", [CallerLineNumber] int lineNumber = 0)
    {
        ArgumentNullException.ThrowIfNull(gui);
        ArgumentNullException.ThrowIfNull(field);
        var resolved = context ?? FallbackFor(gui);
        resolved.TrackPass(gui.Pass);
        id ??= gui.AutomaticId(filePath, lineNumber);

        if (!resolved.IsVisible(id, field, gui.Pass))
        {
            return;
        }

        Decorate(gui, field, id, resolved, () => DrawEditor(gui, field, id, resolved));
    }

    static void DrawSection(Gui gui, FormSection section, string id, FormRenderContext context)
    {
        var style = new FormStyle(gui);
        using (gui.Node(-1, style.RowHeight, $"{id}/head").ExpandWidth().Direction(Axis.Horizontal).Gap(6f)
                   .AlignContentY(0.5f).Enter())
        {
            if (section.EnabledField is { } enabled)
            {
                gui.FormFieldEditor(enabled, $"{id}/enabled", context);
            }

            gui.DrawText(section.Title, style.FontSize, style.Ink, centerInRect: false,
                effects: FormControls.Emphasis(true, style.Ink));
        }

        DrawLayout(gui, FormLayout.Build(section.BodyFields, section.Buttons), section.BodyFields, id, context);
    }

    internal static void DrawFields(Gui gui, IReadOnlyList<FormField> fields, string id, FormRenderContext context)
    {
        FitLabels(gui, fields);
        DrawLayout(gui, FormLayout.Build(fields), fields, id, context);
    }

    static void DrawLayout(Gui gui, IReadOnlyList<FormLayoutItem> items, IReadOnlyList<FormField> identityFields,
        string id, FormRenderContext context, FormGroupStyle? row = null)
    {
        if (row is not null)
        {
            DrawRow(gui, items, identityFields, id, context, row);
            return;
        }

        foreach (var item in items)
        {
            if (item.Field is { } field)
            {
                var fieldId = $"{id}/f{IndexOf(identityFields, field)}";
                if (context.FieldDecorator is { } decorate)
                {
                    decorate(gui, field, fieldId, () => gui.FormField(field, fieldId, context));
                }
                else
                {
                    gui.FormField(field, fieldId, context);
                }
            }
            else if (item.Button is { } button)
            {
                DrawAction(gui, button, id, context);
            }
            else if (item.Group is { } group)
            {
                DrawGroup(gui, group, identityFields, id, context);
            }
        }
    }

    static string GroupId(string id, FormGroup group) => $"{id}/group{group.FirstFieldIndex}";

    static string ButtonId(string id, Button button) => $"{id}/b{button.Identity ?? button.Label}";

    static IReadOnlyList<FormField> Flatten(IReadOnlyList<FormLayoutItem> items)
    {
        var fields = new List<FormField>();
        foreach (var item in items)
        {
            if (item.Field is { } field)
            {
                fields.Add(field);
            }
            else if (item.Group is { } group)
            {
                fields.AddRange(Flatten(group.Items));
            }
        }

        return fields;
    }

    static int IndexOf(IReadOnlyList<FormField> fields, FormField field)
    {
        for (var i = 0; i < fields.Count; i++)
        {
            if (ReferenceEquals(fields[i], field))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Wraps <paramref name="inner"/> in the decorators registered for the field's attributes.</summary>
    static void Decorate(Gui gui, FormField field, string id, FormRenderContext context, Action inner)
    {
        var attributes = field.Attributes;
        var firstValidation = attributes.OfType<ValidateInputAttribute>().FirstOrDefault();
        var chain = DecoratorChain(attributes, context, entry => entry.attribute is not ValidateInputAttribute
            || ReferenceEquals(entry.attribute, firstValidation));
        var next = Wrap(gui, field, id, context, chain, inner);

        if (firstValidation is null && context.ValidationResults(id, field, gui.Pass).Count > 0)
        {
            ValidateInputDrawer.DrawResults(gui, field, id, context, next);
        }
        else
        {
            next();
        }
    }

    /// <summary>
    /// Wraps a <c>[Button]</c> action in its <c>[Title]</c>, <c>[InfoBox]</c> and <c>[PropertySpace]</c>
    /// decorators; the other attributes on the method have their own handling.
    /// </summary>
    static void DecorateButton(Gui gui, Button button, string id, FormRenderContext context, Action inner)
    {
        if (button.Decorators.Count == 0 || button.DecoratorOwner is not { } owner)
        {
            inner();
            return;
        }

        Wrap(gui, owner, id, context, DecoratorChain(button.Decorators, context, static _ => true), inner)();
    }

    static Action Wrap(Gui gui, FormField field, string id, FormRenderContext context,
        (Attribute attribute, int index, IAttributeDrawer? drawer)[] chain, Action inner)
    {
        var next = inner;
        var seen = new Dictionary<Type, int>();
        var ids = new string[chain.Length];
        // A repeated attribute type needs its own identity per instance, so stacked callouts do not share nodes.
        for (var i = 0; i < chain.Length; i++)
        {
            var type = chain[i].attribute.GetType();
            seen[type] = seen.GetValueOrDefault(type) + 1;
            ids[i] = seen[type] == 1 ? id : $"{id}~{seen[type] - 1}";
        }

        for (var i = chain.Length - 1; i >= 0; i--)
        {
            var (attribute, _, drawer) = chain[i];
            var continuation = next;
            var instanceId = ids[i];
            next = () => drawer!.Draw(gui, field, attribute, instanceId, context, continuation);
        }

        return next;
    }

    static (Attribute attribute, int index, IAttributeDrawer? drawer)[] DecoratorChain(
        IReadOnlyList<Attribute> attributes, FormRenderContext context,
        Func<(Attribute attribute, int index, IAttributeDrawer? drawer), bool> include)
    {
        var chain = attributes
            .Select((attribute, index) => (attribute, index, drawer: context.Drawers.AttributeDrawer(attribute.GetType())))
            .Where(include)
            .Where(entry => entry.drawer is not null)
            .OrderBy(entry => entry.drawer!.Order)
            .ThenBy(entry => entry.index)
            .ToArray();
        return chain;
    }

    /// <summary>
    /// Dispatch: writable type drawer, predicate drawer, collection, nested object, built-in, read-only summary.
    /// A <c>[HideLabel]</c> field draws its value across the whole row; groups keep their heading.
    /// </summary>
    static void DrawProperty(Gui gui, FormField field, string id, FormRenderContext context, bool hideLabel = false)
    {
        var readOnly = context.IsReadOnly(id, field, gui.Pass);
        var drawer = RegisteredDrawer(field, context.Drawers, readOnly);
        if (drawer is null && TryDrawGroup(gui, field, id, context, readOnly))
        {
            return;
        }

        if (drawer is ValueDropdownDrawer && field.DropdownSettings is { HideChildProperties: false }
            && Inline(field, context) is { } nested)
        {
            drawer.Draw(gui, field, id, context);
            FormGroups.DrawNested(gui, field, nested, id, context);
            return;
        }

        drawer ??= readOnly && !BuiltinDrawers.DrawsWhenReadOnly(field)
            ? BuiltinDrawers.Summary
            : BuiltinDrawers.For(field.ValueType);
        if (!(hideLabel || HidesLabel(field)) || !DrawWithoutLabel(gui, drawer, field, id, context))
        {
            drawer.Draw(gui, field, id, context);
        }
    }

    /// <summary>Draws a collection entry like <see cref="FormField"/>, optionally without its label.</summary>
    internal static void FormEntry(Gui gui, FormField field, string id, FormRenderContext context, bool hideLabel)
    {
        void Draw() => Decorate(gui, field, id, context, () => DrawProperty(gui, field, id, context, hideLabel));
        if (field.CollectionPathAttribute is { } attribute)
        {
            PathDrawer.Instance.Draw(gui, field, attribute, id, context, Draw);
        }
        else
        {
            Draw();
        }
    }

    /// <summary>The type drawer when the field is writable, else the first matching predicate drawer.</summary>
    static IPropertyDrawer? RegisteredDrawer(FormField field, FormDrawers drawers, bool readOnly) =>
        (readOnly ? null : drawers.TypeDrawer(field.ValueType))
        ?? drawers.PredicateDrawer(field)
        ?? (!readOnly && field.HasValueDropdown ? ValueDropdownDrawer.Instance : null);

    static bool HidesLabel(FormField field) => field.Attribute<HideLabelAttribute>() is not null;

    /// <summary>Draws a collection or an inlined nested object; false when the field is neither.</summary>
    static bool TryDrawGroup(Gui gui, FormField field, string id, FormRenderContext context, bool readOnly)
    {
        var listSettings = field.Attribute<ListDrawerSettingsAttribute>();
        if (CollectionField.TryCreate(field, readOnly || listSettings?.IsReadOnly == true) is { } collection)
        {
            FormGroups.DrawCollection(gui, field, collection, id, context);
        }
        else if (field.HasTypeFilter)
        {
            var target = Inline(field, context);
            if (target is not null && field.TypeFilter!.DrawValueNormally)
            {
                FormGroups.DrawNested(gui, field, target, id, context,
                    () => TypeFilterDrawer.DrawPicker(gui, field, id, context));
                return true;
            }

            TypeFilterDrawer.Draw(gui, field, id, context);
            if (target is not null)
            {
                FormGroups.DrawNested(gui, field, target, id, context);
            }
        }
        else if (Inline(field, context) is { } target)
        {
            FormGroups.DrawNested(gui, field, target, id, context);
        }
        else
        {
            return false;
        }

        return true;
    }

    /// <summary>The value alone across the row; false when the drawer has no value-only form.</summary>
    static bool DrawWithoutLabel(Gui gui, IPropertyDrawer drawer, FormField field, string id, FormRenderContext context)
    {
        using (gui.Node(-1, -1, $"{id}/value").ExpandWidth().Direction(Axis.Horizontal).Gap(4f).Enter())
        {
            var drawn = drawer.DrawValue(gui, field, id, context);
            if (drawn)
            {
                FormControls.DrawInlineButtons(gui, field, id, context);
                var icons = FormIcons.RowIcons.For(gui, field, id, context);
                FormControls.DrawSuffix(gui, id, FormControls.PresentedSuffix(gui, field, id, context),
                    field.Attribute<SuffixLabelAttribute>()?.Overlay == true, icons.SuffixIcon,
                    icons.SuffixIconColor);
            }

            return drawn;
        }
    }

    static void DrawEditor(Gui gui, FormField field, string id, FormRenderContext context)
    {
        if (context.IsReadOnly(id, field, gui.Pass))
        {
            BuiltinDrawers.Summary.DrawValue(gui, field, id, context);
            return;
        }

        var builtin = BuiltinDrawers.For(field.ValueType);
        var drawer = context.Drawers.TypeDrawer(field.ValueType)
            ?? (field.HasValueDropdown ? ValueDropdownDrawer.Instance : null) ?? builtin;
        if (!drawer.DrawValue(gui, field, id, context))
        {
            builtin.DrawValue(gui, field, id, context);
        }
    }

    /// <summary>
    /// The object a field holds when it is a plain settings-style object worth expanding in place, rather than a
    /// value with an editor of its own or a type the host excludes.
    /// </summary>
    static object? Inline(FormField field, FormRenderContext context)
    {
        var type = Nullable.GetUnderlyingType(field.ValueType) ?? field.ValueType;

        if (IsPlainValue(type) || context.CanInline?.Invoke(type) == false)
        {
            return null;
        }

        var target = field.GetValue();
        if (target is null || !field.AllowsInlineType(target.GetType()))
        {
            return null;
        }

        return FormBuilder.EditableMembers(target.GetType()).Count == 0 ? null : target;
    }

    /// <summary>A primitive, enum, string, decimal or System type: a value with an editor, never a nested form.</summary>
    static bool IsPlainValue(Type type) =>
        type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal)
        || type.Namespace?.StartsWith("System", StringComparison.Ordinal) == true;

    /// <summary>
    /// A nested object's heading: its own <c>Name</c> or <c>Path</c> when it has one, so a list of objects reads
    /// as what it holds; otherwise the field's label. A throwing getter is reported, not propagated.
    /// </summary>
    internal static string Summary(FormField field, object target)
    {
        var members = SummaryMetadataByType.GetValue(target.GetType(), static type =>
            new SummaryMetadata(SummaryMember(type, "Name"), SummaryMember(type, "Path")));

        foreach (var member in (ReadOnlySpan<MemberMetadata?>)[members.Name, members.Path])
        {
            if (member is null)
            {
                continue;
            }

            try
            {
                if (member.GetValue(target) is string { Length: > 0 } text)
                {
                    return text;
                }
            }
            catch (Exception ex)
            {
                field.Options.FailureReporter?.Invoke(
                    new FormFailure(FormFailureKind.Read, target, member.Member.Name, ex));
            }
        }

        return field.Label;
    }

    static MemberMetadata? SummaryMember(Type type, string name) =>
        type.GetProperty(name) is { PropertyType: var propertyType, GetMethod: not null } property
        && propertyType == typeof(string)
            ? MemberMetadata.For(property)
            : null;
}
