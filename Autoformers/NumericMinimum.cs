using System.Globalization;

namespace Autoformers;

/// <summary>Applies a numeric minimum without passing through a floating point conversion for integral values.</summary>
static class NumericMinimum
{
    static readonly IReadOnlyDictionary<Type, (decimal Min, decimal Max)> IntegralBounds = new Dictionary<Type, (decimal, decimal)>
    {
        [typeof(byte)] = (byte.MinValue, byte.MaxValue),
        [typeof(sbyte)] = (sbyte.MinValue, sbyte.MaxValue),
        [typeof(short)] = (short.MinValue, short.MaxValue),
        [typeof(ushort)] = (ushort.MinValue, ushort.MaxValue),
        [typeof(int)] = (int.MinValue, int.MaxValue),
        [typeof(uint)] = (uint.MinValue, uint.MaxValue),
        [typeof(long)] = (long.MinValue, long.MaxValue),
        [typeof(ulong)] = (ulong.MinValue, ulong.MaxValue),
    };

    public static Exception? Incompatibility(Type fieldType, MinValueAttribute minimum, (float Min, float Max)? range)
    {
        var value = EffectiveMinimum(minimum, range);
        fieldType = Nullable.GetUnderlyingType(fieldType) ?? fieldType;
        if (!IsNumeric(fieldType))
        {
            return new InvalidOperationException($"MinValue requires a numeric field, but '{fieldType}' is not numeric.");
        }

        if (range is { } bounds && value > bounds.Max)
        {
            return new InvalidOperationException($"MinValue {value} exceeds the field's Range maximum {bounds.Max}.");
        }

        if (fieldType == typeof(float) && value > float.MaxValue)
        {
            return new InvalidOperationException($"Minimum {value} exceeds the maximum value of '{fieldType}'.");
        }

        if (fieldType == typeof(decimal))
        {
            var exact = GetExactMinimum(minimum, range, value);
            if (exact is null && value >= (double)decimal.MinValue || exact > decimal.MaxValue)
            {
                return new InvalidOperationException($"Minimum {value} exceeds the maximum value of '{fieldType}'.");
            }
        }
        else if (IntegralBounds.TryGetValue(fieldType, out var integral))
        {
            var exact = GetExactMinimum(minimum, range, value);
            if (exact is { } exactValue ? decimal.Ceiling(exactValue) > integral.Max
                : value >= (double)integral.Min)
            {
                return new InvalidOperationException($"Minimum {value} exceeds the maximum value of '{fieldType}'.");
            }

            if (range is { } integralRange)
            {
                var lowestInteger = Math.Max(Math.Ceiling(value), (double)integral.Min);
                var highestInteger = Math.Min(Math.Floor(integralRange.Max), (double)integral.Max);
                if (lowestInteger > highestInteger)
                {
                    return new InvalidOperationException(
                        $"The minimum and Range maximum leave no representable '{fieldType}' value.");
                }
            }
        }

        return null;
    }

    public static object Clamp(object value, Type fieldType, MinValueAttribute minimum,
        (float Min, float Max)? range)
    {
        var minimumValue = EffectiveMinimum(minimum, range);
        fieldType = Nullable.GetUnderlyingType(fieldType) ?? fieldType;
        if (fieldType == typeof(double))
        {
            var current = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            return double.IsNaN(current) || current < minimumValue ? minimumValue : current;
        }

        if (fieldType == typeof(float))
        {
            var current = Convert.ToSingle(value, CultureInfo.InvariantCulture);
            if (float.IsNaN(current) || current < minimumValue)
            {
                var result = (float)minimumValue;
                return result < minimumValue ? MathF.BitIncrement(result) : result;
            }

            return current;
        }

        if (IntegralBounds.TryGetValue(fieldType, out var bounds))
        {
            if (minimumValue < (double)bounds.Min)
            {
                return value;
            }

            var decimalMinimum = GetExactMinimum(minimum, range, minimumValue)
                ?? Convert.ToDecimal(minimumValue, CultureInfo.InvariantCulture);
            var integralMinimum = decimal.Ceiling(decimalMinimum);
            if (integralMinimum > bounds.Max)
            {
                throw new InvalidOperationException($"Minimum {minimumValue} exceeds the maximum value of '{fieldType}'.");
            }

            var current = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
            return Convert.ChangeType(Math.Max(current, Math.Max(integralMinimum, bounds.Min)), fieldType,
                CultureInfo.InvariantCulture);
        }

        if (fieldType == typeof(decimal))
        {
            if (minimumValue < (double)decimal.MinValue)
            {
                return value;
            }

            var decimalMinimum = GetExactMinimum(minimum, range, minimumValue)
                ?? Convert.ToDecimal(minimumValue, CultureInfo.InvariantCulture);
            var current = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
            return Math.Max(current, decimalMinimum);
        }

        throw new InvalidOperationException($"MinValue requires a numeric field, but '{fieldType}' is not numeric.");
    }

    static double EffectiveMinimum(MinValueAttribute minimum, (float Min, float Max)? range) =>
        Math.Max(minimum.Minimum, range?.Min ?? double.NegativeInfinity);

    static decimal? GetExactMinimum(MinValueAttribute minimum, (float Min, float Max)? range, double effectiveMinimum)
    {
        if (range is { } bounds && bounds.Min > minimum.Minimum)
        {
            return decimal.TryParse(bounds.Min.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float,
                CultureInfo.InvariantCulture, out var rangeMinimum) ? rangeMinimum : null;
        }

        return minimum.ExactMinimum ?? (decimal.TryParse(effectiveMinimum.ToString("R", CultureInfo.InvariantCulture),
            NumberStyles.Float, CultureInfo.InvariantCulture, out var exact) ? exact : null);
    }

    static bool IsNumeric(Type type) => type == typeof(byte) || type == typeof(sbyte) || type == typeof(short)
        || type == typeof(ushort) || type == typeof(int) || type == typeof(uint) || type == typeof(long)
        || type == typeof(ulong) || type == typeof(float) || type == typeof(double) || type == typeof(decimal);
}
