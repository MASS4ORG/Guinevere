using System.Collections.Concurrent;

namespace Autoformers;

/// <summary>Resolves named option providers once when a field is built.</summary>
static class ValueDropdownResolver
{
    static readonly ConditionalWeakTable<Type, ConcurrentDictionary<(Type ValueType, string Name), Lazy<Binding>>> Cache = new();

    sealed record Binding(Func<object, IEnumerable>? Provider, Exception? Failure);

    internal static bool TryBind(Type ownerType, Type valueType, string name,
        out Func<object, IEnumerable> provider, out Exception? failure)
    {
        var binding = Cache.GetValue(ownerType, static _ => new ConcurrentDictionary<(Type, string), Lazy<Binding>>())
            .GetOrAdd((valueType, name), key => new Lazy<Binding>(() => Create(ownerType, key.ValueType, key.Name))).Value;
        provider = binding.Provider!;
        failure = binding.Failure;
        return binding.Provider is not null;
    }

    static Binding Create(Type ownerType, Type valueType, string name)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var returnType = typeof(IEnumerable<>).MakeGenericType(typeof(ValueOption<>).MakeGenericType(valueType));
        var methods = ownerType.GetMethods(flags).Where(method => method.Name == name
            && method.GetParameters().Length == 0 && returnType.IsAssignableFrom(method.ReturnType)).ToArray();
        var properties = ownerType.GetProperties(flags).Where(property => property.Name == name
            && property.GetIndexParameters().Length == 0 && property.GetMethod is not null
            && returnType.IsAssignableFrom(property.PropertyType)).ToArray();

        if (methods.Length + properties.Length != 1)
        {
            return new Binding(null, new MissingMemberException(ownerType.FullName,
                $"{name} must identify one parameterless provider returning "
                + $"IEnumerable<ValueOption<{valueType.Name}>>."));
        }

        var method = methods.SingleOrDefault();
        var property = properties.SingleOrDefault();
        var owner = Expression.Parameter(typeof(object), "owner");
        var instance = Expression.Convert(owner, ownerType);
        Expression access = method is not null
            ? Expression.Call(instance, method)
            : Expression.Property(instance, property!);
        return new Binding(Expression.Lambda<Func<object, IEnumerable>>(
            Expression.Convert(access, typeof(IEnumerable)), owner).Compile(), null);
    }
}
