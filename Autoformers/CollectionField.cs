namespace Autoformers;

/// <summary>
/// A <see cref="FormField"/> holding a list, an array or a dictionary, seen as a sequence of
/// editable entries. Entries come back as ordinary <see cref="FormField"/>s reading and writing
/// through the index or key, so a drawer needs no separate vocabulary for what is inside a
/// collection — it recurses with the drawers it already has.
/// </summary>
public sealed partial class CollectionField
{
    readonly FormField _source;
    // Replaced, not mutated, when an array resizes through its owner.
    IList? _list;
    IList CurrentList => _list!;
    readonly IDictionary? _dictionary;
    readonly Type _keyType;
    IReadOnlyList<CollectionField>? _collections;
    readonly bool? _readOnlyOverride;

    CollectionField(FormField source, IList? list, IDictionary? dictionary,
        Type keyType, Type elementType, bool? readOnlyOverride = null)
    {
        _source = source;
        _list = list;
        _dictionary = dictionary;
        _keyType = keyType;
        _readOnlyOverride = readOnlyOverride;

        ElementType = elementType;
    }

    /// <summary>Whether entries are addressed by key rather than by position.</summary>
    public bool IsDictionary => _dictionary is not null;

    /// <summary>The type each entry holds — a dictionary's value type, a list's element type.</summary>
    public Type ElementType { get; }

    /// <summary>How many entries the collection holds right now.</summary>
    public int Count => _collections is not null ? SharedEntries().Count : _dictionary?.Count ?? _list?.Count ?? 0;

    /// <summary>The field's display label, so a drawer can head the group with it.</summary>
    public string Label => _source.Label;

    /// <summary>Whether entries may be written.</summary>
    public bool IsReadOnly => _collections?.Any(static collection => collection.IsReadOnly) == true
        || (_readOnlyOverride ?? _source.IsReadOnly)
        || (_list?.IsReadOnly ?? _dictionary?.IsReadOnly ?? true);

    bool IsLiveReadOnly => _collections?.Any(static collection => collection.IsLiveReadOnly) == true
        || _source.IsReadOnly
        || (_list?.IsReadOnly ?? _dictionary?.IsReadOnly ?? true);

    /// <summary>
    /// Whether entries may be added or removed. An array resizes by replacement, so it needs a writable owner. False
    /// for a dictionary whose key type offers no way to invent a fresh key, and for a mix of arrays and other
    /// fixed-size lists, which no single write can resize.
    /// </summary>
    public bool CanResize => (_collections?.All(static collection => collection.CanResize) ?? true) && !IsReadOnly
                             && (ReplacesArrays || Owners.All(static owner => owner._list?.IsFixedSize != true))
                             && (!IsDictionary || CanInventKey);

    /// <summary>Whether entries may be moved: a writable list or array, which reorders in place.</summary>
    public bool CanReorder => (_collections?.All(
        static collection => collection.CanReorder) ?? true) && !IsReadOnly && _list is not null;

    /// <summary>
    /// Recognises a field holding a collection, or null when it holds something else. A string is a
    /// sequence but not a collection, and it has its own drawer.
    /// </summary>
    /// <param name="field">The field to classify.</param>
    /// <returns>A collection view over the field, or null.</returns>
    public static CollectionField? TryCreate(FormField field)
        => TryCreate(field, null);

    /// <summary>Creates a collection view using a render-pass read-only snapshot when supplied.</summary>
    /// <param name="field">The field holding the collection.</param>
    /// <param name="readOnlyOverride">The read-only state captured for the current GUI pass.</param>
    /// <returns>A collection view, or null when the value is not a supported collection.</returns>
    internal static CollectionField? TryCreate(FormField field, bool? readOnlyOverride)
    {
        ArgumentNullException.ThrowIfNull(field);

        if (field.ValueType == typeof(string))
        {
            return null;
        }

        if (field.Sources.Count > 1)
        {
            var shared = field.Sources.Select(source => TryCreate(source, readOnlyOverride)).ToArray();
            if (shared.Any(static collection => collection is null))
            {
                return null;
            }

            var first = shared[0]!;
            return new CollectionField(field, first._list, first._dictionary, first._keyType, first.ElementType,
                readOnlyOverride)
            { _collections = [.. shared.OfType<CollectionField>()] };
        }

        return field.GetValue() switch
        {
            IDictionary map => new CollectionField(field, null, map,
                ArgumentOf(map.GetType(), typeof(IDictionary<,>), 0),
                ArgumentOf(map.GetType(), typeof(IDictionary<,>), 1), readOnlyOverride),
            IList entries => new CollectionField(field, entries, null, typeof(int),
                ArgumentOf(entries.GetType(), typeof(IList<>), 0), readOnlyOverride),
            _ => null,
        };
    }

    /// <summary>Whether <see cref="TryCreate(FormField)"/> would succeed for this field.</summary>
    /// <param name="field">The field to classify.</param>
    /// <returns>True when the field holds a list, array or dictionary.</returns>
    public static bool IsCollection(FormField field) => TryCreate(field) is not null;

    /// <summary>
    /// The entries as editable fields, in index or enumeration order. Built on each call rather than
    /// cached: the collection behind them is live, and an add or a remove changes what they address.
    /// </summary>
    /// <returns>One field per entry.</returns>
    public IReadOnlyList<FormField> Entries()
    {
        if (_collections is not null)
        {
            return SharedEntries();
        }

        if (_dictionary is { } map)
        {
            var keys = Keys();
            return [.. keys.Select(key =>
            {
                var entry = new FormField(
                    key?.ToString() ?? "null", ElementType, _source.Target,
                    () => map.Contains(key!) ? map[key!] : null,
                    value =>
                    {
                        var oldValue = map.Contains(key!) ? map[key!] : null;
                        if (Equals(oldValue, value)) { return false; }
                        return Mutate($"{_source.Name}[{key}]", () => map[key!] = value,
                            new CollectionChange(CollectionChangeKind.ItemEdit, -1, -1, key, oldValue, value));
                    },
                    _ => _source.Touch(), IsReadOnly) { Options = _source.Options };
                entry.StageWriter = value => _source.StageCollectionEntry(entry, true, key, value);
                entry.CollectionPathAttribute = (Attribute?)_source.Attribute<FilePathAttribute>()
                    ?? _source.Attribute<FolderPathAttribute>();
                entry.BindPathValidation(_source.Attribute<FilePathAttribute>(), _source.Attribute<FolderPathAttribute>());
                return entry;
            })];
        }

        if (_list is not { } entries)
        {
            return [];
        }

        // Reads the current array, so an entry kept across an array replacement still addresses the owner's array.
        return [.. Enumerable.Range(0, entries.Count).Select(index =>
        {
            var entry = new FormField(
                $"[{index}]", ElementType, _source.Target,
                () => index < CurrentList.Count ? CurrentList[index] : null,
                value =>
                {
                    if (index >= CurrentList.Count) { return false; }
                    var oldValue = CurrentList[index];
                    if (Equals(oldValue, value)) { return false; }
                    if (ElementRefusal(CurrentList, index, value) is { } reason)
                    {
                        _source.Options.Report(FormFailureKind.Write, _source.Target, _source.Name,
                            new InvalidOperationException(reason));
                        return false;
                    }
                    return Mutate($"{_source.Name}[{index}]", () => CurrentList[index] = value,
                        new CollectionChange(CollectionChangeKind.ItemEdit, index, index, null, oldValue, value));
                },
                _ => _source.Touch(), IsReadOnly)
            {
                Options = _source.Options,
                CollectionMember = _source.Name,
                CollectionIndex = index,
                Refusal = value => ElementRefusal(CurrentList, index, value),
            };
            entry.StageWriter = value => _source.StageCollectionEntry(entry, false, index, value);
            entry.CollectionPathAttribute = (Attribute?)_source.Attribute<FilePathAttribute>()
                ?? _source.Attribute<FolderPathAttribute>();
            entry.BindPathValidation(_source.Attribute<FilePathAttribute>(), _source.Attribute<FolderPathAttribute>());
            if (_source.ElementDropdownPolicy is { DrawElements: true } dropdown)
            {
                entry.BindElementOptions(() => _source.ElementOptions(index, CurrentList, dropdown));
            }
            return entry;
        })];
    }

    /// <summary>Appends a default entry, inventing a key when the collection is a dictionary.</summary>
    /// <returns>True when an entry was added.</returns>
    public bool Add()
    {
        if (!CanResize || IsLiveReadOnly)
        {
            return false;
        }

        if (ReplacesArrays)
        {
            return PlanAll(Owners, static owner => owner.PlanArrayAdd()) is { } adds && ApplyArrayEdits(adds);
        }

        if (_collections is not null)
        {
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

    /// <summary>
    /// Whether the add control picks the new element from the options instead of appending a default. A custom add
    /// function supplies the element itself, so it takes precedence over a picker.
    /// </summary>
    public bool AddsByDropdown => _collections is null
        ? _source.ElementDropdownPolicy is { DrawElements: false } && _source.CustomAddPolicy is null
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

        if (ReplacesArrays)
        {
            return PlanAll(owners, owner => owner.PlanArrayAppend(value)) is { } appends && ApplyArrayEdits(appends);
        }

        return ApplyAll(owners, owner => owner.AppendValue(value));
    }

    /// <summary>Why this list refuses to append <paramref name="value"/> as a new element, or null when it may.</summary>
    string? AddRefusal(object? value) =>
        _source.ElementDropdownPolicy is { } policy && (policy.IsUnique || policy.ExcludeExisting)
        && FormField.HeldByOther(_list!, -1, value)
            ? $"Value '{value}' is already in the list."
            : null;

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

        if (!TryNewListValue(out var value))
        {
            return false;
        }
        write = () => Mutate(_source.Name, () => _list!.Add(value),
            new CollectionChange(CollectionChangeKind.Add, -1, _list!.Count, null, null, value));
        return true;
    }

    /// <summary>
    /// The value a new list entry starts with. A unique list starts with its first option no entry holds, and
    /// refuses the add when none is left; any other list starts from the element type's default.
    /// </summary>
    bool TryNewListValue(out object? value)
    {
        if (_source.CustomAddPolicy is { } custom)
        {
            value = null;
            return custom.Create is { } create && TryCustomValue(custom.Name, create, out value);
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

        if (AddRefusal(value) is not { } reason)
        {
            return true;
        }

        _source.Options.Report(FormFailureKind.Write, _source.Target, _source.Name, new InvalidOperationException(reason));
        return false;
    }

    /// <summary>Why a list element may not take <paramref name="value"/>, or null when it may.</summary>
    string? ElementRefusal(IList entries, int index, object? value) =>
        _source.ElementDropdownPolicy is { IsUnique: true } && FormField.HeldByOther(entries, index, value)
            ? $"Value '{value}' is already in the list."
            : null;

    /// <summary>Removes the entry at <paramref name="index"/> in enumeration order.</summary>
    /// <param name="index">Zero-based position among <see cref="Entries"/>.</param>
    /// <returns>True when an entry was removed.</returns>
    public bool RemoveAt(int index)
    {
        if (!CanResize || IsLiveReadOnly || index < 0 || index >= Count)
        {
            return false;
        }

        // Shared arrays hold the same index in every owner, so one index addresses each replacement.
        if (ReplacesArrays)
        {
            return PlanAll(Owners, owner => owner.PlanArrayRemove(index)) is { } removals && ApplyArrayEdits(removals);
        }

        if (_collections is not null)
        {
            var entry = SharedEntries()[index];
            return ApplyAll(_collections, collection => collection.RemoveAt(
                collection.Entries().ToList().FindIndex(candidate => candidate.Name == entry.Name)));
        }

        if (_dictionary is not { } map)
        {
            var oldValue = _list![index];
            return Mutate($"{_source.Name}[{index}]", () => _list.RemoveAt(index),
                new CollectionChange(CollectionChangeKind.Remove, index, -1, null, oldValue, null));
        }

        var key = Keys()[index]!;
        var removedValue = map[key];
        return Mutate($"{_source.Name}[{key}]", () => map.Remove(key),
            new CollectionChange(CollectionChangeKind.Remove, index, -1, key, removedValue, null));
    }

    /// <summary>
    /// Moves the entry at <paramref name="from"/> so it ends up at <paramref name="to"/>, shifting the entries
    /// between them by one. Works in place, so arrays reorder too.
    /// </summary>
    /// <param name="from">Current index of the entry.</param>
    /// <param name="to">Index the entry has after the move.</param>
    /// <returns>True when the entry moved.</returns>
    public bool Move(int from, int to)
    {
        if (!CanReorder || IsLiveReadOnly || from == to || (uint)from >= (uint)Count || (uint)to >= (uint)Count)
        {
            return false;
        }

        if (_collections is not null)
        {
            return ApplyAll(_collections, collection => collection.Move(from, to));
        }

        var movedValue = _list![from];
        return Mutate($"{_source.Name}[{from}]", () =>
        {
            var entries = _list!;
            var moved = entries[from];
            var step = from < to ? 1 : -1;
            for (var i = from; i != to; i += step)
            {
                entries[i] = entries[i + step];
            }

            entries[to] = moved;
        }, new CollectionChange(CollectionChangeKind.Move, from, to, null, movedValue, movedValue));
    }

    /// <summary>
    /// Applies a change to the collection and notifies the owner. A throwing change — a value of the wrong type,
    /// a collection that refuses it — is reported as a write failure rather than escaping into the GUI frame.
    /// </summary>
    /// <param name="member">The collection member and entry, for the failure report.</param>
    /// <param name="change">The mutation.</param>
    /// <param name="context">The change details passed to the owner callback, when one is bound.</param>
    /// <returns>True when the change was applied.</returns>
    bool Mutate(string member, Action change, CollectionChange? context = null)
    {
        if (IsLiveReadOnly)
        {
            return false;
        }

        try
        {
            if (context is not null)
            {
                _source.NotifyCollectionChanging(context);
            }
            change();
        }
        catch (Exception ex)
        {
            _source.Options.Report(FormFailureKind.Write, _source.Target, member, ex);
            return false;
        }

        if (context?.Kind is CollectionChangeKind.Add or CollectionChangeKind.Remove or CollectionChangeKind.Move)
        {
            _source.ClearStagedCollectionEntries();
        }

        if (context is not null)
        {
            _source.NotifyCollectionChanged(context);
        }

        _source.Touch();
        return true;
    }

    IReadOnlyList<FormField> SharedEntries()
    {
        var entries = _collections!.Select(collection => collection.Entries()).ToArray();
        var result = new List<FormField>();
        foreach (var entry in entries[0])
        {
            var shared = entries.Select(list => list.FirstOrDefault(candidate => candidate.Name == entry.Name)).ToArray();
            if (shared.All(candidate => candidate is not null))
            {
                result.Add(FormField.Combine(shared.OfType<FormField>()));
            }
        }
        return result;
    }

    static bool ApplyAll<T>(IEnumerable<T> sources, Func<T, bool> change)
    {
        var success = true;
        foreach (var source in sources)
        {
            success &= change(source);
        }

        return success;
    }

    List<object?> Keys() => [.. _dictionary!.Keys.Cast<object?>()];

    /// <summary>A key type a fresh entry can be invented for: text, or a whole number to count up.</summary>
    bool CanInventKey =>
        _keyType == typeof(string) || _keyType == typeof(int) || _keyType == typeof(long);

    /// <summary>
    /// The first key not already present. A dictionary has no "append", so adding an entry from a
    /// form means choosing a placeholder the user then edits.
    /// </summary>
    object? InventKey()
    {
        var map = _dictionary!;

        for (var i = 0; i < map.Count + 1; i++)
        {
            var candidate = _keyType == typeof(string)
                ? (i == 0 ? "New Key" : $"New Key {i}")
                : _keyType == typeof(long) ? (object)(long)i : i;

            if (!map.Contains(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>The generic argument of <paramref name="definition"/> that <paramref name="type"/> closes.</summary>
    static Type ArgumentOf(Type type, Type definition, int index) =>
        type.GetInterfaces()
            .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == definition)
            ?.GetGenericArguments()[index]
        ?? typeof(object);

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
