using System.Globalization;

namespace Autoformers;

/// <summary>
/// Resolves <c>[Range]</c> limits live, so a limit that names a member of the owner follows it. A limit that cannot
/// be read is reported and refuses writes, like a <c>[MinValue]</c> bound that cannot be read.
/// </summary>
public sealed partial class FormField
{
    RangeAttribute? DeclaredRange => Attribute<RangeAttribute>() ?? _inheritedRange;

    /// <summary>Whether a <c>[Range]</c> limit is read from a member, so each owner of a shared field clamps itself.</summary>
    bool HasRangeGetter => DeclaredRange is { MinGetter: not null } or { MaxGetter: not null };

    /// <summary>
    /// Reads the <c>[Range]</c> limits now. A shared field reports the overlap of its owners' ranges.
    /// </summary>
    /// <param name="range">The limits, or null when the field has no <c>[Range]</c>.</param>
    /// <returns>False, after reporting, when a member limit cannot be read or the limits are inverted.</returns>
    internal bool TryCurrentRange(out (double Min, double Max)? range)
    {
        range = null;
        if (_sources is { } sources)
        {
            return TryOverlap(sources, out range);
        }

        if (DeclaredRange is not { } declared)
        {
            return true;
        }

        double low = declared.Min;
        double high = declared.Max;
        if (declared.MinGetter is { } minGetter && !PresentationMember.TryNumber(this, minGetter, out low)
            || declared.MaxGetter is { } maxGetter && !PresentationMember.TryNumber(this, maxGetter, out high))
        {
            return false;
        }

        if (low > high)
        {
            Options.Report(FormFailureKind.Validation, Target, Name, new InvalidOperationException(
                $"Range limits must not be inverted, but resolved to {low} to {high}."));
            return false;
        }

        range = (low, high);
        return true;
    }

    static bool TryOverlap(IReadOnlyList<FormField> sources, out (double Min, double Max)? range)
    {
        range = null;
        foreach (var source in sources)
        {
            if (!source.TryCurrentRange(out var own))
            {
                return false;
            }

            if (own is { } limits)
            {
                range = range is { } merged
                    ? (Math.Max(merged.Min, limits.Min), Math.Min(merged.Max, limits.Max))
                    : limits;
            }
        }

        return true;
    }

    /// <summary>
    /// Moves a numeric <paramref name="value"/> into the live <c>[Range]</c> limits; a value that is not numeric is
    /// left alone. False, after reporting, when the limits cannot be read or the clamped value does not fit the field.
    /// </summary>
    bool TryClampToRange(ref object? value)
    {
        if (!TryCurrentRange(out var range))
        {
            return false;
        }

        if (range is not { } limits || value is null || !TryConvertNumericCandidate(value, out var number))
        {
            return true;
        }

        var type = Nullable.GetUnderlyingType(ValueType) ?? ValueType;
        var whole = type != typeof(float) && type != typeof(double) && type != typeof(decimal);
        try
        {
            var current = Convert.ToDouble(number, CultureInfo.InvariantCulture);
            var min = whole ? Math.Ceiling(limits.Min) : limits.Min;
            var max = whole ? Math.Floor(limits.Max) : limits.Max;
            value = Convert.ChangeType(Math.Clamp(current, min, Math.Max(min, max)), type, CultureInfo.InvariantCulture);
            return true;
        }
        catch (Exception exception) when (exception is OverflowException or InvalidCastException)
        {
            Options.Report(FormFailureKind.Validation, Target, Name, exception);
            return false;
        }
    }
}
