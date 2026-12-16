using System.Globalization;

namespace Autoformers;

/// <summary>
/// Resolves <c>$member</c> references for presentation attributes against the field's primary owner (its
/// <see cref="FormField.Target"/>, the first selected object). A reference that cannot be read is reported and shown
/// as written, so the mistake stays visible in the form.
/// </summary>
static partial class PresentationMember
{
    const BindingFlags Flags =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>Reads a field, a readable property without indexers, or a parameterless value method of the owner.</summary>
    internal static bool TryRead(FormField field, string? reference, out object? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(reference))
        {
            return false;
        }

        var name = reference.StartsWith('$') ? reference[1..] : reference;
        var type = field.Target.GetType();
        var candidates = type.GetMember(name, Flags);
        if (candidates.Length == 0)
        {
            Report(field, $"Presentation member '{name}' was not found on '{type.Name}'.");
            return false;
        }

        var readable = candidates.Where(IsReadable).ToArray();
        if (readable.Length == 0)
        {
            Report(field, $"Presentation member '{name}' on '{type.Name}' must be a field, a property with a " +
                "getter and no indexer, or a parameterless method that returns a value.");
            return false;
        }

        if (readable.Length > 1)
        {
            Report(field, $"Presentation member '{name}' is ambiguous on '{type.Name}': " +
                $"{readable.Length} members match.");
            return false;
        }

        try
        {
            value = ReadMember(readable[0], field.Target);
            return true;
        }
        catch (Exception exception)
        {
            Report(field, Unwrap(exception));
            return false;
        }
    }

    static object? ReadMember(MemberInfo member, object target) => member switch
    {
        FieldInfo fieldInfo => fieldInfo.GetValue(target),
        PropertyInfo property => property.GetValue(target),
        MethodInfo method => method.Invoke(target, null),
        _ => null,
    };

    /// <summary>
    /// Reads a finite number. A null value is unresolved without a report; a non-numeric or non-finite value is
    /// reported and returns false.
    /// </summary>
    internal static bool TryNumber(FormField field, string? reference, out double value)
    {
        value = 0;
        // A null value means the member is not set yet, so it is unresolved rather than a mistake.
        if (!TryRead(field, reference, out var resolved) || resolved is null)
        {
            return false;
        }

        try
        {
            value = Convert.ToDouble(resolved, CultureInfo.InvariantCulture);
        }
        catch (Exception exception) when (exception is InvalidCastException or FormatException or OverflowException)
        {
            Report(field, exception);
            return false;
        }

        if (double.IsFinite(value))
        {
            return true;
        }

        Report(field, $"Presentation member '{reference}' must be a finite number, not {value}.");
        return false;
    }

    /// <summary>Reads a boolean; any other value is reported and counts as false.</summary>
    internal static bool Flag(FormField field, string reference)
    {
        if (!TryRead(field, reference, out var value))
        {
            return false;
        }

        if (value is bool flag)
        {
            return flag;
        }

        Report(field, $"Presentation member '{reference}' must return a bool, not {value?.GetType().Name ?? "null"}.");
        return false;
    }

    /// <summary>
    /// A <c>$member</c> text resolved to its display string. Literal text passes through, and a null value shows
    /// nothing.
    /// </summary>
    internal static string Text(FormField field, string text)
    {
        if (!text.StartsWith('$'))
        {
            return text;
        }

        return TryRead(field, text, out var value)
            ? Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
            : text;
    }

    /// <summary>The suffix text, with any <c>$member</c> resolved; null when the field has no suffix.</summary>
    internal static string? Suffix(FormField field) =>
        field.Attribute<SuffixLabelAttribute>() is { } suffix ? Text(field, suffix.Text) : null;

    /// <summary>Reports a presentation reference that is well formed but unusable for this field.</summary>
    internal static void Report(FormField field, string message) =>
        Report(field, new InvalidOperationException(message));

    static void Report(FormField field, Exception exception) =>
        field.Options.Report(FormFailureKind.Presentation, field.Target, field.Name, exception);

    static bool IsReadable(MemberInfo member) => member switch
    {
        FieldInfo => true,
        PropertyInfo property => property.GetMethod is not null && property.GetIndexParameters().Length == 0,
        MethodInfo method => !method.ContainsGenericParameters && method.ReturnType != typeof(void)
            && method.GetParameters().Length == 0,
        _ => false,
    };

    /// <summary>The exception a member threw, without reflection's invocation wrapper.</summary>
    static Exception Unwrap(Exception exception) =>
        exception is TargetInvocationException { InnerException: { } inner } ? inner : exception;
}
