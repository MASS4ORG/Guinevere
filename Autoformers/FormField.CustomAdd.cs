namespace Autoformers;

/// <summary>Custom element creation for a list field's add control.</summary>
public sealed partial class FormField
{
    /// <summary>
    /// The owner method a list's add control calls for a new element. A null <paramref name="Create"/> means the name
    /// could not be bound; the add then refuses rather than appending a default that would hide the failure.
    /// </summary>
    /// <param name="Name">The method name, for failure reports.</param>
    /// <param name="Create">Calls the method on an owner, or null when it could not be bound.</param>
    internal sealed record CustomAdd(string Name, Func<object, object?>? Create);

    CustomAdd? _customAdd;

    /// <summary>The custom element factory of a list field, or null when the add control appends the default element.</summary>
    internal CustomAdd? CustomAddPolicy => _customAdd;

    void BindCustomAdd(MemberMetadata metadata, object target, FormOptions options)
    {
        if (metadata.GetAttribute<ListDrawerSettingsAttribute>()?.CustomAddFunction is not { } name)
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

        _customAdd = new CustomAdd(name, binding.Create);
    }
}
