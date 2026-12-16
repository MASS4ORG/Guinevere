namespace Autoformers;

/// <summary>Writes a reflected member under a form's <see cref="FormOptions"/>.</summary>
static class MemberWriter
{
    /// <summary>
    /// Writes <paramref name="value"/> when it differs from the current one and the options accept it,
    /// then notifies the consumer. A throwing getter or setter is reported, not propagated.
    /// </summary>
    /// <returns>True when the member now holds the new value.</returns>
    internal static bool TrySet(MemberMetadata metadata, object target, object? value, FormOptions options,
        Action<object?, object?>? valueChanged = null)
    {
        var name = metadata.Member.Name;
        if (value is null && !options.CanAssignNull(metadata.ValueType))
        {
            return false;
        }

        object? current;
        try { current = metadata.GetValue(target); }
        catch (Exception ex)
        {
            options.Report(FormFailureKind.Read, target, name, ex);
            return false;
        }

        if (Equals(current, value))
        {
            return false;
        }

        if (!TryWrite(metadata.Member, target, value, options, name))
        {
            return false;
        }

        NotifyValueChanged(valueChanged, current, value, options, target, name);
        options.MutationNotifier?.Invoke(target);
        return true;
    }

    static bool TryWrite(MemberInfo member, object target, object? value, FormOptions options, string name)
    {
        try
        {
            switch (member)
            {
                case FieldInfo field:
                    field.SetValue(field.IsStatic ? null : target, value);
                    return true;
                case PropertyInfo { CanWrite: true } property:
                    property.SetValue(property.SetMethod!.IsStatic ? null : target, value);
                    return true;
                default:
                    return false;
            }
        }
        catch (Exception ex)
        {
            options.Report(FormFailureKind.Write, target, name, ex);
            return false;
        }
    }

    static void NotifyValueChanged(Action<object?, object?>? valueChanged, object? current, object? value,
        FormOptions options, object target, string name)
    {
        try { valueChanged?.Invoke(current, value); }
        catch (Exception ex) { options.Report(FormFailureKind.Callback, target, name, ex); }
    }
}
