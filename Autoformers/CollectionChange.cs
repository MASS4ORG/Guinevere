namespace Autoformers;

/// <summary>Identifies the kind of form edit made to a collection.</summary>
public enum CollectionChangeKind
{
    /// <summary>An entry was added.</summary>
    Add,
    /// <summary>An entry was removed.</summary>
    Remove,
    /// <summary>An existing list entry moved.</summary>
    Move,
    /// <summary>An entry value was edited.</summary>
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
