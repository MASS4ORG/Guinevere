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
            var fraction = Fraction(field, (ProgressBarAttribute)attribute);
            gui.ProgressBar(fraction, id: $"{id}/progress/bar").Height(6f).Width(Size.Expand());
        }
    }

    internal static float? Fraction(FormField field, ProgressBarAttribute range)
    {
        var valueType = Nullable.GetUnderlyingType(field.ValueType) ?? field.ValueType;
        if (!FormControls.IsNumeric(valueType))
        {
            Report(field, new InvalidOperationException(
                $"A progress bar requires a numeric value, but '{field.ValueType}' is not numeric."));
            return null;
        }

        if (!float.IsFinite(range.Min) || !float.IsFinite(range.Max) || range.Max <= range.Min)
        {
            Report(field, new ArgumentOutOfRangeException(nameof(range), "Progress bar bounds must be finite and increasing."));
            return null;
        }

        if (field.HasMixedValue || field.GetValue() is not { } value)
        {
            return null;
        }

        try
        {
            var number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            if (!double.IsFinite(number))
            {
                Report(field, new ArgumentOutOfRangeException(nameof(value), "Progress bar values must be finite."));
                return null;
            }

            var fraction = (number - range.Min) / ((double)range.Max - range.Min);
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
