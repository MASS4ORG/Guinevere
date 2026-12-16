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
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var optionType = typeof(IEnumerable<>).MakeGenericType(typeof(ValueOption<>).MakeGenericType(valueType));
        var valueListType = typeof(IEnumerable<>).MakeGenericType(valueType);
        bool Valid(Type type) => optionType.IsAssignableFrom(type) || valueListType.IsAssignableFrom(type)
            || typeof(IEnumerable).IsAssignableFrom(type) && !type.GetInterfaces().Append(type)
                .Any(static candidate => candidate.IsGenericType
                    && candidate.GetGenericTypeDefinition() == typeof(IEnumerable<>));
        var methods = ownerType.GetMethods(flags).Where(method => method.Name == name
            && !method.ContainsGenericParameters && method.GetParameters().Length == 0 && Valid(method.ReturnType)).ToArray();
        var properties = ownerType.GetProperties(flags).Where(property => property.Name == name
            && property.GetIndexParameters().Length == 0 && property.GetMethod is not null
            && Valid(property.PropertyType)).ToArray();
        var fields = ownerType.GetFields(flags).Where(field => field.Name == name && Valid(field.FieldType)).ToArray();

        if (methods.Length + properties.Length + fields.Length != 1)
        {
            return new Binding(null, new MissingMemberException(ownerType.FullName,
                $"{name} must identify one provider returning IEnumerable<{valueType.Name}> or "
                + $"IEnumerable<ValueOption<{valueType.Name}>>."));
        }

        var method = methods.SingleOrDefault();
        var property = properties.SingleOrDefault();
        var field = fields.SingleOrDefault();
        var owner = Expression.Parameter(typeof(object), "owner");
        var instance = Expression.Convert(owner, ownerType);
        Expression access = method is not null
            ? Expression.Call(method.IsStatic ? null : instance, method)
            : property is not null
                ? Expression.Property(property.GetMethod!.IsStatic ? null : instance, property)
                : Expression.Field(field!.IsStatic ? null : instance, field);
        return new Binding(Expression.Lambda<Func<object, IEnumerable>>(
            Expression.Convert(access, typeof(IEnumerable)), owner).Compile(), null);
    }
}
