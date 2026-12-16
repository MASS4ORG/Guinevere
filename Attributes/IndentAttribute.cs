namespace MASS4.Attributes;

/// <summary>
/// Indents a field row by whole levels; one level is the form style's indent width. A negative level outdents,
/// and the total indent never drops below zero.
/// </summary>
/// <param name="indentLevel">The number of indent levels to add; negative values remove levels.</param>
public sealed class IndentAttribute(int indentLevel = 1) : Attribute
{
    /// <summary>The number of indent levels.</summary>
    public int IndentLevel { get; } = indentLevel;
}
