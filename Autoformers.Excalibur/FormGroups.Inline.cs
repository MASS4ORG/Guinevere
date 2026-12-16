namespace Autoformers;

/// <summary>Nested objects: the compartment a value expands into, shaped by its <c>[InlineEditor]</c> settings.</summary>
static partial class FormGroups
{
    /// <summary>
    /// A nested object as a compartment: a bordered panel holding a heading and, when open, the object's own
    /// members indented below it. An <c>[InlineEditor]</c> on the member or the value's type picks a boxed or
    /// foldout heading, or drops the panel and heading so the members sit inline, and can cap the body's height.
    /// Panels alternate their fill with nesting depth so boxes inside boxes stay distinct. The form inherits the
    /// field's options, so null rules, failure reporting and read-only state carry through; a struct is written
    /// back to its owner after each edit, since the form edits a boxed copy.
    /// </summary>
    internal static void DrawNested(Gui gui, FormField field, object target, string id, FormRenderContext context,
        Action? headingActions = null)
    {
        var editor = field.InlineEditorFor(target.GetType());
        var mode = editor?.ObjectFieldMode ?? InlineEditorObjectFieldModes.Foldout;
        // A type picker lives in the heading, so a hidden heading would take it away.
        if (headingActions is not null && mode is InlineEditorObjectFieldModes.Hidden
                or InlineEditorObjectFieldModes.CompletelyHidden)
        {
            mode = InlineEditorObjectFieldModes.Foldout;
        }

        // Read from the parent: the box keeps its scope across both passes, so depth read inside would grow.
        var style = new FormStyle(gui);
        var depth = style.Depth;
        var padding = style.CompartmentPadding;
        var hidden = mode is InlineEditorObjectFieldModes.Hidden or InlineEditorObjectFieldModes.CompletelyHidden;
        var box = gui.Node(-1, -1, $"{id}/box").ExpandWidth().Direction(Axis.Vertical).Gap(2f);

        using ((hidden ? box : box.Padding(padding, padding, padding, padding)).Enter())
        {
            if (!hidden)
            {
                DrawCompartment(gui, style, depth);
                if (editor is not null && mode == InlineEditorObjectFieldModes.Foldout)
                {
                    context.SeedFold(id, editor.Expanded);
                }

                var showFoldout = mode != InlineEditorObjectFieldModes.Boxed;
                if (!Heading(gui, FormRenderer.Summary(field, target), id, context.Collapsed, context.Modified(field),
                        headingActions, showFoldout))
                {
                    return;
                }
            }

            if (editor is { DrawHeader: true } && mode != InlineEditorObjectFieldModes.CompletelyHidden)
            {
                DrawTypeHeader(gui, target.GetType(), id);
            }

            DrawNestedBody(gui, field, id, context, depth, hidden ? 0f : style.Indent,
                editor?.MaxHeight ?? 0);
        }
    }

    /// <summary>A dim line naming the nested value's type, above its members.</summary>
    static void DrawTypeHeader(Gui gui, Type type, string id)
    {
        var style = new FormStyle(gui);
        using (gui.Node(-1, style.RowHeight, $"{id}/type").ExpandWidth().AlignContentY(0.5f).Enter())
        {
            gui.DrawText(type.Name, style.FontSize - 1f, style.InkDim, centerInRect: false);
        }
    }

    /// <summary>The members of the nested object, indented, scrolling once taller than <paramref name="maxHeight"/>.</summary>
    static void DrawNestedBody(Gui gui, FormField field, string id, FormRenderContext context, int depth, float indent,
        int maxHeight)
    {
        var forms = field.Sources.Select(static source => (Source: source, Value: source.GetValue()))
            .Where(static entry => entry.Value is not null)
            .Select(
                entry =>
                    FormBuilder.Build(entry.Value!, NestedOptions(entry.Source, entry.Value!,
                        context.IsReadOnly(id, field, gui.Pass))).Sections[0])
            .ToArray();
        var fields = forms.Length != field.Sources.Count ? [] : SharedFields(forms);

        var body = gui.Node(-1, -1, $"{id}/body").ExpandWidth().Direction(Axis.Vertical).Margin(0f, 0f, 0f, indent);
        using ((maxHeight > 0 ? body.MaxHeight(Size.Pixels(maxHeight)) : body).Enter())
        {
            if (maxHeight > 0)
            {
                gui.ScrollY();
            }

            gui.CurrentNodeScope.Set(ControlStyles.Value<FormNestingDepth, int>(depth + 1));
            FormRenderer.DrawFields(gui, fields, id, context);
        }
    }
}
