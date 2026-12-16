namespace Autoformers;

/// <summary>The drawer for <see cref="NumericRange{T}"/> values.</summary>
static partial class BuiltinDrawers
{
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
            (limitMin, limitMax) = PresentedBounds(gui, field, id, context, FormControls.TypeRange(type));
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
                limitMin, maximum, out var nextMinimum, width: new FormStyle(gui).FontSize * 6f);
            changed |= FormControls.NumberEditor(gui, maximum, $"{id}/maximum-field", FormControls.IsIntegral(type),
                minimum, limitMax, out var nextMaximum, width: new FormStyle(gui).FontSize * 6f);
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
            var (shownLow, shownHigh) = ((float)minimum, (float)maximum);
            var (low, high) = (shownLow, shownHigh);
            gui.RangeSlider(ref low, ref high, (float)limitMin, (float)limitMax,
                step: FormControls.IsIntegral(type) ? 1f : 0f, showValue: true, id: $"{id}/range")
                .Width(Size.Expand()).Height(new FormStyle(gui).RowHeight);
            var lowChanged = !low.Equals(shownLow);
            var highChanged = !high.Equals(shownHigh);
            if (gui.Pass == Pass.Pass2Render && (lowChanged || highChanged))
            {
                ApplySliderChanges(field, rangeType, type, lowChanged, highChanged, low, high, limitMin, limitMax);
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
}
