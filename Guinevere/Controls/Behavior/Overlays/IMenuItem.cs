namespace Guinevere;

/// <summary>
/// What <see cref="MenuBehavior"/> needs to know about a menu row, so any item model can be driven by it.
/// </summary>
public interface IMenuItem
{
    /// <summary>The row's id within its menu; it names the row's submenu in the behavior's state.</summary>
    string Key { get; }

    /// <summary>Whether the row can be selected and activated.</summary>
    bool IsEnabled { get; }

    /// <summary>Whether the row is a divider that navigation skips.</summary>
    bool IsSeparator { get; }

    /// <summary>The rows of the row's submenu, or null or empty when it has none.</summary>
    IReadOnlyList<IMenuItem>? Children { get; }
}
