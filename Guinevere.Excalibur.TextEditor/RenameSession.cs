namespace Guinevere;

/// <summary>An open rename box: the name it replaces and the text it started with.</summary>
/// <param name="Start">First offset of the name being renamed.</param>
/// <param name="Length">Length of the name being renamed.</param>
/// <param name="Placeholder">The text the box started with; confirming it unchanged raises no request.</param>
public sealed record RenameSession(int Start, int Length, string Placeholder)
{
    /// <summary>Tells one rename box from the next, so each starts with fresh edit state.</summary>
    internal int Id { get; init; }
}
