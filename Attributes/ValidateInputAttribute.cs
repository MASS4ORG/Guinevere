namespace MASS4.Attributes;

/// <summary>
/// Shows a message while the named validator returns false; it never blocks edits unless the form options reject
/// invalid values. The validator is a bool field, property or parameterless method, or a method such as
/// <c>bool M(T value)</c>, <c>bool M(T value, ref string message)</c> or
/// <c>bool M(T value, ref string message, ref InfoBoxType? messageType)</c>; a null type keeps
/// <see cref="MessageType"/>.
/// </summary>
/// <param name="condition">The validator member on the inspected object.</param>
/// <param name="defaultMessage">The text, or <c>$member</c> to read it; null for the label plus "is invalid".</param>
/// <param name="messageType">The severity shown; <see cref="InfoBoxType.None"/> is shown as information.</param>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = true, Inherited = true)]
public sealed class ValidateInputAttribute(string condition, string? defaultMessage = null,
    InfoBoxType messageType = InfoBoxType.Error) : Attribute
{
    /// <summary>The validator member on the inspected object.</summary>
    public string Condition { get; } = string.IsNullOrWhiteSpace(condition)
        ? throw new ArgumentException("A validator member name is required.", nameof(condition))
        : condition;

    /// <summary>The message text or <c>$member</c> reference, or null for the default.</summary>
    public string? DefaultMessage { get; } = defaultMessage;

    /// <summary>The severity shown while the validator fails, unless a validator method sets another.</summary>
    public InfoBoxType MessageType { get; set; } = messageType;

    /// <summary>
    /// Whether the validator also reflects edits to child members of the value. Forms revalidate every frame from the
    /// live value, so child edits are always seen and this only exists for source compatibility.
    /// </summary>
    public bool IncludeChildren { get; set; } = true;

    /// <summary>
    /// Whether the validator keeps running between edits. Forms revalidate every frame, so it is always effectively
    /// on; the property exists for source compatibility.
    /// </summary>
    public bool ContinuousValidationCheck { get; set; }
}
