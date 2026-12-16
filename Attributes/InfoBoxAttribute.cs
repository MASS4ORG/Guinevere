namespace MASS4.Attributes;

/// <summary>
/// Shows a localized callout above a member or a <c>[Button]</c> method without changing its editing behavior.
/// Several callouts on one member stack in declaration order.
/// </summary>
/// <param name="message">The callout text, or a <c>$member</c> that supplies it.</param>
/// <param name="type">The visual severity.</param>
/// <param name="visibleIfMemberName">An optional boolean owner member that controls visibility.</param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method,
    AllowMultiple = true, Inherited = true)]
public sealed class InfoBoxAttribute(string message, InfoBoxType type = InfoBoxType.Info,
    string? visibleIfMemberName = null) : Attribute
{
    /// <summary>Creates an informational callout shown while the named boolean member is true.</summary>
    /// <param name="message">The callout text, or a <c>$member</c> that supplies it.</param>
    /// <param name="visibleIfMemberName">The boolean owner member that controls visibility.</param>
    public InfoBoxAttribute(string message, string visibleIfMemberName)
        : this(message, InfoBoxType.Info, visibleIfMemberName)
    {
    }

    /// <summary>The callout text before optional host translation.</summary>
    public string Message { get; } = message;

    /// <summary>The visual severity.</summary>
    public InfoBoxType Type { get; } = type;

    /// <summary>The optional boolean member that controls whether the callout is shown.</summary>
    public string? VisibleIfMemberName { get; } = visibleIfMemberName;

    /// <summary>A glyph drawn before the message; null uses the severity's default glyph and empty shows none.</summary>
    public string? Icon { get; set; }

    /// <summary>The icon color as hex, RGB(A) or a color name; null uses the severity color.</summary>
    public string? IconColor { get; set; }
}
