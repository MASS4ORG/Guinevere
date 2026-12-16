using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

/// <summary>Demonstrates conditional visibility and editing from bool members and a parameterless method.</summary>
public sealed class ConditionsDemo
{
    /// <summary>Selects which settings are relevant.</summary>
    public bool ShowAdvanced { get; set; }

    /// <summary>Controls whether the name editor is available.</summary>
    public bool CanEditName { get; set; }

    /// <summary>Turns on extra settings and demonstrates a property-backed show condition.</summary>
    [ShowIf(nameof(ShowAdvanced))]
    public float AdvancedScale { get; set; } = 1f;

    /// <summary>Appears while advanced mode is off.</summary>
    [HideIf(nameof(ShowAdvanced))]
    public string BasicDescription { get; set; } = "Basic mode";

    /// <summary>Can be edited when the bool field is checked.</summary>
    [EnableIf(nameof(CanEditName))]
    public string Name { get; set; } = "Example";

    /// <summary>Cannot be edited when the method reports a locked state.</summary>
    [DisableIf(nameof(IsLocked))]
    public int LockedCount { get; set; } = 3;

    /// <summary>The permissions that gate <see cref="WriteNote"/> and <see cref="ExecuteNote"/>.</summary>
    public Access Permissions { get; set; } = Access.Read;

    /// <summary>Visible once the Write bit is set.</summary>
    [ShowIf(nameof(Permissions), Access.Write)]
    public string WriteNote { get; set; } = "Writable";

    /// <summary>Visible once both the Read and Execute bits are set.</summary>
    [ShowIf(nameof(Permissions), Access.Read | Access.Execute)]
    public string ExecuteNote { get; set; } = "Executable";

    /// <summary>Reports whether the dependent field must stay locked.</summary>
    public bool IsLocked() => !CanEditName;

    /// <summary>Flags used by the permission conditions.</summary>
    [Flags]
    public enum Access
    {
        /// <summary>No access.</summary>
        None = 0,
        /// <summary>May read.</summary>
        Read = 1,
        /// <summary>May write.</summary>
        Write = 2,
        /// <summary>May execute.</summary>
        Execute = 4,
    }
}
