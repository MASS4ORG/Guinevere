using System.Collections.Concurrent;

namespace Autoformers;

/// <summary>Resolves condition member accessors once per owner type and member name.</summary>
static class ConditionResolver
{
    sealed record Resolution(Func<object, object?>? Read, Type? ValueType, Exception? Failure);

    static readonly ConditionalWeakTable<Type, ConcurrentDictionary<string, Resolution>> Cache = new();

    public static bool TryBind(Type ownerType, string memberName, bool hasExpectedValue, object? expectedValue,
        out Func<object, bool> read, out Exception? failure)
    {
        var cache = Cache.GetValue(ownerType, static _ => new ConcurrentDictionary<string, Resolution>());
        var resolution = cache.GetOrAdd(memberName, name => Resolve(ownerType, name));
        read = static _ => false;
        failure = resolution.Failure;
        if (resolution.Read is null)
        {
            return false;
        }

        failure = BindingFailure(ownerType, memberName, resolution.ValueType!, hasExpectedValue, expectedValue);
        if (failure is not null)
        {
            return false;
        }

        read = owner => Matches(resolution.Read(owner), hasExpectedValue, expectedValue);
        return true;
    }

    static Exception? BindingFailure(Type ownerType, string memberName, Type type, bool hasExpectedValue,
        object? expectedValue)
    {
        if (!hasExpectedValue && type.IsValueType && type != typeof(bool) && Nullable.GetUnderlyingType(type) is null)
        {
            return new InvalidOperationException($"Condition '{memberName}' on '{ownerType}' must name a bool "
                + "or reference member, or supply a comparison value.");
        }

        if (hasExpectedValue && expectedValue is not null && !type.IsInstanceOfType(expectedValue))
        {
            return new InvalidOperationException($"Condition '{memberName}' on '{ownerType}' cannot compare "
                + $"'{type}' with '{expectedValue.GetType()}'.");
        }

        return null;
    }

    static bool Matches(object? value, bool hasExpectedValue, object? expectedValue) =>
        hasExpectedValue ? ValueMatches(value, expectedValue) : value is bool result ? result : value is not null;

    /// <summary>Equality, except that a <c>[Flags]</c> enum needs every bit of a non-zero value.</summary>
    static bool ValueMatches(object? value, object? expected) =>
        value is Enum flags && expected is Enum bits && value.GetType() == expected.GetType()
        && flags.GetType().IsDefined(typeof(FlagsAttribute), false)
        && !Equals(bits, Activator.CreateInstance(bits.GetType()))
            ? flags.HasFlag(bits)
            : Equals(value, expected);

    static Resolution Resolve(Type ownerType, string memberName)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public
            | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
        var named = new List<MemberInfo>();
        for (var current = ownerType; current is not null; current = current.BaseType)
        {
            named.AddRange(current.GetMember(memberName, flags | BindingFlags.DeclaredOnly));
        }
        var candidates = named.Select(member => member switch
        {
            FieldInfo field =>
                new Resolution(owner => field.GetValue(owner), field.FieldType, null),
            PropertyInfo { GetMethod: not null } property when property.GetIndexParameters().Length == 0 =>
                new Resolution(owner => property.GetValue(owner), property.PropertyType, null),
            MethodInfo { IsGenericMethodDefinition: false } method
                when method.ReturnType != typeof(void) && method.GetParameters().Length == 0 =>
                new Resolution(owner => method.Invoke(owner, null), method.ReturnType, null),
            _ => null,
        }).OfType<Resolution>().ToArray();

        if (candidates.Length == 1)
        {
            return candidates[0];
        }

        var reason = candidates.Length > 1
            ? "is ambiguous"
            : "must name a field, property, or parameterless value-returning method";
        return new Resolution(null, null, new InvalidOperationException(
            $"Condition '{memberName}' on '{ownerType}' {reason}."));
    }
}
