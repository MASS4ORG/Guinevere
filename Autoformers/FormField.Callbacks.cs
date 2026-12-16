namespace Autoformers;

/// <summary>Binds a member's OnValueChanged and OnCollectionChanged callbacks, reporting any resolution failure.</summary>
public sealed partial class FormField
{
    Action<object?, object?>? BindValueChanged(MemberMetadata metadata, object target, FormOptions options)
    {
        if (metadata.GetAttribute<OnValueChangedAttribute>() is not { } attribute)
        {
            return null;
        }

        if (CallbackResolver.TryBind(target.GetType(), ValueType, attribute.MethodName, out var callback,
                out var failure))
        {
            return (oldValue, newValue) => InvokeValueChanged(callback, target, options, Name,
                oldValue, newValue);
        }
        options.Report(FormFailureKind.Callback, target, Name, failure!);
        return null;
    }

    Action<object, CollectionChange>? BindCollectionChanged(MemberMetadata metadata, object target,
        FormOptions options, bool before = false)
    {
        if (metadata.GetAttribute<OnCollectionChangedAttribute>() is not { } attribute)
        {
            return null;
        }

        var name = before ? attribute.Before : attribute.MethodName;
        if (name is null)
        {
            return null;
        }
        if (CallbackResolver.TryBindCollection(target.GetType(), ValueType, name, out var callback,
                out var failure))
        {
            return (owner, change) =>
            {
                try { callback(owner, change, GetValue()); }
                catch (Exception ex) { options.Report(FormFailureKind.Callback, target, Name, ex); }
            };
        }
        options.Report(FormFailureKind.Callback, target, Name, failure!);
        return null;
    }

    static void InvokeValueChanged(Action<object, object?, object?> callback, object target, FormOptions options,
        string member, object? oldValue, object? newValue)
    {
        try
        {
            callback(target, oldValue, newValue);
        }
        catch (Exception exception)
        {
            options.Report(FormFailureKind.Callback, target, member, exception);
        }
    }
}
