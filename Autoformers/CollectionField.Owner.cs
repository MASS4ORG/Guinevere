namespace Autoformers;

/// <summary>Add and remove through owner methods that change the list themselves.</summary>
public sealed partial class CollectionField
{
    /// <summary>Calls the owner's add method, which appends to the list itself.</summary>
    bool AddByOwner(FormField.CustomAdd custom) =>
        custom.Create is { } create
        && RunOwnerMethod(custom.Name, () => create(_source.Target),
            new CollectionChange(CollectionChangeKind.Add, -1, CurrentList.Count, null, null, null));

    /// <summary>
    /// Runs an owner method that adds or removes the entry itself. The collection callbacks fire as for a form edit,
    /// except that the after-change callback fires only when the entry count changed, since the method may do
    /// nothing. A throwing method is reported as a write failure.
    /// </summary>
    /// <param name="member">The owner method, for the failure report.</param>
    /// <param name="run">Calls the method.</param>
    /// <param name="change">The change the method is expected to make.</param>
    /// <returns>True when the entry count changed.</returns>
    bool RunOwnerMethod(string member, Action run, CollectionChange change)
    {
        var before = CurrentList.Count;
        try
        {
            _source.NotifyCollectionChanging(change);
            run();
        }
        catch (Exception exception)
        {
            _source.Options.Report(FormFailureKind.Write, _source.Target, member, exception);
            return false;
        }
        finally
        {
            // The method may have replaced an array through the owner's field.
            if (_source.GetValue() is IList current)
            {
                _list = current;
            }
        }

        if (CurrentList.Count == before)
        {
            return false;
        }

        var applied = change.Kind == CollectionChangeKind.Add && CurrentList.Count > before
            ? change with { NewIndex = before, NewValue = CurrentList[before] }
            : change;
        _source.ClearStagedCollectionEntries();
        _source.NotifyCollectionChanged(applied);
        _source.Touch();
        return true;
    }
}
