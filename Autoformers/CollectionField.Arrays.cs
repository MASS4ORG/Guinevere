namespace Autoformers;

/// <summary>
/// Resizing an array. An array has no add or remove of its own, so a change writes a replacement array through each
/// owner's field, which runs the owner's validation, value callback and collection callbacks like any field edit.
/// </summary>
public sealed partial class CollectionField
{
    /// <summary>One owner's replacement array and the change it describes, planned before any owner is written.</summary>
    readonly record struct ArrayEdit(CollectionField Owner, IList Next, CollectionChange Change);

    /// <summary>Whether every owner holds a system array, which resizes by replacement rather than in place.</summary>
    bool ReplacesArrays => Owners.All(static owner => owner._list is Array);

    IReadOnlyList<CollectionField> Owners => _collections ?? [this];

    /// <summary>The replacement that appends a new default entry, or null when the add is refused.</summary>
    ArrayEdit? PlanArrayAdd() => TryNewListValue(out var value) ? PlanArrayAppend(value) : null;

    /// <summary>The replacement that appends <paramref name="value"/>, or null when the array cannot be built.</summary>
    ArrayEdit? PlanArrayAppend(object? value)
    {
        var current = (Array)_list!;
        var next = Array.CreateInstance(current.GetType().GetElementType()!, current.Length + 1);
        try
        {
            Array.Copy(current, next, current.Length);
            next.SetValue(value, current.Length);
        }
        catch (Exception exception)
        {
            _source.Options.Report(FormFailureKind.Write, _source.Target, _source.Name, exception);
            return null;
        }

        return new ArrayEdit(this, next,
            new CollectionChange(CollectionChangeKind.Add, -1, current.Length, null, null, value));
    }

    /// <summary>The replacement that drops the entry at <paramref name="index"/>.</summary>
    ArrayEdit PlanArrayRemove(int index)
    {
        var current = (Array)_list!;
        var next = Array.CreateInstance(current.GetType().GetElementType()!, current.Length - 1);
        Array.Copy(current, 0, next, 0, index);
        Array.Copy(current, index + 1, next, index, current.Length - index - 1);

        return new ArrayEdit(this, next,
            new CollectionChange(CollectionChangeKind.RemoveIndex, index, -1, null, current.GetValue(index), null));
    }

    /// <summary>Plans every owner's replacement, or returns null as soon as one owner refuses, so none is written.</summary>
    static ArrayEdit[]? PlanAll(IReadOnlyList<CollectionField> owners, Func<CollectionField, ArrayEdit?> plan)
    {
        var edits = new ArrayEdit[owners.Count];
        for (var index = 0; index < owners.Count; index++)
        {
            if (plan(owners[index]) is not { } edit)
            {
                return null;
            }

            edits[index] = edit;
        }

        return edits;
    }

    /// <summary>
    /// Writes every owner's replacement through its field, so validation and the owner's value and collection
    /// callbacks run as for any edit. A refused or failed write leaves every owner as it was.
    /// </summary>
    bool ApplyArrayEdits(IReadOnlyList<ArrayEdit> edits)
    {
        if (edits.Any(static edit => edit.Owner._source.RefusesReplacement(edit.Next)))
        {
            _source.Options.Report(FormFailureKind.Write, _source.Target, _source.Name,
                new InvalidOperationException($"Validation rejects the change to {_source.Name}."));
            return false;
        }

        foreach (var edit in edits)
        {
            edit.Owner._source.NotifyCollectionChanging(edit.Change);
        }

        if (!FormField.WriteAllOrNone([.. edits.Select(static edit => (edit.Owner._source, (object?)edit.Next))]))
        {
            return false;
        }

        foreach (var edit in edits)
        {
            edit.Owner._list = edit.Next;
            edit.Owner._source.ClearStagedCollectionEntries();
            edit.Owner._source.NotifyCollectionChanged(edit.Change);
        }

        return true;
    }
}
