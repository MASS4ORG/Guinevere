namespace Guinevere;

/// <summary>A requested inclusion or removal of one option.</summary>
/// <param name="Item">The option affected by the edit.</param>
/// <param name="Selected">Whether the option should be included.</param>
public readonly record struct SelectionChange<T>(T Item, bool Selected);

/// <summary>The controlled multi-selection arithmetic behind a multi-select dropdown.</summary>
public static class SelectionModel
{
    /// <summary>
    /// Applies <paramref name="changes"/> to <paramref name="selected"/> under <paramref name="comparer"/>, so
    /// duplicates collapse and hidden or unknown selections survive.
    /// </summary>
    /// <returns>Distinct values in option order, then values outside the options in their input order.</returns>
    public static IReadOnlyList<T> Apply<T>(IReadOnlyList<T> options, IEnumerable<T> selected,
        IReadOnlyList<SelectionChange<T>> changes, IEqualityComparer<T> comparer)
    {
        var initial = selected.ToArray();
        var membership = new HashSet<T>(initial, comparer);
        foreach (var change in changes)
        {
            if (change.Selected)
            {
                membership.Add(change.Item);
            }
            else
            {
                membership.Remove(change.Item);
            }
        }

        var ordered = new List<T>(membership.Count);
        foreach (var item in options)
        {
            if (membership.Remove(item))
            {
                ordered.Add(item);
            }
        }

        foreach (var item in initial)
        {
            if (membership.Remove(item))
            {
                ordered.Add(item);
            }
        }

        return ordered.AsReadOnly();
    }

    /// <summary>The edit an activated row requests: single-select rows always select, multi-select rows toggle.</summary>
    /// <param name="item">The activated option.</param>
    /// <param name="isSelected">Whether the option is selected now.</param>
    /// <param name="isMixed">Whether only some owners select the option, so activating selects it for all.</param>
    /// <param name="multiple">Whether the control selects several options.</param>
    public static SelectionChange<T> Toggle<T>(T item, bool isSelected, bool isMixed, bool multiple) =>
        new(item, !multiple || !isSelected || isMixed);
}
