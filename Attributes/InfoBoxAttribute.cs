namespace MASS4.Attributes;

/// <summary>Shows a localized callout above a member without changing its editing behavior.</summary>
/// <param name="message">The callout text.</param>
/// <param name="type">The visual severity.</param>
/// <param name="visibleIfMemberName">An optional boolean owner member that controls visibility.</param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = true)]
public sealed class InfoBoxAttribute(string message, InfoBoxType type = InfoBoxType.Info,
    string? visibleIfMemberName = null) : Attribute
{
    /// <summary>The callout text before optional host translation.</summary>
    public string Message { get; } = message;

    /// <summary>The visual severity.</summary>
    public InfoBoxType Type { get; } = type;

    /// <summary>The optional boolean member that controls whether the callout is shown.</summary>
    public string? VisibleIfMemberName { get; } = visibleIfMemberName;
}
