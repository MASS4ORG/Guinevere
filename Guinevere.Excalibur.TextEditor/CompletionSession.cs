namespace Guinevere;

/// <summary>An open completion list: the provider's items narrowed to what has been typed since it opened.</summary>
public sealed class CompletionSession
{
    readonly IReadOnlyList<CompletionItem> _all;
    Dictionary<CompletionItem, CompletionItem>? _resolved;

    internal CompletionSession(CompletionList list)
    {
        ReplaceStart = list.ReplaceStart;
        _all = list.Items.Any(static item => item.SortText is not null)
            ? [.. list.Items.OrderBy(static item => item.SortText ?? item.Label, StringComparer.Ordinal)]
            : list.Items;
        Items = _all;
    }

    /// <summary>Start of the range an accepted item replaces.</summary>
    public int ReplaceStart { get; }

    /// <summary>The items matching the typed prefix, best first.</summary>
    public IReadOnlyList<CompletionItem> Items { get; private set; }

    /// <summary>Index of the highlighted item.</summary>
    public int Selected { get; internal set; }

    /// <summary>The highlighted item as the provider resolved it when it did, or null when nothing matches.</summary>
    public CompletionItem? SelectedItem => RawSelectedItem is { } item && _resolved?.TryGetValue(item, out var resolved) == true
        ? resolved
        : RawSelectedItem;

    /// <summary>The highlighted item exactly as listed, which resolved copies are keyed by.</summary>
    internal CompletionItem? RawSelectedItem =>
        Items.Count == 0 ? null : Items[Math.Clamp(Selected, 0, Items.Count - 1)];

    /// <summary>Remembers the provider's resolved copy of a listed item.</summary>
    internal void SetResolved(CompletionItem item, CompletionItem resolved) =>
        (_resolved ??= new Dictionary<CompletionItem, CompletionItem>(ReferenceEqualityComparer.Instance))[item] = resolved;

    /// <summary>Narrows the items to those starting with the prefix, ignoring case; returns whether any remain.</summary>
    internal bool Filter(string prefix)
    {
        var selected = RawSelectedItem;
        Items = prefix.Length == 0
            ? _all
            : [.. _all.Where(item => (item.FilterText ?? item.Label).StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(item.FilterText ?? item.Label, prefix, StringComparison.Ordinal))];
        Selected = selected is null ? 0 : Math.Max(0, Items.ToList().IndexOf(selected));
        return Items.Count > 0;
    }

    /// <summary>Moves the highlight, wrapping around the list.</summary>
    internal void MoveSelection(int delta)
    {
        if (Items.Count > 0)
        {
            Selected = ((Selected + delta) % Items.Count + Items.Count) % Items.Count;
        }
    }
}
