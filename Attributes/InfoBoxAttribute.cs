namespace MASS4.Attributes;

/// <summary>Shows a localized callout above a member without changing its editing behavior.</summary>
/// <param name="message">The callout text.</param>
/// <param name="type">The visual severity.</param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = true)]
public sealed class InfoBoxAttribute(string message, InfoBoxType type = InfoBoxType.Info) : Attribute
{
    /// <summary>The callout text before optional host translation.</summary>
    public string Message { get; } = message;

    /// <summary>The visual severity.</summary>
    public InfoBoxType Type { get; } = type;
}
