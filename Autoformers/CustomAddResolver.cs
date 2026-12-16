using System.Collections.Concurrent;

namespace Autoformers;

/// <summary>Resolves the owner method named by <c>[ListDrawerSettings(CustomAddFunction)]</c> once per owner type.</summary>
static class CustomAddResolver
{
    static readonly ConditionalWeakTable<Type, ConcurrentDictionary<(Type ElementType, string Name), Lazy<Binding>>> Cache = new();

    /// <summary>
    /// A compiled add method, or the reason the name could not be bound. A method returning void adds to the list
    /// itself, so <see cref="AddsItself"/> is set and <see cref="Create"/> returns null.
    /// </summary>
    internal sealed record Binding(Func<object, object?>? Create, Exception? Failure, bool AddsItself = false);

    /// <summary>Binds the named method on <paramref name="ownerType"/>, reusing the result for later fields of that type.</summary>
    /// <param name="ownerType">The type that declares the list.</param>
    /// <param name="elementType">The type each list element holds.</param>
    /// <param name="name">The method name from the attribute.</param>
    /// <returns>The cached binding.</returns>
    internal static Binding TryBind(Type ownerType, Type elementType, string name) =>
        Cache.GetValue(ownerType, static _ => new ConcurrentDictionary<(Type, string), Lazy<Binding>>())
            .GetOrAdd((elementType, name), key => new Lazy<Binding>(() => Create(ownerType, key.ElementType, key.Name)))
            .Value;

    static Binding Create(Type ownerType, Type elementType, string name)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var methods = ownerType.GetMethods(flags).Where(method => method.Name == name
            && !method.ContainsGenericParameters && method.GetParameters().Length == 0
            && (method.ReturnType == typeof(void) || elementType.IsAssignableFrom(method.ReturnType))).ToArray();
        if (methods is not [var method])
        {
            return new Binding(null, new InvalidOperationException(
                $"CustomAddFunction '{name}' on '{ownerType}' must name one method with no parameters returning "
                + $"{elementType.Name} or void."));
        }

        var owner = Expression.Parameter(typeof(object), "owner");
        Expression call = Expression.Call(method.IsStatic ? null : Expression.Convert(owner, ownerType), method);
        if (method.ReturnType == typeof(void))
        {
            return new Binding(Expression.Lambda<Func<object, object?>>(
                Expression.Block(call, Expression.Constant(null, typeof(object))), owner).Compile(), null, true);
        }

        return new Binding(Expression.Lambda<Func<object, object?>>(Expression.Convert(call, typeof(object)), owner)
            .Compile(), null);
    }
}
