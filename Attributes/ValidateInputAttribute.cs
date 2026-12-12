namespace MASS4.Attributes;

/// <summary>Shows an error while the named boolean validator returns false; it never blocks edits.</summary>
/// <param name="validatorName">A boolean field/property, or a parameterless method or method accepting the field value.</param>
/// <param name="message">The error text; omitted to use the field label followed by "is invalid".</param>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = true, Inherited = true)]
public sealed class ValidateInputAttribute(string validatorName, string? message = null) : Attribute
{
    /// <summary>The boolean validator on the inspected object.</summary>
    public string ValidatorName { get; } = string.IsNullOrWhiteSpace(validatorName)
        ? throw new ArgumentException("A validator member name is required.", nameof(validatorName))
        : validatorName;

    /// <summary>The error text, or null for the default based on the member label.</summary>
    public string? Message { get; } = message;
}
