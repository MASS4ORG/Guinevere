using System.Globalization;

namespace Autoformers;

/// <summary>
/// Resolves <c>[MinValue]</c> and <c>[MaxValue]</c> bounds, reading member-referenced bounds live from each owner.
/// A bound that cannot be read is reported and refuses writes, like a bound that conflicts with its field.
/// </summary>
public sealed partial class FormField
{
    /// <summary>
    /// The inclusive minimum from <c>[MinValue]</c>, or null when none is set or its member cannot be read. A shared
    /// field reports the highest minimum of its owners.
    /// </summary>
    public double? Minimum => CurrentBounds().Minimum;

    /// <summary>
    /// The inclusive maximum from <c>[MaxValue]</c>, or null when none is set or its member cannot be read. A shared
    /// field reports the lowest maximum of its owners.
    /// </summary>
    [PublicAPI]
    public double? Maximum => CurrentBounds().Maximum;

    /// <summary>Both bounds from one read of each member, so a caller sees a consistent pair.</summary>
    internal (double? Minimum, double? Maximum) CurrentBounds()
    {
        if (_sources is { } sources)
        {
            var all = sources.Select(static source => source.CurrentBounds()).ToArray();
            return (all.Select(static bounds => bounds.Minimum).Where(static value => value is not null).Max(),
                all.Select(static bounds => bounds.Maximum).Where(static value => value is not null).Min());
        }

        return TryResolveBounds(out var minimum, out var maximum) ? (minimum?.Minimum, maximum?.Maximum) : (null, null);
    }

    RangeAttribute? _inheritedRange;
    (MinValueAttribute? Minimum, MaxValueAttribute? Maximum, Exception? MinimumFailure, Exception? MaximumFailure)
        _elementBounds;

    /// <summary>
    /// Reads <c>[MinValue]</c>, <c>[MaxValue]</c> and <c>[Range]</c> from the member and reports any that its type
    /// cannot honour. On a list they bound its elements, not the list, so the list itself is never clamped.
    /// </summary>
    void BindBounds(MemberMetadata metadata, object target, FormOptions options)
    {
        var minimum = metadata.GetAttribute<MinValueAttribute>();
        var maximum = metadata.GetAttribute<MaxValueAttribute>();
        (float, float)? range = metadata.GetAttribute<RangeAttribute>() is { } declared
            ? (declared.Min, declared.Max)
            : null;
        var boundType = ListElementType(ValueType) ?? ValueType;
        var minimumFailure = minimum is null ? null : NumericMinimum.Incompatibility(boundType, minimum, range);
        var maximumFailure = maximum is null ? null : NumericMinimum.MaximumIncompatibility(boundType, maximum, range);
        maximumFailure ??= BoundsOrderFailure(minimum, maximum);
        if (minimumFailure is not null)
        {
            options.Report(FormFailureKind.Validation, target, Name, minimumFailure);
        }

        if (maximumFailure is not null)
        {
            options.Report(FormFailureKind.Validation, target, Name, maximumFailure);
        }

        if (ListElementType(ValueType) is not null)
        {
            _elementBounds = (minimum, maximum, minimumFailure, maximumFailure);
            return;
        }

        (_minimum, _maximum, _minimumFailure, _maximumFailure) = (minimum, maximum, minimumFailure, maximumFailure);
    }

    /// <summary>Applies the bounds and range of the list <paramref name="collection"/> to this element.</summary>
    internal void InheritElementBounds(FormField collection)
    {
        (_minimum, _maximum, _minimumFailure, _maximumFailure) = collection._elementBounds;
        _inheritedRange = collection.Attribute<RangeAttribute>();
    }

    /// <summary>Whether a bound is read from a member, so each owner of a shared field clamps for itself.</summary>
    bool HasMemberBound => _minimum?.Expression is not null || _maximum?.Expression is not null;

    /// <summary>
    /// Reads the current bounds from this field's owner. Returns false, after reporting, when a member bound cannot be
    /// read or the resolved bounds conflict with the field type, <c>[Range]</c> or each other.
    /// </summary>
    bool TryResolveBounds(out MinValueAttribute? minimum, out MaxValueAttribute? maximum)
    {
        minimum = _minimum;
        maximum = _maximum;
        if (!HasMemberBound)
        {
            return true;
        }

        try
        {
            if (_minimum?.Expression is { } low)
            {
                minimum = ToMinimum(ReadBound(low));
            }

            if (_maximum?.Expression is { } high)
            {
                maximum = ToMaximum(ReadBound(high));
            }

            var range = Range;
            var failure = (minimum is null ? null : NumericMinimum.Incompatibility(ValueType, minimum, range))
                ?? (maximum is null ? null : NumericMinimum.MaximumIncompatibility(ValueType, maximum, range))
                ?? BoundsOrderFailure(minimum, maximum);
            if (failure is null)
            {
                return true;
            }

            Options.Report(FormFailureKind.Validation, Target, Name, failure);
        }
        catch (Exception exception) when (exception is InvalidOperationException or InvalidCastException
            or FormatException or OverflowException or ArgumentOutOfRangeException)
        {
            Options.Report(FormFailureKind.Validation, Target, Name, exception);
        }

        minimum = null;
        maximum = null;
        return false;
    }

    object ReadBound(string reference) =>
        PresentationMember.TryRead(this, reference, out var value)
            ? value ?? throw new InvalidOperationException($"Bound member '{reference}' returned null.")
            : throw new InvalidOperationException($"Bound member '{reference}' could not be read.");

    static MinValueAttribute ToMinimum(object value) => value switch
    {
        sbyte or byte or short or ushort or int or long =>
            new MinValueAttribute(Convert.ToInt64(value, CultureInfo.InvariantCulture)),
        uint or ulong => new MinValueAttribute(Convert.ToUInt64(value, CultureInfo.InvariantCulture)),
        _ => new MinValueAttribute(Convert.ToDouble(value, CultureInfo.InvariantCulture)),
    };

    static MaxValueAttribute ToMaximum(object value) => value switch
    {
        sbyte or byte or short or ushort or int or long =>
            new MaxValueAttribute(Convert.ToInt64(value, CultureInfo.InvariantCulture)),
        uint or ulong => new MaxValueAttribute(Convert.ToUInt64(value, CultureInfo.InvariantCulture)),
        _ => new MaxValueAttribute(Convert.ToDouble(value, CultureInfo.InvariantCulture)),
    };
}
