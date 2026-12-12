using System.Collections.Concurrent;

namespace Autoformers;

/// <summary>Resolves attribute conditions to boolean instance accessors once per owner type and member name.</summary>
static class ConditionResolver
{
    sealed record Resolution(Func<object, bool>? Read, Exception? Failure);

    static readonly ConditionalWeakTable<Type, ConcurrentDictionary<string, Resolution>> Cache = new();

    public static bool TryBind(Type ownerType, string memberName, out Func<object, bool> read, out Exception? failure)
    {
        var cache = Cache.GetValue(ownerType, static _ => new ConcurrentDictionary<string, Resolution>());
        var resolution = cache.GetOrAdd(memberName, name => Resolve(ownerType, name));
        read = resolution.Read ?? (static _ => false);
        failure = resolution.Failure;
        return resolution.Read is not null;
    }

    static Resolution Resolve(Type ownerType, string memberName)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
            | BindingFlags.FlattenHierarchy;
        var named = new List<MemberInfo>();
        for (var current = ownerType; current is not null; current = current.BaseType)
        {
            named.AddRange(current.GetMember(memberName, flags | BindingFlags.DeclaredOnly));
        }
        var candidates = named.Select(member => member switch
        {
            FieldInfo { FieldType: var type, IsStatic: false } field when type == typeof(bool) =>
                new Func<object, bool>(owner => field.GetValue(owner) is true),
            PropertyInfo { PropertyType: var type, GetMethod: { IsStatic: false } getter } property
                when type == typeof(bool) && property.GetIndexParameters().Length == 0 =>
                new Func<object, bool>(owner => property.GetValue(owner) is true),
            MethodInfo { ReturnType: var type, IsStatic: false, IsGenericMethodDefinition: false } method
                when type == typeof(bool) && method.GetParameters().Length == 0 =>
                new Func<object, bool>(owner => method.Invoke(owner, null) is true),
            _ => null,
        }).OfType<Func<object, bool>>().ToArray();

        if (candidates.Length == 1)
        {
            return new Resolution(candidates[0], null);
        }

        var reason = candidates.Length > 1 ? "is ambiguous" : "must name a bool field, bool property, or parameterless bool method";
        return new Resolution(null, new InvalidOperationException(
            $"Condition '{memberName}' on '{ownerType}' {reason}."));
    }
}
