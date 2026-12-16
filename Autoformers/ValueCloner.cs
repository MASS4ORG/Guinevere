using System.Collections.Concurrent;

namespace Autoformers;

/// <summary>
/// Makes shallow copies of values: value types and strings copy by value, <see cref="ICloneable"/> uses its own
/// <c>Clone</c>, and any other reference type is copied member by member without cloning what its members reference.
/// </summary>
static class ValueCloner
{
    static readonly MethodInfo MemberwiseCloneMethod =
        typeof(object).GetMethod(nameof(MemberwiseClone), BindingFlags.Instance | BindingFlags.NonPublic)!;

    static readonly ConcurrentDictionary<Type, Func<object, object>> Cloners = new();

    /// <summary>Copies <paramref name="value"/> one level deep.</summary>
    /// <param name="value">The value to copy; null and value types come back as they are.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="InvalidOperationException">The value's own <c>Clone</c> returned null.</exception>
    internal static object? Clone(object? value)
    {
        if (value is null || value is string || value.GetType().IsValueType)
        {
            return value;
        }

        if (value is ICloneable cloneable)
        {
            return cloneable.Clone() ?? throw new InvalidOperationException(
                $"'{value.GetType()}' returned null from Clone.");
        }

        return Cloners.GetOrAdd(value.GetType(), static _ =>
        {
            var parameter = Expression.Parameter(typeof(object), "value");
            return Expression.Lambda<Func<object, object>>(Expression.Call(parameter, MemberwiseCloneMethod), parameter)
                .Compile();
        })(value);
    }
}
