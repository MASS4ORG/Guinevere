namespace Autoformers;

public sealed partial class CollectionField
{
    /// <summary>
    /// Removes the entry at <paramref name="index"/> in enumeration order. A list with a custom remove function
    /// calls that owner method instead; on a shared list each owner removes through its own.
    /// </summary>
    /// <param name="index">Zero-based position among <see cref="Entries"/>.</param>
    /// <returns>True when an entry was removed.</returns>
    public bool RemoveAt(int index)
    {
        if (!CanResize || IsLiveReadOnly || index < 0 || index >= Count)
        {
            return false;
        }

        if (_collections is null && _source.CustomRemovePolicy is { } custom)
        {
            return RemoveByOwner(custom, index);
        }

        // Shared arrays hold the same index in every owner, so one index addresses each replacement.
        if (ReplacesArrays && Owners.All(static owner => owner._source.CustomRemovePolicy is null))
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
                new CollectionChange(CollectionChangeKind.RemoveIndex, index, -1, null, oldValue, null));
        }

        var key = Keys()[index]!;
        var removedValue = map[key];
        return Mutate($"{_source.Name}[{key}]", () => map.Remove(key),
            new CollectionChange(CollectionChangeKind.RemoveKey, index, -1, key, removedValue, null));
    }

    /// <summary>Calls the owner's remove method for the entry at <paramref name="index"/>; unbound refuses.</summary>
    bool RemoveByOwner(FormField.CustomRemove custom, int index)
    {
        if (custom.Remove is not { } remove || _list is null)
        {
            return false;
        }

        var oldValue = _list[index];
        return RunOwnerMethod(custom.Name, () => remove(_source.Target, custom.ByIndex ? index : oldValue),
            new CollectionChange(CollectionChangeKind.RemoveIndex, index, -1, null, oldValue, null));
    }
}
