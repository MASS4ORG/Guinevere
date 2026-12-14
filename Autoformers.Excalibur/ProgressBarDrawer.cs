namespace Autoformers;

/// <summary>Shows a numeric field's current value as a progress bar beneath its editor.</summary>
sealed class ProgressBarDrawer : IAttributeDrawer
{
    internal static readonly ProgressBarDrawer Instance = new();

    public int Order => 50;

    public void Draw(Gui gui, FormField field, Attribute attribute, string id, FormRenderContext context, Action next)
    {
        using (gui.Node(-1, -1, $"{id}/progress").ExpandWidth().Direction(Axis.Vertical).Gap(3f).Enter())
        {
            next();
            // Resolved once per frame so a failing bound is reported once, not once per pass.
            var fraction = context.Presented($"{id}/progress/value", gui.Pass,
                () => Fraction(field, (ProgressBarAttribute)attribute));
            gui.ProgressBar(fraction, id: $"{id}/progress/bar").Height(6f).Width(Size.Expand());
        }
    }

    /// <summary>The bar's fill for the current value, or null when the value or its bounds cannot be shown.</summary>
    internal static float? Fraction(FormField field, ProgressBarAttribute range)
    {
        if (!TryResolveBounds(field, range, out var min, out var max))
        {
            return null;
        }
        var valueType = Nullable.GetUnderlyingType(field.ValueType) ?? field.ValueType;
        if (!FormControls.IsNumeric(valueType))
        {
            Report(field, new InvalidOperationException(
                $"A progress bar requires a numeric value, but '{field.ValueType}' is not numeric."));
            return null;
        }

        if (!ValidBounds(field, range, min, max))
        {
            return null;
        }

        if (field.HasMixedValue || field.GetValue() is not { } value)
        {
            return null;
        }

        return ToFraction(field, value, min, max);
    }

    static bool ValidBounds(FormField field, ProgressBarAttribute range, double min, double max)
    {
        if (double.IsFinite(min) && double.IsFinite(max) && max > min)
        {
            return true;
        }
        Report(field, new ArgumentOutOfRangeException(nameof(range), "Progress bar bounds must be finite and increasing."));
        return false;
    }

    /// <summary>Reads bounds from their fields or methods; false when a named bound cannot be resolved.</summary>
    static bool TryResolveBounds(FormField field, ProgressBarAttribute range, out double min, out double max)
    {
        min = range.Min;
        max = range.Max;
        if (range.MinGetter is not null && !PresentationMember.TryNumber(field, range.MinGetter, out min))
        {
            return false;
        }
        return range.MaxGetter is null || PresentationMember.TryNumber(field, range.MaxGetter, out max);
    }

    static float? ToFraction(FormField field, object value, double min, double max)
    {
        try
        {
            var number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            if (!double.IsFinite(number))
            {
                Report(field, new ArgumentOutOfRangeException(nameof(value), "Progress bar values must be finite."));
                return null;
            }

            var fraction = (number - min) / (max - min);
            if (!double.IsFinite(fraction) || fraction > float.MaxValue || fraction < -float.MaxValue)
            {
                Report(field, new ArgumentOutOfRangeException(nameof(value), "Progress bar fraction is outside the representable range."));
                return null;
            }

            return (float)fraction;
        }
        catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException)
        {
            Report(field, ex);
            return null;
        }
    }

    static void Report(FormField field, Exception exception) =>
        field.Options.FailureReporter?.Invoke(new FormFailure(
            FormFailureKind.Presentation, field.Target, field.Name, exception));
}
