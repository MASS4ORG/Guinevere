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

    /// <summary>The form field this collection edits.</summary>
    internal FormField Field => _source;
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
                            new CollectionChange(CollectionChangeKind.SetKey, -1, -1, key, oldValue, value));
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
            entry.InheritElementBounds(_source);
            entry.InheritElementTypeFilter(_source);
            entry.CollectionPathAttribute = (Attribute?)_source.Attribute<FilePathAttribute>()
                ?? _source.Attribute<FolderPathAttribute>();
            entry.BindPathValidation(_source.Attribute<FilePathAttribute>(), _source.Attribute<FolderPathAttribute>());
            if (_source.ElementDropdownPolicy is { DrawElements: true } dropdown)
            {
                entry.BindElementOptions(() => _source.ElementOptions(index, CurrentList, dropdown), dropdown.Settings);
            }
            return entry;
        })];
    }

    /// <summary>Why a list element may not take <paramref name="value"/>, or null when it may.</summary>
    string? ElementRefusal(IList entries, int index, object? value) =>
        _source.ElementDropdownPolicy is { IsUnique: true } && FormField.HeldByOther(entries, index, value)
            ? $"Value '{value}' is already in the list."
            : null;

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

        if (context?.Kind is CollectionChangeKind.Add or CollectionChangeKind.RemoveIndex
            or CollectionChangeKind.RemoveKey or CollectionChangeKind.Move)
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
}
