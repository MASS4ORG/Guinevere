namespace Autoformers;

/// <summary>Custom element creation and removal for a list field's add and remove controls.</summary>
public sealed partial class FormField
{
    /// <summary>
    /// The owner method a list's add control calls. A null <paramref name="Create"/> means the name could not be
    /// bound; the add then refuses rather than appending a default that would hide the failure.
    /// </summary>
    /// <param name="Name">The method name, for failure reports.</param>
    /// <param name="Create">Calls the method on an owner, or null when it could not be bound.</param>
    /// <param name="AddsItself">Whether the method returns void and adds to the list itself.</param>
    internal sealed record CustomAdd(string Name, Func<object, object?>? Create, bool AddsItself = false);

    /// <summary>
    /// The owner method a list's remove control calls. A null <paramref name="Remove"/> means the name could not be
    /// bound; the remove then refuses.
    /// </summary>
    /// <param name="Name">The method name, for failure reports.</param>
    /// <param name="ByIndex">Whether the method takes the index rather than the element.</param>
    /// <param name="Remove">Calls the method on an owner with the index or element, or null when unbound.</param>
    internal sealed record CustomRemove(string Name, bool ByIndex, Action<object, object?>? Remove);

    CustomAdd? _customAdd;
    CustomRemove? _customRemove;

    /// <summary>The custom add of a list field, or null when the add control appends the default element.</summary>
    internal CustomAdd? CustomAddPolicy => _customAdd;

    /// <summary>The custom remove of a list field, or null when the remove control removes the entry itself.</summary>
    internal CustomRemove? CustomRemovePolicy => _customRemove;

    void BindCustomAdd(MemberMetadata metadata, object target, FormOptions options)
    {
        var settings = metadata.GetAttribute<ListDrawerSettingsAttribute>();
        BindCustomRemove(settings, target, options);
        if (settings?.CustomAddFunction is not { } name)
        {
            return;
        }

        if (ListElementType(ValueType) is not { } elementType)
        {
            options.Report(FormFailureKind.Presentation, target, name,
                new InvalidOperationException("CustomAddFunction applies only to lists and arrays."));
            _customAdd = new CustomAdd(name, null);
            return;
        }

        var binding = CustomAddResolver.TryBind(target.GetType(), elementType, name);
        if (binding.Create is null)
        {
            options.Report(FormFailureKind.Read, target, name, binding.Failure!);
        }

        _customAdd = new CustomAdd(name, binding.Create, binding.AddsItself);
    }

    void BindCustomRemove(ListDrawerSettingsAttribute? settings, object target, FormOptions options)
    {
        var byIndex = !string.IsNullOrEmpty(settings?.CustomRemoveIndexFunction);
        var name = byIndex ? settings!.CustomRemoveIndexFunction : settings?.CustomRemoveElementFunction;
        if (string.IsNullOrEmpty(name))
        {
            return;
        }

        if (ListElementType(ValueType) is not { } elementType)
        {
            options.Report(FormFailureKind.Presentation, target, name,
                new InvalidOperationException("Custom remove functions apply only to lists and arrays."));
            _customRemove = new CustomRemove(name, byIndex, null);
            return;
        }

        var binding = CustomRemoveResolver.TryBind(target.GetType(), byIndex ? null : elementType, name);
        if (binding.Remove is null)
        {
            options.Report(FormFailureKind.Read, target, name, binding.Failure!);
        }

        _customRemove = new CustomRemove(name, byIndex, binding.Remove);
    }
}
