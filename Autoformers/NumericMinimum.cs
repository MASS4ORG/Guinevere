using System.Globalization;

namespace Autoformers;

/// <summary>Applies a numeric minimum without passing through a floating point conversion for integral values.</summary>
static class NumericMinimum
{
    static readonly HashSet<Type> NumericTypes =
    [typeof(byte), typeof(sbyte), typeof(short), typeof(ushort), typeof(int), typeof(uint), typeof(long),
        typeof(ulong), typeof(float), typeof(double), typeof(decimal)];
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
        if (!IsNumeric(fieldType) && !IsVector(fieldType))
        {
            return new InvalidOperationException($"MinValue requires a numeric field, but '{fieldType}' is not numeric.");
        }

        return RangeMinimumIncompatibility(range, value)
            ?? TypeMinimumIncompatibility(fieldType, minimum, range, value);
    }

    static Exception? TypeMinimumIncompatibility(Type fieldType, MinValueAttribute minimum,
        (float Min, float Max)? range, double value) =>
        FloatingMinimumIncompatibility(IsVector(fieldType) ? typeof(float) : fieldType, value)
        ?? DecimalMinimumIncompatibility(fieldType, minimum, range, value)
        ?? IntegralMinimumIncompatibility(fieldType, minimum, range, value);

    static Exception? RangeMinimumIncompatibility((float Min, float Max)? range, double value)
    {
        if (range is not { } bounds || value <= bounds.Max)
        {
            return null;
        }

        return new InvalidOperationException($"MinValue {value} exceeds the field's Range maximum {bounds.Max}.");
    }

    static Exception? FloatingMinimumIncompatibility(Type fieldType, double value) =>
        fieldType == typeof(float) && value > float.MaxValue
            ? new InvalidOperationException($"Minimum {value} exceeds the maximum value of '{fieldType}'.")
            : null;

    static Exception? DecimalMinimumIncompatibility(Type fieldType, MinValueAttribute minimum,
        (float Min, float Max)? range, double value)
    {
        if (fieldType != typeof(decimal))
        {
            return null;
        }

        var exact = GetExactMinimum(minimum, range, value);
        return exact is null && value >= (double)decimal.MinValue || exact > decimal.MaxValue
            ? new InvalidOperationException($"Minimum {value} exceeds the maximum value of '{fieldType}'.")
            : null;
    }

    static Exception? IntegralMinimumIncompatibility(Type fieldType, MinValueAttribute minimum,
        (float Min, float Max)? range, double value)
    {
        if (!IntegralBounds.TryGetValue(fieldType, out var integral))
        {
            return null;
        }

        var exact = GetExactMinimum(minimum, range, value);
        if (exact is { } exactValue ? decimal.Ceiling(exactValue) > integral.Max : value >= (double)integral.Min)
        {
            return new InvalidOperationException($"Minimum {value} exceeds the maximum value of '{fieldType}'.");
        }

        return HasRepresentableIntegralMinimum(fieldType, integral, range, value)
            ? null
            : new InvalidOperationException(
                $"The minimum and Range maximum leave no representable '{fieldType}' value.");
    }

    static bool HasRepresentableIntegralMinimum(Type fieldType, (decimal Min, decimal Max) integral,
        (float Min, float Max)? range, double value)
    {
        if (range is not { } bounds)
        {
            return true;
        }

        var lowestInteger = Math.Max(Math.Ceiling(value), (double)integral.Min);
        var highestInteger = Math.Min(Math.Floor(bounds.Max), (double)integral.Max);
        return lowestInteger <= highestInteger;
    }

    public static object Clamp(object value, Type fieldType, MinValueAttribute minimum,
        (float Min, float Max)? range)
    {
        var minimumValue = EffectiveMinimum(minimum, range);
        fieldType = Nullable.GetUnderlyingType(fieldType) ?? fieldType;
        if (IsVector(fieldType))
        {
            return ClampVector(value, FloatAtLeast(minimumValue), minimum: true);
        }
        if (fieldType == typeof(double))
        {
            return ClampMinimumDouble(value, minimumValue);
        }
        if (fieldType == typeof(float))
        {
            return ClampMinimumFloat(value, minimumValue);
        }
        if (IntegralBounds.TryGetValue(fieldType, out var bounds))
        {
            return ClampMinimumIntegral(value, fieldType, minimum, range, minimumValue, bounds);
        }
        if (fieldType == typeof(decimal))
        {
            return ClampMinimumDecimal(value, minimum, range, minimumValue);
        }

        throw new InvalidOperationException($"MinValue requires a numeric field, but '{fieldType}' is not numeric.");
    }

    static float FloatAtLeast(double minimumValue)
    {
        var result = (float)minimumValue;
        return result < minimumValue ? MathF.BitIncrement(result) : result;
    }

    static object ClampMinimumDouble(object value, double minimumValue)
    {
        var current = Convert.ToDouble(value, CultureInfo.InvariantCulture);
        return double.IsNaN(current) || current < minimumValue ? minimumValue : current;
    }

    static object ClampMinimumFloat(object value, double minimumValue)
    {
        var current = Convert.ToSingle(value, CultureInfo.InvariantCulture);
        if (float.IsNaN(current) || current < minimumValue)
        {
            return FloatAtLeast(minimumValue);
        }

        return current;
    }

    static object ClampMinimumIntegral(object value, Type fieldType, MinValueAttribute minimum,
        (float Min, float Max)? range, double minimumValue, (decimal Min, decimal Max) bounds)
    {
        if (minimumValue < (double)bounds.Min)
        {
            return value;
        }

        var integralMinimum = decimal.Ceiling(DecimalMinimum(minimum, range, minimumValue));
        if (integralMinimum > bounds.Max)
        {
            throw new InvalidOperationException($"Minimum {minimumValue} exceeds the maximum value of '{fieldType}'.");
        }

        var current = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        return Convert.ChangeType(Math.Max(current, Math.Max(integralMinimum, bounds.Min)), fieldType,
            CultureInfo.InvariantCulture);
    }

    static object ClampMinimumDecimal(object value, MinValueAttribute minimum, (float Min, float Max)? range,
        double minimumValue)
    {
        if (minimumValue < (double)decimal.MinValue)
        {
            return value;
        }

        var decimalMinimum = DecimalMinimum(minimum, range, minimumValue);
        var current = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        return Math.Max(current, decimalMinimum);
    }

    static decimal DecimalMinimum(MinValueAttribute minimum, (float Min, float Max)? range, double minimumValue) =>
        GetExactMinimum(minimum, range, minimumValue) ?? Convert.ToDecimal(minimumValue, CultureInfo.InvariantCulture);

    public static Exception? MaximumIncompatibility(Type fieldType, MaxValueAttribute maximum,
        (float Min, float Max)? range)
    {
        fieldType = Nullable.GetUnderlyingType(fieldType) ?? fieldType;
        if (!IsNumeric(fieldType) && !IsVector(fieldType))
        {
            return new InvalidOperationException(
                $"MaxValue requires a numeric field, but '{fieldType}' is not numeric.");
        }
        return MaximumRangeIncompatibility(IsVector(fieldType) ? typeof(float) : fieldType, maximum, range);
    }

    public static object ClampMaximum(object value, Type fieldType, MaxValueAttribute maximum,
        (float Min, float Max)? range)
    {
        var bound = EffectiveMaximum(maximum, range);
        fieldType = Nullable.GetUnderlyingType(fieldType) ?? fieldType;
        if (IsVector(fieldType))
        {
            return ClampVector(value, FloatAtMost(bound), minimum: false);
        }
        if (fieldType == typeof(double))
        {
            return ClampMaximumDouble(value, bound);
        }
        if (fieldType == typeof(float))
        {
            return ClampMaximumFloat(value, bound);
        }
        if (IntegralBounds.TryGetValue(fieldType, out var integral))
        {
            return ClampMaximumIntegral(value, fieldType, maximum, range, bound, integral);
        }
        if (fieldType == typeof(decimal))
        {
            return ClampMaximumDecimal(value, maximum, range, bound);
        }
        throw new InvalidOperationException($"MaxValue requires a numeric field, but '{fieldType}' is not numeric.");
    }

    static Exception? MaximumRangeIncompatibility(Type fieldType, MaxValueAttribute maximum,
        (float Min, float Max)? range)
    {
        var bound = EffectiveMaximum(maximum, range);
        if (range is { } bounds && bound < bounds.Min)
        {
            return new InvalidOperationException($"MaxValue {bound} is below the field's Range minimum {bounds.Min}.");
        }
        if (fieldType == typeof(float) && bound < -float.MaxValue
            || fieldType == typeof(decimal) && bound < (double)decimal.MinValue)
        {
            return MaximumBelowType(fieldType, bound);
        }
        return IntegralMaximumIncompatibility(fieldType, maximum, range, bound);
    }

    static Exception? IntegralMaximumIncompatibility(Type fieldType, MaxValueAttribute maximum,
        (float Min, float Max)? range, double bound)
    {
        if (!IntegralBounds.TryGetValue(fieldType, out var integral))
        {
            return null;
        }
        var exact = ExactMaximum(maximum, range, bound);
        if (exact is { } exactValue ? decimal.Floor(exactValue) < integral.Min : bound < (double)integral.Min)
        {
            return MaximumBelowType(fieldType, bound);
        }
        return range is { } integerRange && Math.Ceiling(integerRange.Min) > Math.Floor(bound)
            ? new InvalidOperationException(
                $"The maximum and Range minimum leave no representable '{fieldType}' value.")
            : null;
    }

    static object ClampMaximumDouble(object value, double bound)
    {
        var current = Convert.ToDouble(value, CultureInfo.InvariantCulture);
        return double.IsNaN(current) || current > bound ? bound : current;
    }

    static object ClampMaximumFloat(object value, double bound)
    {
        var current = Convert.ToSingle(value, CultureInfo.InvariantCulture);
        if (!float.IsNaN(current) && current <= bound)
        {
            return current;
        }
        var result = (float)Math.Min(bound, float.MaxValue);
        return result > bound ? MathF.BitDecrement(result) : result;
    }

    static object ClampMaximumIntegral(object value, Type fieldType, MaxValueAttribute maximum,
        (float Min, float Max)? range, double bound, (decimal Min, decimal Max) integral)
    {
        var integerMaximum = decimal.Floor(ClampableMaximum(maximum, range, bound));
        if (integerMaximum < integral.Min)
        {
            throw new InvalidOperationException($"Maximum {bound} is below '{fieldType}'.");
        }
        var current = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        return Convert.ChangeType(Math.Min(current, Math.Min(integerMaximum, integral.Max)), fieldType,
            CultureInfo.InvariantCulture);
    }

    static object ClampMaximumDecimal(object value, MaxValueAttribute maximum,
        (float Min, float Max)? range, double bound)
    {
        var exact = ClampableMaximum(maximum, range, bound);
        return Math.Min(Convert.ToDecimal(value, CultureInfo.InvariantCulture), exact);
    }

    static decimal ClampableMaximum(MaxValueAttribute maximum, (float Min, float Max)? range, double bound) =>
        ExactMaximum(maximum, range, bound) ?? (bound > (double)decimal.MaxValue
            ? decimal.MaxValue : Convert.ToDecimal(bound, CultureInfo.InvariantCulture));

    static double EffectiveMaximum(MaxValueAttribute maximum, (float Min, float Max)? range) =>
        Math.Min(maximum.Maximum, range?.Max ?? double.PositiveInfinity);

    static decimal? ExactMaximum(MaxValueAttribute maximum, (float Min, float Max)? range, double bound)
    {
        if (range is { } bounds && bounds.Max <= maximum.Maximum)
        {
            return decimal.TryParse(bounds.Max.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float,
                CultureInfo.InvariantCulture, out var rangeMaximum) ? rangeMaximum : null;
        }
        if (maximum.ExactMaximum is { } exact)
        {
            return exact;
        }
        return decimal.TryParse(bound.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float,
            CultureInfo.InvariantCulture, out var parsed) ? parsed : null;
    }

    static float FloatAtMost(double bound)
    {
        var result = (float)bound;
        return result > bound ? MathF.BitDecrement(result) : result;
    }

    static Exception MaximumBelowType(Type fieldType, double bound) =>
        new InvalidOperationException($"Maximum {bound} is below the minimum value of '{fieldType}'.");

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

    static bool IsVector(Type type) => type == typeof(System.Numerics.Vector2)
        || type == typeof(System.Numerics.Vector3) || type == typeof(System.Numerics.Vector4);

    static object ClampVector(object value, float bound, bool minimum)
    {
        float Clamp(float component) => float.IsNaN(component) ? bound
            : minimum ? MathF.Max(component, bound) : MathF.Min(component, bound);
        return value switch
        {
            System.Numerics.Vector2 vector => new System.Numerics.Vector2(Clamp(vector.X), Clamp(vector.Y)),
            System.Numerics.Vector3 vector => new System.Numerics.Vector3(Clamp(vector.X), Clamp(vector.Y), Clamp(vector.Z)),
            System.Numerics.Vector4 vector => new System.Numerics.Vector4(Clamp(vector.X), Clamp(vector.Y), Clamp(vector.Z), Clamp(vector.W)),
            _ => value,
        };
    }

    static bool IsNumeric(Type type) => NumericTypes.Contains(type);
}
