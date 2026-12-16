using System.Collections.Concurrent;

namespace Autoformers;

/// <summary>
/// What a validator decided: whether the value is valid and, for validator methods that set them, the message and
/// severity to show instead of the attribute's.
/// </summary>
/// <param name="IsValid">Whether the value passed.</param>
/// <param name="Message">The message the validator set, or null to keep the attribute's.</param>
/// <param name="Severity">The severity the validator set, or null to keep the attribute's.</param>
readonly record struct ValidatorOutcome(bool IsValid, string? Message = null, ValidationSeverity? Severity = null);

/// <summary>Resolves named validators that inspect a field's current value.</summary>
static class ValidatorResolver
{
    /// <summary>Checks an owner and value; the string is the message a validator method may replace.</summary>
    internal delegate ValidatorOutcome Check(object owner, object? value, string message);

    readonly record struct Key(string Name, Type ValueType);
    sealed record Resolution(Check? Check, Exception? Failure);

    static readonly ConditionalWeakTable<Type, ConcurrentDictionary<Key, Resolution>> Cache = new();

    public static bool TryBind(Type ownerType, string memberName, Type valueType, out Check check,
        out Exception? failure)
    {
        var cache = Cache.GetValue(ownerType, static _ => new ConcurrentDictionary<Key, Resolution>());
        var key = new Key(memberName, valueType);
        var resolution = cache.GetOrAdd(key, static (key, owner) => Resolve(owner, key.Name, key.ValueType), ownerType);
        check = resolution.Check ?? (static (_, _, _) => new ValidatorOutcome(false));
        failure = resolution.Failure;
        return resolution.Check is not null;
    }

    static Resolution Resolve(Type ownerType, string memberName, Type valueType)
    {
        var candidates = Candidates(ownerType, memberName, valueType);

        if (candidates.Count == 1)
        {
            return new Resolution(candidates[0], null);
        }

        var reason = candidates.Count > 1 ? "is ambiguous for this value type"
            : "must name a bool field, bool property, parameterless bool method, or bool method accepting the field "
            + "value, optionally with ref string message and ref InfoBoxType? messageType";
        return new Resolution(null, new InvalidOperationException(
            $"Validator '{memberName}' on '{ownerType}' {reason} (value type '{valueType}')."));
    }

    static List<Check> Candidates(Type ownerType, string memberName, Type valueType)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
            | BindingFlags.DeclaredOnly;
        List<Check> candidates = [];
        for (var current = ownerType; current is not null; current = current.BaseType)
        {
            candidates.AddRange(current.GetMember(memberName, flags)
                .Select(member => BindMember(member, valueType)).OfType<Check>());
        }

        return candidates;
    }

    static Check? BindMember(MemberInfo member, Type valueType) => member switch
    {
        FieldInfo { FieldType: var type, IsStatic: false } field when type == typeof(bool) =>
            (owner, _, _) => new ValidatorOutcome(field.GetValue(owner) is true),
        PropertyInfo { PropertyType: var type, GetMethod: { IsStatic: false } } property
            when type == typeof(bool) && property.GetIndexParameters().Length == 0 =>
            (owner, _, _) => new ValidatorOutcome(property.GetValue(owner) is true),
        MethodInfo { ReturnType: var type, IsStatic: false, IsGenericMethodDefinition: false } method
            when type == typeof(bool) => BindMethod(method, valueType),
        _ => null,
    };

    static Check? BindMethod(MethodInfo method, Type valueType)
    {
        var parameters = method.GetParameters();
        if (parameters.Length == 0)
        {
            return (owner, _, _) => new ValidatorOutcome(method.Invoke(owner, null) is true);
        }

        if (!parameters[0].ParameterType.IsAssignableFrom(valueType) || !HasDynamicTail(parameters))
        {
            return null;
        }

        return parameters.Length switch
        {
            1 => (owner, value, _) => new ValidatorOutcome(method.Invoke(owner, [value]) is true),
            2 => (owner, value, message) => Invoke(method, owner, [value, message]),
            _ => (owner, value, message) => Invoke(method, owner, [value, message, null]),
        };
    }

    /// <summary>Whether the parameters after the value are <c>ref string</c> then <c>ref InfoBoxType?</c>.</summary>
    static bool HasDynamicTail(ParameterInfo[] parameters) => parameters.Length switch
    {
        1 => true,
        2 => IsRef(parameters[1], typeof(string)),
        3 => IsRef(parameters[1], typeof(string)) && IsRef(parameters[2], typeof(InfoBoxType?)),
        _ => false,
    };

    static bool IsRef(ParameterInfo parameter, Type type) =>
        parameter.ParameterType == type.MakeByRefType() && !parameter.IsOut;

    static ValidatorOutcome Invoke(MethodInfo method, object owner, object?[] arguments)
    {
        var valid = method.Invoke(owner, arguments) is true;
        var severity = arguments.Length > 2 && arguments[2] is InfoBoxType type
            ? FormField.SeverityOf(type) : (ValidationSeverity?)null;
        return new ValidatorOutcome(valid, arguments[1] as string, severity);
    }
}
