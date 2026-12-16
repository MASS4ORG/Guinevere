namespace Autoformers;

public sealed partial class CollectionField
{
    /// <summary>Appends a default entry, inventing a key when the collection is a dictionary.</summary>
    /// <returns>True when an entry was added.</returns>
    public bool Add()
    {
        if (!CanResize || IsLiveReadOnly)
        {
            return false;
        }

        if (ReplacesArrays && !Owners.Any(static owner => owner.AddsItself))
        {
            return PlanAll(Owners, static owner => owner.PlanArrayAdd()) is { } adds && ApplyArrayEdits(adds);
        }

        if (_collections is not null)
        {
            // An owner method that changes its list itself cannot be rolled back, so each owner adds on its own.
            if (_collections.Any(static collection => collection.AddsItself))
            {
                return ApplyAll(_collections, static collection => collection.Add());
            }

            // Each owner's new entry is chosen once, before any owner is written, so a refused add leaves all owners as they were.
            var writes = new List<Func<bool>>(_collections.Count);
            foreach (var collection in _collections)
            {
                if (!collection.TryPlanAdd(out var write))
                {
                    return false;
                }
                writes.Add(write);
            }
            return ApplyAll(writes, static write => write());
        }

        return TryPlanAdd(out var single) && single();
    }

    /// <summary>Whether this list's custom add function changes the list itself instead of returning an element.</summary>
    bool AddsItself => _source.CustomAddPolicy is { AddsItself: true };

    /// <summary>
    /// Whether the add control picks the new element from the options instead of appending a default. A custom add
    /// function supplies the element itself, so it takes precedence over a picker.
    /// </summary>
    public bool AddsByDropdown => _collections is null
        ? _source.ElementDropdownPolicy is { DrawElements: false, Settings.DisableListAddButtonBehaviour: false }
          && _source.CustomAddPolicy is null
        : _collections[0].AddsByDropdown;

    /// <summary>
    /// The options the add-by-dropdown control offers now. A shared list offers only the options every owner offers.
    /// </summary>
    /// <returns>The options, or none when the list does not add by dropdown.</returns>
    internal IReadOnlyList<FormValueOption> AddOptions()
    {
        if (_collections is { } shared)
        {
            var perOwner = shared.Select(static collection => collection.AddOptions()).ToArray();
            return [.. perOwner[0].Where(option => perOwner.All(
                options => options.Any(candidate => Equals(candidate.Value, option.Value))))];
        }

        return _source.ElementDropdownPolicy is { DrawElements: false } policy && _list is not null
            ? _source.AddOptions(_list, policy)
            : [];
    }

    /// <summary>
    /// Appends a value picked from <see cref="AddOptions"/>. A unique or exclude-existing list refuses a value an
    /// element already holds; a shared list checks every owner before writing any.
    /// </summary>
    /// <param name="value">The value to append.</param>
    /// <returns>True when the value was appended to every owner.</returns>
    public bool AddValue(object? value)
    {
        if (!CanResize || IsLiveReadOnly)
        {
            return false;
        }

        var owners = _collections ?? [this];
        if (owners.Select(owner => owner.AddRefusal(value)).FirstOrDefault(static reason => reason is not null)
            is { } refusal)
        {
            _source.Options.Report(FormFailureKind.Write, _source.Target, _source.Name,
                new InvalidOperationException(refusal));
            return false;
        }

        if (owners.Any(owner => !owner.TryCopyPick(value, out _)))
        {
            return false;
        }

        if (ReplacesArrays)
        {
            return PlanAll(owners, owner => owner.PlanArrayAppend(owner.CopyPick(value))) is { } appends
                && ApplyArrayEdits(appends);
        }

        return ApplyAll(owners, owner => owner.AppendValue(owner.CopyPick(value)));
    }

    /// <summary>Why this list refuses to append <paramref name="value"/> as a new element, or null when it may.</summary>
    string? AddRefusal(object? value) =>
        _source.ElementDropdownPolicy is { } policy && (policy.IsUnique || policy.ExcludeExisting)
        && FormField.HeldByOther(_list!, -1, value)
            ? $"Value '{value}' is already in the list."
            : null;

    /// <summary>The value a pick appends: a shallow copy when the list's dropdown copies reference values.</summary>
    object? CopyPick(object? value) =>
        _source.ElementDropdownPolicy is { Settings.CopyValues: true } ? ValueCloner.Clone(value) : value;

    /// <summary>Makes the copy a pick appends; a copy that fails is reported as a write failure.</summary>
    bool TryCopyPick(object? value, out object? copy)
    {
        try
        {
            copy = CopyPick(value);
            return true;
        }
        catch (Exception exception)
        {
            _source.Options.Report(FormFailureKind.Write, _source.Target, _source.Name, exception);
            copy = null;
            return false;
        }
    }

    /// <summary>Appends a value to this single list, notifying the owner.</summary>
    bool AppendValue(object? value) =>
        Mutate(_source.Name, () => _list!.Add(value),
            new CollectionChange(CollectionChangeKind.Add, -1, _list!.Count, null, null, value));

    /// <summary>Chooses the entry an add would append without writing it; the returned write appends that chosen entry.</summary>
    bool TryPlanAdd(out Func<bool> write)
    {
        write = static () => false;
        if (_dictionary is { } map)
        {
            if (InventKey() is not { } key || !TryDefault(out var newValue))
            {
                return false;
            }
            write = () => Mutate(_source.Name, () => map[key] = newValue,
                new CollectionChange(CollectionChangeKind.Add, -1, -1, key, null, newValue));
            return true;
        }

        if (_source.CustomAddPolicy is { AddsItself: true } selfAdding)
        {
            write = () => AddByOwner(selfAdding);
            return selfAdding.Create is not null;
        }

        if (!TryNewListValue(out var value))
        {
            return false;
        }
        write = () => Mutate(_source.Name, () => _list!.Add(value),
            new CollectionChange(CollectionChangeKind.Add, -1, _list!.Count, null, null, value));
        return true;
    }

    /// <summary>
    /// The value a new list entry starts with: the custom add function's element, else a copy of the last element
    /// when the list asks for that, else the first option a unique list does not yet hold (refusing when none is
    /// left), else the element type's default.
    /// </summary>
    bool TryNewListValue(out object? value)
    {
        if (_source.CustomAddPolicy is { } custom)
        {
            value = null;
            return custom.Create is { } create && TryCustomValue(custom.Name, create, out value);
        }

        if (_source.Attribute<ListDrawerSettingsAttribute>() is { AddCopiesLastElement: true } && _list!.Count > 0)
        {
            return TryCopyLast(out value);
        }

        if (_source.ElementDropdownPolicy is not { IsUnique: true } policy)
        {
            return TryDefault(out value);
        }

        foreach (var option in policy.ReadOptions())
        {
            if (!FormField.HeldByOther(_list!, -1, option.Value))
            {
                value = option.Value;
                return true;
            }
        }

        _source.Options.Report(FormFailureKind.Write, _source.Target, _source.Name,
            new InvalidOperationException("No option is left that the unique list does not already hold."));
        value = null;
        return false;
    }

    /// <summary>
    /// A shallow copy of the last element. A clone that throws is reported as a write failure, and so is a copy the
    /// list refuses (a duplicate in a unique or exclude-existing list); either refuses the add.
    /// </summary>
    bool TryCopyLast(out object? value)
    {
        try
        {
            value = ValueCloner.Clone(_list![_list.Count - 1]);
        }
        catch (Exception exception)
        {
            _source.Options.Report(FormFailureKind.Write, _source.Target, _source.Name, exception);
            value = null;
            return false;
        }

        return IsAllowed(value);
    }

    /// <summary>
    /// The element a custom add function returns. A throwing method is reported as a read failure; a returned value the
    /// list refuses (a duplicate in a unique or exclude-existing list) is reported as a write failure.
    /// </summary>
    bool TryCustomValue(string member, Func<object, object?> create, out object? value)
    {
        try
        {
            value = create(_source.Target);
        }
        catch (Exception exception)
        {
            _source.Options.Report(FormFailureKind.Read, _source.Target, member, exception);
            value = null;
            return false;
        }

        return IsAllowed(value);
    }

    /// <summary>Whether the list may append <paramref name="value"/>; a refusal is reported as a failure.</summary>
    bool IsAllowed(object? value)
    {
        if (AddRefusal(value) is not { } reason)
        {
            return true;
        }

        _source.Options.Report(FormFailureKind.Write, _source.Target, _source.Name,
            new InvalidOperationException(reason));
        return false;
    }

    /// <summary>
    /// A new entry's starting value. Reference types other than string start empty rather than
    /// constructed: a form cannot know which constructor the owning type meant.
    /// </summary>
    static object? Default(Type type)
    {
        if (type == typeof(string))
        {
            return string.Empty;
        }

        if (!type.IsValueType)
        {
            return type.GetConstructor(Type.EmptyTypes) is null ? null : Activator.CreateInstance(type);
        }

        return Activator.CreateInstance(type);
    }

    bool TryDefault(out object? value)
    {
        try
        {
            value = Default(ElementType);
            return true;
        }
        catch (Exception exception)
        {
            _source.Options.Report(FormFailureKind.Write, _source.Target, _source.Name, exception);
            value = null;
            return false;
        }
    }
}
