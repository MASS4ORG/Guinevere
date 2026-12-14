using System.Collections.Concurrent;

namespace Autoformers;

/// <summary>Resolves named validators that inspect a field's current value.</summary>
static class ValidatorResolver
{
    readonly record struct Key(string Name, Type ValueType);
    sealed record Resolution(Func<object, object?, bool>? IsValid, Exception? Failure);

    static readonly ConditionalWeakTable<Type, ConcurrentDictionary<Key, Resolution>> Cache = new();

    public static bool TryBind(Type ownerType, string memberName, Type valueType,
        out Func<object, object?, bool> isValid, out Exception? failure)
    {
        var cache = Cache.GetValue(ownerType, static _ => new ConcurrentDictionary<Key, Resolution>());
        var key = new Key(memberName, valueType);
        var resolution = cache.GetOrAdd(key, static (key, owner) => Resolve(owner, key.Name, key.ValueType), ownerType);
        isValid = resolution.IsValid ?? (static (_, _) => false);
        failure = resolution.Failure;
        return resolution.IsValid is not null;
    }

    static Resolution Resolve(Type ownerType, string memberName, Type valueType)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
            | BindingFlags.FlattenHierarchy;
        var named = new List<MemberInfo>();
        for (var current = ownerType; current is not null; current = current.BaseType)
        {
            named.AddRange(current.GetMember(memberName, flags | BindingFlags.DeclaredOnly));
        }

        List<Func<object, object?, bool>> candidates = [];
        foreach (var member in named)
        {
            if (BindMember(member, valueType) is { } candidate)
            {
                candidates.Add(candidate);
            }
        }

        if (candidates.Count == 1)
        {
            return new Resolution(candidates[0], null);
        }

        var reason = candidates.Count > 1 ? "is ambiguous for this value type"
            : "must name a bool field, bool property, parameterless bool method, or bool method accepting the field value";
        return new Resolution(null, new InvalidOperationException(
            $"Validator '{memberName}' on '{ownerType}' {reason} (value type '{valueType}')."));
    }

    static Func<object, object?, bool>? BindMember(MemberInfo member, Type valueType) => member switch
    {
        FieldInfo { FieldType: var type, IsStatic: false } field when type == typeof(bool) =>
            (owner, _) => field.GetValue(owner) is true,
        PropertyInfo { PropertyType: var type, GetMethod: { IsStatic: false } } property
            when type == typeof(bool) && property.GetIndexParameters().Length == 0 =>
            (owner, _) => property.GetValue(owner) is true,
        MethodInfo { ReturnType: var type, IsStatic: false, IsGenericMethodDefinition: false } method
            when type == typeof(bool) => BindMethod(method, valueType),
        _ => null,
    };

    static Func<object, object?, bool>? BindMethod(MethodInfo method, Type valueType)
    {
        var parameters = method.GetParameters();
        if (parameters.Length == 0)
        {
            return (owner, _) => method.Invoke(owner, null) is true;
        }
        return parameters.Length == 1 && parameters[0].ParameterType.IsAssignableFrom(valueType)
            ? (owner, value) => method.Invoke(owner, [value]) is true : null;
    }
}
