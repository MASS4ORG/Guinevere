using System.Collections.Concurrent;

namespace Autoformers;

/// <summary>
/// Resolves the owner methods named by <c>[ListDrawerSettings(CustomRemoveIndexFunction)]</c> and
/// <c>CustomRemoveElementFunction</c> once per owner type.
/// </summary>
static class CustomRemoveResolver
{
    static readonly ConditionalWeakTable<Type, ConcurrentDictionary<(Type? ElementType, string Name), Lazy<Binding>>>
        Cache = new();

    /// <summary>A compiled remove method taking the owner and an index or element, or why it did not bind.</summary>
    internal sealed record Binding(Action<object, object?>? Remove, Exception? Failure);

    /// <summary>Binds <c>void Name(int)</c> or <c>void Name(TElement)</c> on <paramref name="ownerType"/>.</summary>
    /// <param name="ownerType">The type that declares the list.</param>
    /// <param name="elementType">The list's element type, or null to bind by index.</param>
    /// <param name="name">The method name from the attribute.</param>
    /// <returns>The cached binding.</returns>
    internal static Binding TryBind(Type ownerType, Type? elementType, string name) =>
        Cache.GetValue(ownerType, static _ => new ConcurrentDictionary<(Type?, string), Lazy<Binding>>())
            .GetOrAdd((elementType, name), key => new Lazy<Binding>(() => Create(ownerType, key.ElementType, key.Name)))
            .Value;

    static Binding Create(Type ownerType, Type? elementType, string name)
    {
        const BindingFlags flags =
            BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var methods = ownerType.GetMethods(flags).Where(method => method.Name == name
            && !method.ContainsGenericParameters && method.ReturnType == typeof(void)
            && method.GetParameters() is [var parameter]
            && (elementType is null ? parameter.ParameterType == typeof(int)
                : parameter.ParameterType.IsAssignableFrom(elementType))).ToArray();
        if (methods is not [var found])
        {
            return new Binding(null, new InvalidOperationException(
                $"Custom remove function '{name}' on '{ownerType}' must name one void method taking "
                + $"{(elementType is null ? "an int index" : $"a {elementType.Name} element")}."));
        }

        var owner = Expression.Parameter(typeof(object), "owner");
        var argument = Expression.Parameter(typeof(object), "argument");
        var call = Expression.Call(found.IsStatic ? null : Expression.Convert(owner, ownerType), found,
            Expression.Convert(argument, found.GetParameters()[0].ParameterType));
        return new Binding(Expression.Lambda<Action<object, object?>>(call, owner, argument).Compile(), null);
    }
}
