using System.Globalization;

namespace Autoformers;

/// <summary>Presentation members that take the field's current value as their one argument.</summary>
static partial class PresentationMember
{
    /// <summary>
    /// Reads a member like <see cref="TryRead"/>, except that a method with one parameter is called with
    /// <paramref name="argument"/>, converted to the parameter's type. Fields, properties and parameterless methods
    /// ignore the argument.
    /// </summary>
    internal static bool TryReadWith(FormField field, string? reference, object argument, out object? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(reference))
        {
            return false;
        }

        var name = reference.StartsWith('$') ? reference[1..] : reference;
        var methods = field.Target.GetType().GetMember(name, Flags).OfType<MethodInfo>()
            .Where(static method => method.ReturnType != typeof(void) && !method.ContainsGenericParameters
                && method.GetParameters().Length == 1)
            .ToArray();
        if (methods.Length == 0)
        {
            return TryRead(field, reference, out value);
        }

        if (methods.Length > 1)
        {
            Report(field, $"Presentation member '{name}' is ambiguous on '{field.Target.GetType().Name}': " +
                $"{methods.Length} methods take one argument.");
            return false;
        }

        try
        {
            var parameter = methods[0].GetParameters()[0].ParameterType;
            value = methods[0].Invoke(field.Target, [Convert.ChangeType(argument, parameter, CultureInfo.InvariantCulture)]);
            return true;
        }
        catch (Exception exception)
        {
            Report(field, Unwrap(exception));
            return false;
        }
    }
}
