namespace Autoformers;

/// <summary>What a form was doing when it caught an exception.</summary>
public enum FormFailureKind
{
    /// <summary>A getter threw while the value was read.</summary>
    Read,

    /// <summary>A setter threw or rejected the value.</summary>
    Write,

    /// <summary>A <c>[Button]</c> action threw.</summary>
    Action,

    /// <summary>A runtime visibility or editing condition threw.</summary>
    Condition,

    /// <summary>A named input validator could not be resolved or threw while running.</summary>
    Validation,

    /// <summary>A presentation hint could not represent a field's declared value.</summary>
    Presentation,

    /// <summary>A named value-change callback could not be resolved or threw while running.</summary>
    Callback,
}

/// <summary>Importance assigned to a validation result.</summary>
[PublicAPI]
public enum ValidationSeverity
{
    /// <summary>Provides information without indicating an error.</summary>
    Information,
    /// <summary>Reports a condition that may need attention.</summary>
    Warning,
    /// <summary>Reports an invalid value or validation failure.</summary>
    Error
}

/// <summary>A headless validation result with stable owner, member and validator identity.</summary>
[PublicAPI]
public sealed record FormValidationResult(object Target, string Member, string Validator,
    ValidationSeverity Severity, string Message)
{
    internal bool IsRequired { get; init; }
}

/// <summary>An exception the form caught instead of letting it escape into the GUI frame.</summary>
/// <param name="Kind">What the form was doing.</param>
/// <param name="Target">The object whose member failed.</param>
/// <param name="Member">The member or action name.</param>
/// <param name="Exception">The exception, unwrapped from reflection's invocation wrapper.</param>
public sealed record FormFailure(FormFailureKind Kind, object Target, string Member, Exception Exception);
