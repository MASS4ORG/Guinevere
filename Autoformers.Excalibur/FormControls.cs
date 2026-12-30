namespace Autoformers;

/// <summary>
/// The layout pieces form drawers share — a labelled row, scrub numbers, buttons, fold arrows — so a custom
/// drawer stays a few calls over the same look the built-in rows have. Each builds the same nodes in both passes
/// and reacts to input only in the render pass.
/// </summary>
public static partial class FormControls
{
    static readonly string[] Axes = ["X", "Y", "Z", "W"];

    static readonly Dictionary<Type, (double Min, double Max)> TypeRanges = new()
    {
        [typeof(byte)] = (byte.MinValue, byte.MaxValue),
        [typeof(sbyte)] = (sbyte.MinValue, sbyte.MaxValue),
        [typeof(short)] = (short.MinValue, short.MaxValue),
        [typeof(ushort)] = (ushort.MinValue, ushort.MaxValue),
        [typeof(int)] = (int.MinValue, int.MaxValue),
        [typeof(uint)] = (uint.MinValue, uint.MaxValue),
        [typeof(long)] = (long.MinValue, long.MaxValue),
        [typeof(ulong)] = (ulong.MinValue, ulong.MaxValue),
        [typeof(float)] = (float.MinValue, float.MaxValue),
        [typeof(double)] = (double.MinValue, double.MaxValue),
        [typeof(decimal)] = ((double)decimal.MinValue, (double)decimal.MaxValue),
    };

    /// <summary>A label column on the left and whatever <paramref name="editor"/> draws filling the rest.</summary>
    /// <param name="gui">The GUI for this frame.</param>
    /// <param name="label">The label text.</param>
    /// <param name="id">Stable id, unique among siblings.</param>
    /// <param name="editor">Draws the value side.</param>
    /// <param name="modified">Draws the label bold with an accent margin bar, for values that differ from a source.</param>
    /// <param name="labelInteraction">Runs in the render pass inside the label node, for label drags; highlights the label on hover.</param>
    /// <param name="height">The row's height for a taller editor; the style's row height when null. The label stays on the first line.</param>
    /// <param name="suffix">Optional text displayed after the editor.</param>
    /// <param name="inlineField">Optional field whose inline actions follow its editor.</param>
    /// <param name="context">Optional rendering policy for inline actions.</param>
    public static void Row(Gui gui, string label, string id, Action editor, bool modified = false,
        Action? labelInteraction = null, float? height = null, string? suffix = null, FormField? inlineField = null,
        FormRenderContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(gui);
        ArgumentNullException.ThrowIfNull(editor);
        var style = new FormStyle(gui);
        var rowHeight = height ?? style.RowHeight;
        var overlay = inlineField?.Attribute<SuffixLabelAttribute>()?.Overlay == true;
        var icons = default(FormIcons.RowIcons);
        if (inlineField is not null)
        {
            suffix = PresentedSuffix(gui, inlineField, id, context);
            icons = FormIcons.RowIcons.For(gui, inlineField, id, context);
        }

        using (gui.Node(-1, rowHeight, id).ExpandWidth().Direction(Axis.Horizontal).Gap(6f).Enter())
        {
            MarkModified(gui, modified);
            DrawRowLabel(gui, label, id, modified, labelInteraction, style, icons);
            DrawRowEditor(gui, id, editor, rowHeight, suffix, overlay, inlineField, context, icons);
        }
    }

    static void DrawRowLabel(Gui gui, string label, string id, bool modified, Action? interaction, FormStyle style,
        FormIcons.RowIcons icons)
    {
        using (style.SizeLabel(gui.Node(-1, style.RowHeight, $"{id}/label")).AlignContentY(0.5f).Enter())
        {
            var interactive = interaction is not null && gui.Pass == Pass.Pass2Render;
            var hot = interactive && gui.GetInteractable().OnHover();
            if (interactive)
            {
                interaction!();
            }
            var color = hot ? style.Accent : style.Ink;
            var text = FormIcons.DrawLine(gui, id, icons.LabelIcon, icons.LabelIconColor, label, style.FontSize, color,
                Emphasis(modified, color));
            RevealWhenCut(gui, text, label, style);
        }
    }

    /// <summary>
    /// Shows the whole <paramref name="label"/> above the pointer while the current node is hovered, when its text
    /// did not fit. Whether it fits is known after layout, so the tooltip follows one frame later.
    /// </summary>
    internal static void RevealWhenCut(Gui gui, LayoutNode text, string label, FormStyle style)
    {
        ref var cut = ref gui.GetData(false);
        if (cut)
        {
            gui.Tooltip(gui.CurrentNode, label, offset: new Vector2(0f, -2f * style.RowHeight));
        }

        if (gui.Pass == Pass.Pass2Render && cut != text.IsTextShortened)
        {
            cut = !cut;
            gui.RequestFrame();
        }
    }

    static void DrawRowEditor(Gui gui, string id, Action editor, float height, string? suffix, bool overlay,
        FormField? field, FormRenderContext? context, FormIcons.RowIcons icons)
    {
        using (gui.Node(-1, height, $"{id}/editor").Expand().Direction(Axis.Horizontal).Gap(4f).Enter())
        {
            editor();
            if (field is not null)
            {
                DrawInlineButtons(gui, field, id, context);
            }
            DrawSuffix(gui, id, suffix, overlay, icons.SuffixIcon, icons.SuffixIconColor);
        }
    }

    /// <summary>
    /// A field's suffix text for this frame, with its <c>$member</c> resolved once so both passes agree, then
    /// translated by the host.
    /// </summary>
    internal static string? PresentedSuffix(Gui gui, FormField field, string id, FormRenderContext? context)
    {
        string? Resolve()
        {
            var text = PresentationMember.Suffix(field);
            return string.IsNullOrEmpty(text) ? text : context?.Translate?.Invoke(text) ?? text;
        }

        return context is null ? Resolve() : context.Presented($"{id}/suffix", gui.Pass, Resolve);
    }

    /// <summary>Draws the PSS-aware suffix after a value editor.</summary>
    internal static void DrawSuffix(Gui gui, string id, string? suffix, bool overlay = false, string? icon = null,
        Color? iconColor = null)
    {
        suffix ??= string.Empty;
        if (suffix.Length == 0 && string.IsNullOrEmpty(icon))
        {
            return;
        }

        var style = new FormStyle(gui);
        var glyphs = suffix.Length + (string.IsNullOrEmpty(icon) ? 0 : suffix.Length == 0 ? 1 : 2);
        var suffixWidth = Math.Max(style.FontSize, glyphs * style.FontSize * 0.6f + 8f);
        var suffixNode = gui.StyledNode("form-suffix", id: $"{id}/suffix");
        if (overlay)
        {
            suffixNode.Absolute(Math.Max(0f, gui.CurrentNode.Rect.W - suffixWidth), 0f).Width(suffixWidth);
        }

        else
        {
            suffixNode.MaxWidth(style.SideWidth);
        }

        using (suffixNode.Height(style.RowHeight).Padding(4f, 0f).AlignContentY(0.5f).Enter())
        {
            var suffixStyle = gui.ResolvePart("form-suffix");
            FormIcons.DrawLine(gui, id, icon, iconColor, suffix, suffixStyle.GetLength("font-size") ?? style.FontSize,
                suffixStyle.GetColor("color") ?? style.InkDim);
        }
    }

    /// <summary>
    /// Bold text. The default font has one weight, so bold is a hairline outline in the text's own color.
    /// </summary>
    /// <returns>The effects to pass to <c>DrawText</c>, or null when not bold.</returns>
    public static TextEffects? Emphasis(bool bold, Color color) =>
        bold ? new TextEffects { Outline = new TextEffects.TextOutline(color, 0.35f) } : null;

    /// <summary>
    /// Makes the current node a scrub handle for a numeric field: dragging right or up increases it, an integer by
    /// one per pixel and anything else by a hundredth, clamped to <c>[Range]</c> or the type's own limits.
    /// </summary>
    public static void ScrubLabel(Gui gui, FormField field, Type type)
    {
        ArgumentNullException.ThrowIfNull(gui);
        ArgumentNullException.ThrowIfNull(field);
        if (!gui.GetInteractable().OnDrag(out var drag))
        {
            return;
        }

        var delta = (drag.FrameDelta.X - drag.FrameDelta.Y) * (IsIntegral(type) ? 1 : 0.01);
        var (min, max) = BuiltinDrawers.NumberBounds(field, TypeRange(type));
        if (min > max)
        {
            return;
        }

        foreach (var source in field.Sources)
        {
            var own = Convert.ToDouble(source.GetValue() ?? 0, CultureInfo.InvariantCulture);
            source.SetValue(ToNumber(Math.Clamp(own + delta, min, max), type));
        }
    }

    /// <summary>
    /// A scrub number field: drag to change, click to type. Edits round-trip through double so a long, a decimal
    /// or an unsigned keeps its digits.
    /// </summary>
    /// <param name="gui">The GUI for this frame.</param>
    /// <param name="value">The current value.</param>
    /// <param name="id">Stable id, unique among siblings.</param>
    /// <param name="integral">Whether the value steps and prints as a whole number.</param>
    /// <param name="min">Lower limit.</param>
    /// <param name="max">Upper limit.</param>
    /// <param name="result">Receives the edited value.</param>
    /// <param name="mixed">True when the value differs across the selection.</param>
    /// <param name="delayed">Reports a change only once the user commits typed text, ignoring drags.</param>
    /// <param name="width">A fixed width in pixels; the field fills the row when null.</param>
    /// <returns>True when the user changed the value; <paramref name="result"/> holds it.</returns>
    public static bool NumberEditor(Gui gui, double value, string id, bool integral, double min, double max,
        out double result, bool mixed = false, bool delayed = false, float? width = null)
    {
        ArgumentNullException.ThrowIfNull(gui);
        var style = new FormStyle(gui);
        var edited = value;

        gui.CurrentNodeScope.Set(ControlStyles.Value<ControlFontSize, float>(style.FontSize));
        var field = gui.NumberField(ref edited, integral ? 1d : 0.01d, min, max, format: integral ? "0" : "0.###",
            mixed: mixed, id: id);
        field.AlignContentX(1f);
        field.Width(width is { } fixedWidth ? fixedWidth : Size.Expand()).Height(style.RowHeight).Padding(4);

        result = edited;
        return delayed ? field.Submitted : field || !edited.Equals(value);
    }

    /// <summary>A labelled row of X/Y fields writing through <paramref name="set"/> and touching <paramref name="owner"/>.</summary>
    public static void VectorRow(Gui gui, string id, string label, Vector2 value, Action<Vector2> set,
        FormField owner, FormRenderContext? context = null) =>
        VectorRow(gui, id, label, [value.X, value.Y], parts => set(new Vector2(parts[0], parts[1])), owner, context);

    /// <summary>A labelled row of X/Y/Z fields writing through <paramref name="set"/> and touching <paramref name="owner"/>.</summary>
    public static void VectorRow(Gui gui, string id, string label, Vector3 value, Action<Vector3> set,
        FormField owner, FormRenderContext? context = null) =>
        VectorRow(gui, id, label, [value.X, value.Y, value.Z],
            parts => set(new Vector3(parts[0], parts[1], parts[2])), owner, context);

    /// <summary>A labelled row of X/Y/Z/W fields writing through <paramref name="set"/> and touching <paramref name="owner"/>.</summary>
    public static void VectorRow(Gui gui, string id, string label, Vector4 value, Action<Vector4> set,
        FormField owner, FormRenderContext? context = null) =>
        VectorRow(gui, id, label, [value.X, value.Y, value.Z, value.W],
            parts => set(new Vector4(parts[0], parts[1], parts[2], parts[3])), owner, context);

    /// <summary>
    /// A full-width button sized like a row, for <c>[Button]</c> actions. Blocks input so a press never falls
    /// through to what is behind it.
    /// </summary>
    /// <returns>True on the render pass the button was clicked.</returns>
    public static bool TextButton(Gui gui, string label, string id, bool enabled = true) =>
        TextButton(gui, label, id, enabled, null, ButtonSize.Regular);

    /// <summary>Draws a text button with optional icon glyph and PSS presentation size.</summary>
    /// <param name="gui">The GUI for this frame.</param>
    /// <param name="label">The visible label; empty draws only the glyph.</param>
    /// <param name="id">Stable control identity.</param>
    /// <param name="enabled">Whether the button accepts input.</param>
    /// <param name="icon">An optional glyph displayed before the label.</param>
    /// <param name="size">The PSS modifier that controls button height and font size.</param>
    /// <returns>True on the render pass the button was clicked.</returns>
    public static bool TextButton(Gui gui, string label, string id, bool enabled, string? icon,
        ButtonSize size) => TextButton(gui, label, id, enabled, icon, size, IconAlignment.LeftOfText);

    /// <summary>Draws a text button with an icon placed on a chosen side, an optional pixel height and an optional
    /// content-sized width.</summary>
    /// <param name="gui">The GUI for this frame.</param>
    /// <param name="label">The visible label; empty draws only the glyph.</param>
    /// <param name="id">Stable control identity.</param>
    /// <param name="enabled">Whether the button accepts input.</param>
    /// <param name="icon">An optional glyph.</param>
    /// <param name="size">The PSS modifier that controls button height and font size.</param>
    /// <param name="iconAlignment">Where the glyph sits relative to the label or the button's edges.</param>
    /// <param name="height">The button height in pixels; 0 keeps the height of <paramref name="size"/>.</param>
    /// <param name="stretch">Whether the button fills the row width; false sizes it to its content.</param>
    /// <returns>True on the render pass the button was clicked.</returns>
    public static bool TextButton(Gui gui, string label, string id, bool enabled, string? icon, ButtonSize size,
        IconAlignment iconAlignment, float height = 0f, bool stretch = true) =>
        TextButton(gui, label, id, enabled, icon, size, iconAlignment, height, stretch, null);

    internal static bool TextButton(Gui gui, string label, string id, bool enabled, string? icon, ButtonSize size,
        IconAlignment iconAlignment, float height, bool stretch, ButtonColors? colors, Size? maxWidth = null)
    {
        ArgumentNullException.ThrowIfNull(gui);
        var style = new FormStyle(gui);
        var presentation = ResolveTextButtonPresentation(gui, style, icon, size);
        var node = gui.StyledNode("form-button", presentation.Classes, id)
            .Height(height > 0f ? height : presentation.Height).BlockInput()
            .AlignContentX(0.5f).AlignContentY(0.5f);
        node = stretch ? node.ExpandWidth() : node.Width(Size.FitContent()).Padding(10f, 0f)
            .MaxWidth(maxWidth);

        using (node.Direction(Axis.Horizontal).Enter())
        {
            gui.CurrentNodeScope.Set(ControlStyles.Value<ControlFontSize, float>(presentation.FontSize));
            var interactable = gui.GetInteractable();
            var hot = enabled && interactable.OnHover();

            DrawTextButtonContents(gui, style, presentation.Background, label, icon, enabled, hot,
                presentation.FontSize, iconAlignment, id, colors ?? default);

            return gui.Pass == Pass.Pass2Render && hot && interactable.OnClick();
        }
    }

    static (string[] Classes, float Height, float FontSize, Color Background) ResolveTextButtonPresentation(
        Gui gui, FormStyle style, string? icon, ButtonSize size)
    {
        var sizeClass = size.ToString().ToLowerInvariant();
        var classes = string.IsNullOrEmpty(icon) ? new[] { sizeClass } : [sizeClass, "icon"];
        var buttonStyle = gui.ResolvePart("form-button", modifiers: classes);
        return (classes, buttonStyle.GetLength("height") ?? style.RowHeight,
            buttonStyle.GetLength("font-size") ?? style.FontSize,
            buttonStyle.GetColor("background") ?? style.Field);
    }

    static void DrawTextButtonContents(Gui gui, FormStyle style, Color background, string label, string? icon,
        bool enabled, bool hot, float fontSize, IconAlignment alignment, string id, ButtonColors colors)
    {
        if (gui.Pass == Pass.Pass2Render)
        {
            gui.DrawBackgroundRect(hot ? style.Border : colors.Background ?? background, 3f);
        }

        var ink = enabled ? colors.Text ?? style.Ink : style.InkDim;
        var iconInk = enabled ? colors.Icon ?? ink : style.InkDim;
        if (string.IsNullOrEmpty(icon) || string.IsNullOrEmpty(label))
        {
            var text = gui.DrawText(string.IsNullOrEmpty(label) ? icon ?? "" : label, fontSize,
                string.IsNullOrEmpty(label) ? iconInk : ink);
            RevealWhenCut(gui, text, label, style);
        }
        else if (alignment is IconAlignment.LeftOfText or IconAlignment.RightOfText)
        {
            DrawIconAndLabel(gui, label, icon, ink, iconInk, fontSize, alignment == IconAlignment.LeftOfText, id);
        }
        else
        {
            DrawEdgeIcon(gui, label, icon, ink, iconInk, fontSize, alignment == IconAlignment.LeftEdge, id);
        }
    }

    /// <summary>Draws the icon and label together, centered; one run when they share a color, else two.</summary>
    static void DrawIconAndLabel(Gui gui, string label, string icon, Color ink, Color iconInk, float fontSize,
        bool iconFirst, string id)
    {
        if (ink == iconInk)
        {
            gui.DrawText(iconFirst ? $"{icon} {label}" : $"{label} {icon}", fontSize, ink);
            return;
        }

        using (gui.Node(-1, -1, $"{id}/pair").Direction(Axis.Horizontal).Gap(fontSize * 0.4f)
                   .AlignContentY(0.5f).Enter())
        {
            void Part(string text, Color color, string part)
            {
                using (gui.Node(-1, -1, $"{id}/{part}").AlignContentY(0.5f).Enter())
                {
                    gui.DrawText(text, fontSize, color);
                }
            }

            if (iconFirst)
            {
                Part(icon, iconInk, "icon");
                Part(label, ink, "text");
            }
            else
            {
                Part(label, ink, "text");
                Part(icon, iconInk, "icon");
            }
        }
    }

    /// <summary>Draws the label centered in the button with its icon at the left or right edge.</summary>
    static void DrawEdgeIcon(Gui gui, string label, string icon, Color ink, Color iconInk, float fontSize, bool left,
        string id)
    {
        void Icon()
        {
            using (gui.Node(fontSize * 1.5f, -1, $"{id}/icon").AlignContentX(0.5f).AlignContentY(0.5f).Enter())
            {
                gui.DrawText(icon, fontSize, iconInk);
            }
        }

        void Label()
        {
            using (gui.Node(-1, -1, $"{id}/label").ExpandWidth().ExpandHeight().AlignContentX(0.5f)
                       .AlignContentY(0.5f).Enter())
            {
                gui.DrawText(label, fontSize, ink);
            }
        }

        // An empty spacer of the icon's width on the other side keeps the label centered.
        void Spacer() => gui.Node(fontSize * 1.5f, -1, $"{id}/spacer").Enter().Dispose();

        if (left)
        {
            Icon();
            Label();
            Spacer();
        }
        else
        {
            Spacer();
            Label();
            Icon();
        }
    }

    /// <summary>A square glyph button the size of a row. Blocks input so a click never reaches the row behind it.</summary>
    /// <returns>True on the render pass the button was clicked.</returns>
    public static bool SmallButton(Gui gui, string glyph, string id)
    {
        ArgumentNullException.ThrowIfNull(gui);
        var style = new FormStyle(gui);

        using (gui.Node(style.RowHeight, style.RowHeight, id).BlockInput().AlignContentX(0.5f).AlignContentY(0.5f)
                   .Enter())
        {
            var interactable = gui.GetInteractable();
            var hot = interactable.OnHover();

            if (gui.Pass == Pass.Pass2Render && hot)
            {
                gui.DrawBackgroundRect(style.Border, 3f);
            }

            gui.DrawText(glyph, style.FontSize + 1f, hot ? style.Ink : style.InkDim);

            return gui.Pass == Pass.Pass2Render && hot && interactable.OnClick();
        }
    }

    /// <summary>A fold arrow in the current node: open points down, closed points right.</summary>
    public static void FoldArrow(Gui gui, bool isOpen)
    {
        ArgumentNullException.ThrowIfNull(gui);
        var style = new FormStyle(gui);
        gui.DrawText(isOpen ? style.CaretOpen : style.CaretClosed, style.FontSize * 0.75f, style.InkDim);
    }

    /// <summary>Draws the modified bar in the left margin of the current row.</summary>
    internal static void MarkModified(Gui gui, bool modified)
    {
        if (!modified || gui.Pass != Pass.Pass2Render)
        {
            return;
        }

        var rect = gui.CurrentNode.Rect;
        gui.DrawRect(new Rect(rect.X - 6f, rect.Y + 1f, 2f, rect.H - 2f), new FormStyle(gui).Accent);
    }

    /// <summary>
    /// Draws one axis of a vector row: a colored X/Y/Z prefix (W stays dim) that scrubs, and a number field sharing the width.
    /// The colors come from the form's stylesheet, so game-engine axis hues follow the active theme.
    /// </summary>
    /// <param name="gui">The GUI that draws and hit-tests the axis.</param>
    /// <param name="index">The axis index: 0 is X, 1 is Y, 2 is Z, and any other value is drawn as W.</param>
    /// <param name="value">The current axis value.</param>
    /// <param name="id">The stable identity of this axis within the GUI tree.</param>
    /// <param name="result">Receives the edited or scrubbed value.</param>
    /// <param name="mixed">True when the axis holds differing values across the selection.</param>
    /// <param name="delayed">Reports a change only once the user commits typed text; dragging the prefix is ignored.</param>
    /// <returns>True when the prefix was dragged or the field edited; <paramref name="result"/> holds the value.</returns>
    public static bool AxisField(Gui gui, int index, double value, string id, out double result, bool mixed = false,
        bool delayed = false)
    {
        var style = new FormStyle(gui);
        var original = value;
        using (gui.Node(style.FontSize, style.RowHeight, $"{id}/axis").AlignContentY(0.5f).Enter())
        {
            var render = gui.Pass == Pass.Pass2Render;
            var hot = render && gui.GetInteractable().OnHover();
            if (render && gui.GetInteractable().OnDrag(out var drag) && !delayed)
            {
                value += (drag.FrameDelta.X - drag.FrameDelta.Y) * 0.01;
            }

            gui.DrawText(Axes[Math.Min(index, Axes.Length - 1)], style.FontSize - 1f, AxisColor(style, index, hot),
                centerInRect: false);
        }

        var committed = NumberEditor(gui, value, id, integral: false, float.MinValue, float.MaxValue, out result, mixed,
            delayed);
        return delayed ? committed : committed || !result.Equals(original);
    }

    /// <summary>The axis letter's color: its stylesheet hue for X, Y and Z, the dim ink for W, and the ink on hover.</summary>
    static Color AxisColor(FormStyle style, int index, bool hot)
    {
        if (hot)
        {
            return style.Ink;
        }

        return index switch
        {
            0 => style.AxisX,
            1 => style.AxisY,
            2 => style.AxisZ,
            _ => style.InkDim
        };
    }

    /// <summary>Edits each axis in turn; true when any changed, with <paramref name="values"/> updated.</summary>
    internal static bool EditAxes(Gui gui, string id, Span<double> values)
    {
        var changed = false;
        for (var i = 0; i < values.Length; i++)
        {
            if (!AxisField(gui, i, values[i], $"{id}/a{i}", out var next))
            {
                continue;
            }

            values[i] = next;
            changed = true;
        }

        return changed;
    }

    /// <summary>An edited number as the member's own type, saturating at the type's limits.</summary>
    internal static object ToNumber(double value, Type type)
    {
        try
        {
            return Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
        }
        catch (OverflowException)
        {
            return type.GetField(value < 0 ? "MinValue" : "MaxValue")!.GetValue(null)!;
        }
    }

    internal static (double Min, double Max) TypeRange(Type type) =>
        TypeRanges.TryGetValue(type, out var range) ? range : (float.MinValue, float.MaxValue);

    internal static bool IsIntegral(Type type) =>
        type == typeof(int) || type == typeof(long) || type == typeof(short) || type == typeof(byte)
        || type == typeof(sbyte) || type == typeof(uint) || type == typeof(ulong) || type == typeof(ushort);

    internal static bool IsNumeric(Type type) =>
        IsIntegral(type) || type == typeof(float) || type == typeof(double) || type == typeof(decimal);

    static void VectorRow(Gui gui, string id, string label, double[] parts, Action<float[]> set, FormField owner,
        FormRenderContext? context)
    {
        ArgumentNullException.ThrowIfNull(gui);
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(owner);

        Row(gui, label, id, () =>
        {
            if (!EditAxes(gui, id, parts))
            {
                return;
            }

            set(Array.ConvertAll(parts, part => (float)part));
            owner.Touch();
        }, context?.Modified(owner) == true);
    }
}
