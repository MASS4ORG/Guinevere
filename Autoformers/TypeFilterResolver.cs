using System.Collections.Concurrent;

namespace Autoformers;

/// <summary>Resolves named type providers once per owner type and reads their values on demand.</summary>
static class TypeFilterResolver
{
    static readonly ConditionalWeakTable<Type, ConcurrentDictionary<string, Lazy<Binding>>> Cache = new();

    sealed record Binding(Func<object, IEnumerable<Type>>? Provider, Exception? Failure);

    internal static bool TryBind(Type ownerType, string name, out Func<object, IEnumerable<Type>> provider,
        out Exception? failure)
    {
        var binding = Cache.GetValue(ownerType, static _ => new ConcurrentDictionary<string, Lazy<Binding>>())
            .GetOrAdd(name, key => new Lazy<Binding>(() => Create(ownerType, key))).Value;
        provider = binding.Provider!;
        failure = binding.Failure;
        return binding.Provider is not null;
    }

    static Binding Create(Type ownerType, string name)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var methods = ownerType.GetMethods(flags).Where(method => method.Name == name
            && method.GetParameters().Length == 0
            && typeof(IEnumerable<Type>).IsAssignableFrom(method.ReturnType)).ToArray();
        var properties = ownerType.GetProperties(flags).Where(property => property.Name == name
            && property.GetIndexParameters().Length == 0 && property.GetMethod is not null
            && typeof(IEnumerable<Type>).IsAssignableFrom(property.PropertyType)).ToArray();
        var fields = ownerType.GetFields(flags).Where(field => field.Name == name
            && typeof(IEnumerable<Type>).IsAssignableFrom(field.FieldType)).ToArray();
        if (methods.Length + properties.Length + fields.Length != 1)
        {
            return new Binding(null, new MissingMemberException(ownerType.FullName,
                $"{name} must identify one field, property, or parameterless method returning IEnumerable<Type>."));
        }

        var method = methods.SingleOrDefault();
        var property = properties.SingleOrDefault();
        var field = fields.SingleOrDefault();
        var owner = Expression.Parameter(typeof(object), "owner");
        var instance = Expression.Convert(owner, ownerType);
        Expression access = method is not null
            ? Expression.Call(instance, method)
            : property is not null ? Expression.Property(instance, property) : Expression.Field(instance, field!);
        return new Binding(Expression.Lambda<Func<object, IEnumerable<Type>>>(access, owner).Compile(), null);
    }
}
