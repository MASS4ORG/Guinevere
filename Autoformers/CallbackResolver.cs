using System.Collections.Concurrent;

namespace Autoformers;

/// <summary>Resolves instance and static methods used by <c>[OnValueChanged]</c>.</summary>
static class CallbackResolver
{
    sealed record Resolution(MethodInfo? Method, Exception? Failure);

    static readonly ConditionalWeakTable<Type, ConcurrentDictionary<string, Resolution>> Cache = new();

    internal static bool TryBind(Type ownerType, Type valueType, string methodName,
        out Action<object, object?, object?> callback,
        out Exception? failure)
    {
        var cache = Cache.GetValue(ownerType, static _ => new ConcurrentDictionary<string, Resolution>());
        var key = $"{methodName}|{valueType.AssemblyQualifiedName}";
        var resolution = cache.GetOrAdd(key, static (_, state) => Resolve(state.OwnerType, state.ValueType,
            state.MethodName), (OwnerType: ownerType, ValueType: valueType, MethodName: methodName));
        failure = resolution.Failure;
        if (resolution.Method is not { } method)
        {
            callback = static (_, _, _) => { };
            return false;
        }

        callback = (owner, oldValue, newValue) => method.Invoke(owner,
            method.GetParameters().Length == 0 ? null : [oldValue, newValue]);
        return true;
    }

    internal static bool TryBindCollection(Type ownerType, Type collectionType, string methodName,
        out Action<object, CollectionChange, object?> callback, out Exception? failure)
    {
        var candidates = FindCollectionCandidates(ownerType, collectionType, methodName);
        failure = candidates.Length == 1 ? null : new InvalidOperationException(
            $"OnCollectionChanged callback '{methodName}' on '{ownerType}' "
            + (candidates.Length > 1 ? "is ambiguous" : "must accept no arguments, a CollectionChange, "
                + "or a CollectionChange and the collection"));
        callback = candidates.Length == 1
            ? (owner, change, collection) => candidates[0].Invoke(owner,
                candidates[0].GetParameters().Length switch { 0 => null, 1 => [change], _ => [change, collection] })
            : static (_, _, _) => { };
        return candidates.Length == 1;
    }

    static MethodInfo[] FindCollectionCandidates(Type ownerType, Type collectionType, string methodName)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public
            | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
        var methods = new List<MethodInfo>();
        for (var current = ownerType; current is not null; current = current.BaseType)
        {
            methods.AddRange(current.GetMethods(flags | BindingFlags.DeclaredOnly)
                .Where(method => method.Name == methodName));
        }

        return [.. methods.DistinctBy(static method => method.GetBaseDefinition())
            .Where(method => IsCollectionCallback(method, collectionType))];
    }

    static bool IsCollectionCallback(MethodInfo method, Type collectionType)
    {
        if (method.IsGenericMethodDefinition || method.ReturnType != typeof(void))
        {
            return false;
        }

        var parameters = method.GetParameters();
        return parameters.Length switch
        {
            0 => true,
            1 => parameters[0].ParameterType == typeof(CollectionChange),
            2 => parameters[0].ParameterType == typeof(CollectionChange)
                && parameters[1].ParameterType.IsAssignableFrom(collectionType),
            _ => false,
        };
    }

    static Resolution Resolve(Type ownerType, Type valueType, string methodName)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public
            | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
        var methods = new List<MethodInfo>();
        for (var current = ownerType; current is not null; current = current.BaseType)
        {
            methods.AddRange(current.GetMethods(flags | BindingFlags.DeclaredOnly)
                .Where(method => method.Name == methodName));
        }

        var candidates = methods.DistinctBy(static method => method.GetBaseDefinition())
            .Where(method => !method.IsGenericMethodDefinition
            && method.ReturnType == typeof(void) && ValidParameters(method, valueType)).ToArray();
        if (candidates.Length == 1)
        {
            return new Resolution(candidates[0], null);
        }

        var reason = candidates.Length > 1 ? "is ambiguous"
            : "must name a method returning void with no parameters or two compatible value parameters";
        return new Resolution(null, new InvalidOperationException(
            $"OnValueChanged callback '{methodName}' on '{ownerType}' {reason}."));
    }

    static bool ValidParameters(MethodInfo method, Type valueType)
    {
        var parameters = method.GetParameters();
        if (parameters.Length == 0)
        {
            return true;
        }

        if (parameters.Length != 2)
        {
            return false;
        }

        return parameters.All(parameter => !parameter.ParameterType.IsByRef
            && parameter.ParameterType.IsAssignableFrom(valueType));
    }
}
