using System.Collections.Concurrent;

namespace Autoformers;

/// <summary>Resolves instance methods used by <c>[OnValueChanged]</c>.</summary>
static class CallbackResolver
{
    sealed record Resolution(MethodInfo? Method, Exception? Failure);

    static readonly ConditionalWeakTable<Type, ConcurrentDictionary<string, Resolution>> Cache = new();

    internal static bool TryBind(Type ownerType, string methodName, out Action<object> callback,
        out Exception? failure)
    {
        var cache = Cache.GetValue(ownerType, static _ => new ConcurrentDictionary<string, Resolution>());
        var resolution = cache.GetOrAdd(methodName, static (name, type) => Resolve(type, name), ownerType);
        failure = resolution.Failure;
        if (resolution.Method is not { } method)
        {
            callback = static _ => { };
            return false;
        }

        callback = owner => method.Invoke(owner, null);
        return true;
    }

    static Resolution Resolve(Type ownerType, string methodName)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
            | BindingFlags.FlattenHierarchy;
        var methods = new List<MethodInfo>();
        for (var current = ownerType; current is not null; current = current.BaseType)
        {
            methods.AddRange(current.GetMethods(flags | BindingFlags.DeclaredOnly)
                .Where(method => method.Name == methodName));
        }

        var candidates = methods.DistinctBy(static method => method.GetBaseDefinition())
            .Where(static method => !method.IsStatic && !method.IsGenericMethodDefinition
            && method.ReturnType == typeof(void) && method.GetParameters().Length == 0).ToArray();
        if (candidates.Length == 1)
        {
            return new Resolution(candidates[0], null);
        }

        var reason = candidates.Length > 1 ? "is ambiguous"
            : "must name a parameterless instance method returning void";
        return new Resolution(null, new InvalidOperationException(
            $"OnValueChanged callback '{methodName}' on '{ownerType}' {reason}."));
    }
}
