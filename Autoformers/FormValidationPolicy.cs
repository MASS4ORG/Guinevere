namespace Autoformers;

/// <summary>Defines when form validation affects edits.</summary>
[PublicAPI]
public enum FormValidationPolicy
{
    /// <summary>Expose validation results while allowing edits.</summary>
    Informational,

    /// <summary>Reject an edit when any validator fails for its proposed value.</summary>
    RejectInvalid,

    /// <summary>Keep proposed values pending until <see cref="FormField.Commit"/> accepts them.</summary>
    StageUntilCommit,
}
