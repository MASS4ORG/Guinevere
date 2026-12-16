namespace MASS4.Attributes;

/// <summary>
/// Shows a message under the field while its value is missing: null, an empty string or an empty collection. Only
/// a message; it never blocks a write.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class RequiredAttribute : Attribute
{
    /// <summary>Creates a requirement with the default message and <see cref="InfoBoxType.Error"/> severity.</summary>
    /// <param name="message">The text, or <c>$member</c> to read it; null for a default naming the field.</param>
    public RequiredAttribute(string? message = null) => Message = message;

    /// <summary>Creates a requirement with the default message shown at the given severity.</summary>
    /// <param name="messageType">The severity shown.</param>
    public RequiredAttribute(InfoBoxType messageType) => MessageType = messageType;

    /// <summary>Creates a requirement with its own message shown at the given severity.</summary>
    /// <param name="errorMessage">The message text, or <c>$member</c> to read it; null for the default.</param>
    /// <param name="messageType">The severity shown.</param>
    public RequiredAttribute(string? errorMessage, InfoBoxType messageType)
    {
        Message = errorMessage;
        MessageType = messageType;
    }

    /// <summary>The message text or <c>$member</c> reference, or null for the default.</summary>
    public string? Message { get; set; }

    /// <summary>The same value as <see cref="Message"/>, under Odin's name.</summary>
    public string? ErrorMessage
    {
        get => Message;
        set => Message = value;
    }

    /// <summary>The severity shown while the value is missing; a plain box shows as information.</summary>
    public InfoBoxType MessageType { get; set; } = InfoBoxType.Error;
}
