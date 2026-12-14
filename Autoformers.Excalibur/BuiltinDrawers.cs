namespace Autoformers;

/// <summary>The fallback drawers for booleans, text, enums and numbers, plus the read-only summary.</summary>
static class BuiltinDrawers
{
    sealed record EnumMetadata(string[] Names, string[] Labels);

    static readonly ConditionalWeakTable<Type, EnumMetadata> EnumMetadataByType = [];

    static readonly IPropertyDrawer Boolean = new PrimitiveDrawer(static (gui, field, _, _, _) => DrawBool(gui, field));
    static readonly IPropertyDrawer Text = new PrimitiveDrawer(
        static (gui, field, _, id, context) => DrawString(gui, field, id, context));
    static readonly IPropertyDrawer Number =
        new PrimitiveDrawer(static (gui, field, type, id, context) => DrawNumber(gui, field, type, id, context),
            numeric: true);
    static readonly IPropertyDrawer NumericRange = new RangeDrawer();
    static readonly IPropertyDrawer Enumeration = new PrimitiveDrawer(DrawEnum);

    /// <summary>The value as dim text, for read-only fields and types with no editor.</summary>
    internal static readonly IPropertyDrawer Summary = new PrimitiveDrawer(static (gui, field, _, _, _) =>
    {
        var style = new FormStyle(gui);
        gui.DrawText(field.HasMixedValue ? "—" : field.GetValue()?.ToString() ?? "—",
            style.FontSize, style.InkDim, centerInRect: false);
    });

    /// <summary>The built-in drawer for a value type; the summary when there is none.</summary>
    internal static IPropertyDrawer For(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(NumericRange<>) ? NumericRange
            : type == typeof(bool) ? Boolean
            : type == typeof(string) ? Text
            : type.IsEnum ? Enumeration
            : FormControls.IsNumeric(type) ? Number
            : Summary;
    }

    static void DrawBool(Gui gui, FormField field)
    {
        // Checkbox builds its own nodes, so it runs in both passes; only the render pass writes.
        var value = !field.HasMixedValue && field.GetValue() is true;
        var indicator = new FormStyle(gui).FontSize + 2f;
        using (gui.Node(Size.FitContent(), Size.FitContent()).Enter())
        {
            gui.CurrentNodeScope.Set(ControlStyles.Value<ControlIndicatorSize, float>(indicator));
            if (gui.Checkbox(ref value, mixed: field.HasMixedValue))
            {
                field.SetValue(value);
            }
        }
    }

    static void DrawString(Gui gui, FormField field, string id, FormRenderContext context)
    {
        var style = new FormStyle(gui);
        var current = field.HasMixedValue ? string.Empty : field.GetValue() as string ?? string.Empty;
        var delayed = field.Attribute<DelayedAttribute>() is not null;
        var next = delayed ? context.DelayedText(id, current) : current;
        var placeholder = field.HasMixedValue ? "—" : "";
        gui.CurrentNodeScope.Set(ControlStyles.Value<ControlFontSize, float>(style.FontSize));
        if (field.Attribute<TextAreaAttribute>() is { } area)
        {
            DrawTextArea(gui, field, id, area, current, placeholder, delayed, ref next);
        }
        else
        {
            DrawTextInput(gui, field, id, placeholder, style.RowHeight, delayed, context, ref next);
        }

        if (delayed)
        {
            context.SetDelayedText(id, next);
        }
        else if (!string.Equals(next, current, StringComparison.Ordinal))
        {
            field.SetValue(next);
        }
    }

    static void DrawTextArea(Gui gui, FormField field, string id, TextAreaAttribute area, string current,
        string placeholder, bool delayed, ref string next)
    {
        var input = gui.TextArea(ref next, placeholder, id: $"{id}/text").Width(Size.Expand())
            .Height(TextAreaHeight(gui, current, area)).Padding(4);
        if (delayed && gui.Pass == Pass.Pass2Render && input.Submitted)
        {
            field.SetValue(next);
        }
    }

    static void DrawTextInput(Gui gui, FormField field, string id, string placeholder, float rowHeight, bool delayed,
        FormRenderContext context, ref string next)
    {
        var input = gui.TextInput(ref next, placeholder, id: $"{id}/text").Width(Size.Expand()).Height(rowHeight)
            .Padding(4);
        if (delayed && gui.Pass == Pass.Pass2Render && input.Submitted)
        {
            field.SetValue(next);
            context.SetDelayedText(id, next);
        }
    }

    /// <summary>
    /// A text area's height: its explicit lines clamped to <c>[TextArea]</c>'s range, never shorter than a row.
    /// Past the maximum the area scrolls.
    /// </summary>
    internal static float TextAreaHeight(Gui gui, string text, TextAreaAttribute area)
    {
        var style = new FormStyle(gui);
        var lines = Math.Clamp(text.Count(static c => c == '\n') + 1, area.MinLines, area.MaxLines);
        return Math.Max(style.RowHeight, lines * style.FontSize * 1.4f + 8f);
    }

    /// <summary>The row height a field's editor needs: taller for a <c>[TextArea]</c>, otherwise the default.</summary>
    static float? RowHeightFor(Gui gui, FormField field, bool readOnly) =>
        field.Attribute<TextAreaAttribute>() is { } area && !readOnly
            ? TextAreaHeight(gui, field.GetValue() as string ?? string.Empty, area)
            : null;

    static void DrawEnum(Gui gui, FormField field, Type type, string id, FormRenderContext context)
    {
        var style = new FormStyle(gui);
        var metadata = EnumMetadataByType.GetValue(type, static t =>
        {
            var names = Enum.GetNames(t);
            return new EnumMetadata(names,
                [.. names.Select(name => t.GetField(name)?.GetCustomAttribute<EnumLabelAttribute>()?.Label ?? name)]);
        });
        var labels = context.Translate is { } translate ? [.. metadata.Labels.Select(translate)] : metadata.Labels;
        var current = field.GetValue() as Enum ?? (Enum)Enum.ToObject(type, 0);
        var presentation = field.Attribute<EnumButtonsAttribute>() is not null
            ? EnumPresentation.ToggleButtons
            : field.Attribute<EnumPagingAttribute>() is not null ? EnumPresentation.Paging : EnumPresentation.Dropdown;
        Content Display(Enum option)
        {
            var index = Array.IndexOf(metadata.Names, option.ToString());
            return index >= 0 ? labels[index]
                : option.Equals(Enum.ToObject(type, 0)) && type.IsDefined(typeof(FlagsAttribute), false)
                    ? context.Translate?.Invoke("None") ?? "None" : option.ToString();
        }
        bool Mixed(Enum option)
        {
            var first = EnumSelection.Contains(current, option);
            return field.Sources.Any(source => source.GetValue() is Enum own
                && EnumSelection.Contains(own, option) != first);
        }

        gui.CurrentNodeScope.Set(ControlStyles.Value<ControlFontSize, float>(style.FontSize));
        gui.EnumDropdown(current, out _, out var changes, presentation, Display, mixed: field.HasMixedValue,
            isMixed: Mixed, id: $"{id}/enum").Width(Size.Expand()).Height(style.RowHeight);
        ApplyEnumChanges(field, changes, presentation);
    }

    static void ApplyEnumChanges(FormField field, IReadOnlyList<SelectionChange<Enum>> changes,
        EnumPresentation presentation)
    {
        foreach (var change in changes)
        {
            if (presentation == EnumPresentation.Paging)
            {
                field.SetValue(change.Item);
            }
            else
            {
                foreach (var source in field.Sources)
                {
                    if (source.GetValue() is Enum own)
                    {
                        source.SetValue(EnumSelection.Apply(own, change));
                    }
                }
            }
        }
    }

    static void DrawNumber(Gui gui, FormField field, Type type, string id, FormRenderContext context)
    {
        var current = Convert.ToDouble(field.GetValue() ?? 0, CultureInfo.InvariantCulture);
        var (min, max) = NumberBounds(field, FormControls.TypeRange(type));
        if (field.Attribute<DelayedAttribute>() is not null)
        {
            DrawDelayedNumber(gui, field, type, id, current, min, max);
            return;
        }

        if (field.Attribute<MinMaxSliderAttribute>() is { } slider)
        {
            if (DrawNumberSlider(gui, field, type, id, current, min, max, slider, context))
            {
                return;
            }
        }

        DrawNumberEditor(gui, field, type, id, current, min, max);
    }

    static void DrawDelayedNumber(Gui gui, FormField field, Type type, string id, double current, double min,
        double max)
    {
        var style = new FormStyle(gui);
        var delayedValue = current;
        gui.CurrentNodeScope.Set(ControlStyles.Value<ControlFontSize, float>(style.FontSize));
        var integral = FormControls.IsIntegral(type);
        var input = gui.NumberField(ref delayedValue, integral ? 1d : 0.01d, min, max,
            format: integral ? "0" : "0.###", mixed: field.HasMixedValue, id: $"{id}/num");
        input.AlignContentX(1f).Width(Size.Expand()).Height(style.RowHeight).Padding(4);
        if (gui.Pass == Pass.Pass2Render && input.Submitted)
        {
            field.SetValue(FormControls.ToNumber(delayedValue, type));
        }
    }

    static bool DrawNumberSlider(Gui gui, FormField field, Type type, string id, double current, double min,
        double max, MinMaxSliderAttribute slider, FormRenderContext context)
    {
        if (!PresentedSliderBounds(context, gui.Pass, id, field, slider, out var sliderMin, out var sliderMax))
        {
            return false;
        }
        var boundedMin = Math.Max(min, sliderMin);
        var boundedMax = Math.Min(max, sliderMax);
        if (boundedMin > boundedMax)
        {
            return false;
        }

        var value = (float)Math.Clamp(current, boundedMin, boundedMax);
        var control = gui.Slider(ref value, (float)boundedMin, (float)boundedMax,
            step: FormControls.IsIntegral(type) ? 1f : 0f, showValue: true, id: $"{id}/slider")
            .Width(Size.Expand()).Height(new FormStyle(gui).RowHeight);
        double edited = value;
        var fieldChanged = slider.ShowFields && FormControls.NumberEditor(gui, value, $"{id}/num",
            FormControls.IsIntegral(type), boundedMin, boundedMax, out edited, field.HasMixedValue);
        if (gui.Pass == Pass.Pass2Render && (control.Changed || fieldChanged))
        {
            field.SetValue(FormControls.ToNumber(fieldChanged ? edited : value, type));
        }

        return true;
    }

    /// <summary>The slider's limits for this frame, resolved once so both passes choose the same editor.</summary>
    internal static bool PresentedSliderBounds(FormRenderContext context, Pass pass, string id, FormField field,
        MinMaxSliderAttribute slider, out double min, out double max)
    {
        var (valid, lower, upper) = context.Presented($"{id}/slider-bounds", pass, () =>
        {
            var resolved = SliderBounds(field, slider, out var low, out var high);
            return (resolved, low, high);
        });
        min = lower;
        max = upper;
        return valid;
    }

    /// <summary>The slider's limits; false when a reference fails or the limits are not finite and ascending.</summary>
    internal static bool SliderBounds(FormField field, MinMaxSliderAttribute slider, out double min, out double max)
    {
        min = slider.Min;
        max = slider.Max;
        var resolved = slider.MinMaxGetter is { } both
            ? TryRangeBounds(field, both, out min, out max)
            : TryEndpoint(field, slider.MinGetter, ref min) && TryEndpoint(field, slider.MaxGetter, ref max);
        if (!resolved)
        {
            return false;
        }

        if (double.IsFinite(min) && double.IsFinite(max) && max > min)
        {
            return true;
        }

        PresentationMember.Report(field,
            $"MinMaxSlider limits must be finite and increasing, but resolved to {min} to {max}.");
        return false;
    }

    /// <summary>One endpoint from its member reference; without a reference the fixed limit stands.</summary>
    static bool TryEndpoint(FormField field, string? getter, ref double endpoint) =>
        getter is null || PresentationMember.TryNumber(field, getter, out endpoint);

    static bool TryRangeBounds(FormField field, string member, out double min, out double max)
    {
        min = 0;
        max = 0;
        if (!PresentationMember.TryRead(field, member, out var range) || range is null)
        {
            return false;
        }

        try
        {
            var lower = RangeComponent(range, "Minimum", "X");
            var upper = RangeComponent(range, "Maximum", "Y");
            if (lower is null || upper is null)
            {
                return false;
            }
            min = Convert.ToDouble(lower, CultureInfo.InvariantCulture);
            max = Convert.ToDouble(upper, CultureInfo.InvariantCulture);
            return true;
        }
        catch (Exception exception) when (IsRangeFailure(exception))
        {
            field.Options.FailureReporter?.Invoke(new FormFailure(FormFailureKind.Presentation, field.Target,
                field.Name, exception));
            return false;
        }
    }

    /// <summary>A range's bound: its named property when it has one, otherwise the field with the given name.</summary>
    static object? RangeComponent(object range, string property, string field)
    {
        var type = range.GetType();
        return type.GetProperty(property)?.GetValue(range) ?? type.GetField(field)?.GetValue(range);
    }

    static bool IsRangeFailure(Exception exception) =>
        exception is InvalidCastException or FormatException or OverflowException or TargetInvocationException;

    static void DrawNumberEditor(Gui gui, FormField field, Type type, string id, double current, double min,
        double max)
    {
        if (FormControls.NumberEditor(gui, current, $"{id}/num", FormControls.IsIntegral(type), min, max,
                out var edited, field.HasMixedValue))
        {
            field.SetValue(FormControls.ToNumber(edited, type));
        }
    }

    sealed class RangeDrawer : IPropertyDrawer
    {
        public void Draw(Gui gui, FormField field, string id, FormRenderContext context) =>
            FormControls.Row(gui, field.Label, id, () => DrawValue(gui, field, id, context), context.Modified(field),
                inlineField: field, context: context,
                suffix: field.Attribute<SuffixLabelAttribute>()?.Text);

        public bool DrawValue(Gui gui, FormField field, string id, FormRenderContext context)
        {
            var rangeType = Nullable.GetUnderlyingType(field.ValueType) ?? field.ValueType;
            var type = rangeType.GetGenericArguments()[0];
            if (context.IsReadOnly(id, field, gui.Pass))
            {
                return Summary.DrawValue(gui, field, id, context);
            }

            if (!FormControls.IsNumeric(type) || field.GetValue() is not { } boxed)
            {
                return false;
            }

            var minimum = Convert.ToDouble(rangeType.GetProperty(nameof(NumericRange<int>.Minimum))!.GetValue(boxed),
                CultureInfo.InvariantCulture);
            var maximum = Convert.ToDouble(rangeType.GetProperty(nameof(NumericRange<int>.Maximum))!.GetValue(boxed),
                CultureInfo.InvariantCulture);
            if (!TryLimits(gui, field, id, context, type, out var limitMin, out var limitMax))
            {
                return false;
            }

            if (field.Attribute<MinMaxSliderAttribute>()?.ShowFields == true)
            {
                DrawSliders(gui, field, id, rangeType, type, minimum, maximum, limitMin, limitMax);
                return DrawRangeFields(gui, field, id, rangeType, type, minimum, maximum, limitMin, limitMax);
            }
            return DrawSliders(gui, field, id, rangeType, type, minimum, maximum, limitMin, limitMax);
        }

        /// <summary>The range's limits, narrowed by its slider; false when unresolved or inverted.</summary>
        static bool TryLimits(Gui gui, FormField field, string id, FormRenderContext context, Type type,
            out double limitMin, out double limitMax)
        {
            (limitMin, limitMax) = NumberBounds(field, FormControls.TypeRange(type));
            if (field.Attribute<MinMaxSliderAttribute>() is { } slider)
            {
                if (!PresentedSliderBounds(context, gui.Pass, id, field, slider, out var sliderMin, out var sliderMax))
                {
                    return false;
                }
                limitMin = Math.Max(limitMin, sliderMin);
                limitMax = Math.Min(limitMax, sliderMax);
            }

            return !(limitMin > limitMax);
        }

        static bool DrawRangeFields(Gui gui, FormField field, string id, Type rangeType, Type type,
            double minimum, double maximum, double limitMin, double limitMax)
        {
            var changed = false;
            changed |= FormControls.NumberEditor(gui, minimum, $"{id}/minimum-field", FormControls.IsIntegral(type),
                limitMin, maximum, out var nextMinimum);
            changed |= FormControls.NumberEditor(gui, maximum, $"{id}/maximum-field", FormControls.IsIntegral(type),
                minimum, limitMax, out var nextMaximum);
            if (gui.Pass == Pass.Pass2Render && changed)
            {
                ApplySliderChanges(field, rangeType, type, !nextMinimum.Equals(minimum),
                    !nextMaximum.Equals(maximum), nextMinimum, nextMaximum, limitMin, limitMax);
            }
            return true;
        }

        static bool DrawSliders(Gui gui, FormField field, string id, Type rangeType, Type type, double minimum,
            double maximum, double limitMin, double limitMax)
        {
            minimum = Math.Clamp(minimum, limitMin, limitMax);
            maximum = Math.Clamp(maximum, minimum, limitMax);
            var rowHeight = new FormStyle(gui).RowHeight;
            var minValue = (float)minimum;
            var minControl = gui.Slider(ref minValue, (float)limitMin, (float)maximum,
                step: FormControls.IsIntegral(type) ? 1f : 0f, showValue: true, id: $"{id}/minimum")
                .Width(Size.Expand()).Height(rowHeight);
            var maxValue = (float)maximum;
            var maxControl = gui.Slider(ref maxValue, minValue, (float)limitMax,
                step: FormControls.IsIntegral(type) ? 1f : 0f, showValue: true, id: $"{id}/maximum")
                .Width(Size.Expand()).Height(rowHeight);
            if (gui.Pass == Pass.Pass2Render && (minControl.Changed || maxControl.Changed))
            {
                ApplySliderChanges(field, rangeType, type, minControl.Changed, maxControl.Changed, minValue, maxValue,
                    limitMin, limitMax);
            }

            return true;
        }

        static void ApplySliderChanges(FormField field, Type rangeType, Type type, bool minimumChanged,
            bool maximumChanged, double minimum, double maximum, double limitMin, double limitMax)
        {
            foreach (var source in field.Sources)
            {
                if (source.GetValue() is not { } own)
                {
                    continue;
                }

                var ownMinimum = Convert.ToDouble(rangeType.GetProperty(nameof(NumericRange<int>.Minimum))!
                    .GetValue(own), CultureInfo.InvariantCulture);
                var ownMaximum = Convert.ToDouble(rangeType.GetProperty(nameof(NumericRange<int>.Maximum))!
                    .GetValue(own), CultureInfo.InvariantCulture);
                ownMinimum = Math.Clamp(ownMinimum, limitMin, limitMax);
                ownMaximum = Math.Clamp(ownMaximum, ownMinimum, limitMax);
                var nextMinimum = minimumChanged
                    ? Math.Clamp(minimum, limitMin, Math.Min(ownMaximum, limitMax))
                    : ownMinimum;
                var nextMaximum = maximumChanged
                    ? Math.Clamp(maximum, Math.Max(ownMinimum, limitMin), limitMax)
                    : ownMaximum;
                nextMinimum = Math.Min(nextMinimum, nextMaximum);
                nextMaximum = Math.Max(nextMaximum, nextMinimum);
                var next = Activator.CreateInstance(rangeType, FormControls.ToNumber(nextMinimum, type),
                    FormControls.ToNumber(nextMaximum, type));
                source.SetValue(next);
            }
        }
    }

    internal static (double Min, double Max) NumberBounds(FormField field,
        (double Min, double Max)? defaultBounds = null)
    {
        var (min, max) = field.Range ?? defaultBounds ?? (float.MinValue, float.MaxValue);
        if (field.Minimum is { } minimum)
        {
            min = Math.Max(min, minimum);
        }
        if (field.Maximum is { } maximum)
        {
            max = Math.Min(max, maximum);
        }

        return (min, max);
    }

    /// <summary>A drawer over one value-drawing routine, laid out as a labelled row.</summary>
    sealed class PrimitiveDrawer(Action<Gui, FormField, Type, string, FormRenderContext> draw, bool numeric = false)
        : IPropertyDrawer
    {
        public void Draw(Gui gui, FormField field, string id, FormRenderContext context)
        {
            var type = Nullable.GetUnderlyingType(field.ValueType) ?? field.ValueType;
            var readOnly = context.IsReadOnly(id, field, gui.Pass);
            FormControls.Row(gui, field.Label, id, () => DrawValue(gui, field, id, context), context.Modified(field),
                labelInteraction: numeric && !readOnly ? () => FormControls.ScrubLabel(gui, field, type) : null,
                height: RowHeightFor(gui, field, readOnly), suffix: field.Attribute<SuffixLabelAttribute>()?.Text,
                inlineField: field, context: context);
        }

        public bool DrawValue(Gui gui, FormField field, string id, FormRenderContext context)
        {
            if (context.IsReadOnly(id, field, gui.Pass) && !ReferenceEquals(this, Summary))
            {
                return Summary.DrawValue(gui, field, id, context);
            }

            draw(gui, field, Nullable.GetUnderlyingType(field.ValueType) ?? field.ValueType, id, context);
            return true;
        }
    }
}

/// <summary>Vector2, Vector3 and Vector4 as one row of per-axis scrub fields.</summary>
sealed class VectorDrawer : IPropertyDrawer
{
    internal static readonly VectorDrawer Instance = new();

    public void Draw(Gui gui, FormField field, string id, FormRenderContext context) =>
        FormControls.Row(gui, field.Label, id, () => DrawValue(gui, field, id, context), context.Modified(field),
            inlineField: field, context: context,
            suffix: field.Attribute<SuffixLabelAttribute>()?.Text);

    public bool DrawValue(Gui gui, FormField field, string id, FormRenderContext context)
    {
        if (field.ValueType == typeof(Vector2) && field.Attribute<MinMaxSliderAttribute>() is { } slider
            && BuiltinDrawers.PresentedSliderBounds(context, gui.Pass, id, field, slider, out var min, out var max))
        {
            DrawRange(gui, field, id, slider, min, max);
            return true;
        }
        var parts = Split(field.GetValue());
        for (var i = 0; i < parts.Length; i++)
        {
            var axis = i;
            var part = field.Project<object, double>(field.Label, value => Split(value)[axis], (value, updated) =>
            {
                var own = Split(value);
                own[axis] = updated;
                return Compose(Array.ConvertAll(own, p => (float)p));
            });
            if (FormControls.AxisField(gui, i, parts[i], $"{id}/a{i}", out var next, part.HasMixedValue))
            {
                part.SetValue(next);
            }
        }
        return true;
    }

    static void DrawRange(Gui gui, FormField field, string id, MinMaxSliderAttribute slider, double min, double max)
    {
        var value = field.GetValue() is Vector2 current ? current : default;
        var lower = Math.Clamp(value.X, (float)min, (float)max);
        var upper = Math.Clamp(value.Y, lower, (float)max);
        var lowControl = gui.Slider(ref lower, (float)min, upper, id: $"{id}/minimum").Width(Size.Expand());
        var highControl = gui.Slider(ref upper, lower, (float)max, id: $"{id}/maximum").Width(Size.Expand());
        if (gui.Pass == Pass.Pass2Render && (lowControl.Changed || highControl.Changed))
        {
            WriteRange(field, lower, upper, lowControl.Changed, highControl.Changed, (float)min, (float)max);
        }
        if (slider.ShowFields)
        {
            var lowChanged = FormControls.NumberEditor(gui, lower, $"{id}/minimum-field", false, min, upper,
                out var lowEdit, field.HasMixedValue);
            var highChanged = FormControls.NumberEditor(gui, upper, $"{id}/maximum-field", false, lower, max,
                out var highEdit, field.HasMixedValue);
            if (gui.Pass == Pass.Pass2Render && (lowChanged || highChanged))
            {
                WriteRange(field, (float)lowEdit, (float)highEdit, lowChanged, highChanged, (float)min, (float)max);
            }
        }
    }

    static void WriteRange(FormField field, float lower, float upper, bool lowChanged, bool highChanged,
        float min, float max)
    {
        foreach (var source in field.Sources)
        {
            var current = source.GetValue() is Vector2 vector ? vector : default;
            var nextLow = Math.Clamp(lowChanged ? lower : current.X, min, max);
            var nextHigh = Math.Clamp(highChanged ? upper : current.Y, nextLow, max);
            source.SetValue(new Vector2(nextLow, nextHigh));
        }
    }

    static double[] Split(object? value) => value switch
    {
        Vector2 v => [v.X, v.Y],
        Vector3 v => [v.X, v.Y, v.Z],
        Vector4 v => [v.X, v.Y, v.Z, v.W],
        _ => [],
    };

    static object Compose(float[] f) => f.Length switch
    {
        2 => new Vector2(f[0], f[1]),
        3 => new Vector3(f[0], f[1], f[2]),
        _ => new Vector4(f[0], f[1], f[2], f[3]),
    };
}

/// <summary>A color as a swatch and four byte fields, one per channel.</summary>
sealed class ColorDrawer : IPropertyDrawer
{
    internal static readonly ColorDrawer Instance = new();

    public void Draw(Gui gui, FormField field, string id, FormRenderContext context) =>
        FormControls.Row(gui, field.Label, id, () => DrawValue(gui, field, id, context), context.Modified(field),
            inlineField: field, context: context,
            suffix: field.Attribute<SuffixLabelAttribute>()?.Text);

    public bool DrawValue(Gui gui, FormField field, string id, FormRenderContext context)
    {
        var style = new FormStyle(gui);
        var color = field.GetValue() is Color value ? value : Color.Black;

        using (gui.Node(style.RowHeight, style.RowHeight, $"{id}/swatch").Enter())
        {
            if (gui.Pass == Pass.Pass2Render)
            {
                gui.DrawBackgroundRect(color, 2);
                gui.DrawRectBorder(gui.CurrentNode.Rect, style.Border, 1, 2);
            }
        }

        int[] channels = [color.R, color.G, color.B, color.A];
        for (var i = 0; i < channels.Length; i++)
        {
            var channel = i;
            var part = field.Project<Color, int>(field.Label, source => Channel(source, channel), (source, updated) =>
            {
                int[] own = [source.R, source.G, source.B, source.A];
                own[channel] = updated;
                return Color.FromArgb(own[3], own[0], own[1], own[2]);
            });
            if (FormControls.NumberEditor(gui, channels[i], $"{id}/c{i}", integral: true, 0, 255,
                    out var next, part.HasMixedValue))
            {
                part.SetValue((int)next);
            }
        }

        return true;
    }

    static int Channel(Color color, int channel) => channel switch
    {
        0 => color.R,
        1 => color.G,
        2 => color.B,
        _ => color.A,
    };
}

/// <summary>Shows a <c>[Tooltip]</c> when the field's row is hovered.</summary>
sealed class TooltipDrawer : IAttributeDrawer
{
    internal static readonly TooltipDrawer Instance = new();

    public void Draw(Gui gui, FormField field, Attribute attribute, string id, FormRenderContext context, Action next)
    {
        using (gui.Node(-1, -1, $"{id}/tooltip").ExpandWidth().Direction(Axis.Vertical).Enter())
        {
            next();
            gui.Tooltip(gui.CurrentNode, ((TooltipAttribute)attribute).Text);
        }
    }
}
