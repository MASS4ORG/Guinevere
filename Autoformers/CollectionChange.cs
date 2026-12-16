namespace Autoformers;

/// <summary>
/// Identifies the kind of form edit made to a collection, using Odin's names where the form can make the edit.
/// The form never inserts at a position, clears or removes by value, so those kinds do not exist.
/// </summary>
public enum CollectionChangeKind
{
    /// <summary>An entry was added at the end of a list or array, or under a new key.</summary>
    Add,
    /// <summary>A list or array entry was removed by position.</summary>
    RemoveIndex,
    /// <summary>A dictionary entry was removed by key.</summary>
    RemoveKey,
    /// <summary>A dictionary value was set through its key.</summary>
    SetKey,
    /// <summary>An existing list entry moved.</summary>
    Move,
    /// <summary>A list or array entry value was edited.</summary>
    ItemEdit,
}

/// <summary>Describes one successful collection edit, including the affected entry and its positions.</summary>
/// <param name="Kind">The edit operation.</param>
/// <param name="OldIndex">The entry position before the edit, or -1 when not applicable.</param>
/// <param name="NewIndex">The entry position after the edit, or -1 when not applicable.</param>
/// <param name="Key">The dictionary key, or null for a list.</param>
/// <param name="OldValue">The entry value before the edit.</param>
/// <param name="NewValue">The entry value after the edit.</param>
[PublicAPI]
public sealed record CollectionChange(CollectionChangeKind Kind, int OldIndex, int NewIndex, object? Key,
    object? OldValue, object? NewValue);
