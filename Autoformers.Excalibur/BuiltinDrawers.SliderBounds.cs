namespace Autoformers;

/// <summary>Resolves the limits a <c>[MinMaxSlider]</c> draws between.</summary>
static partial class BuiltinDrawers
{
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
}
