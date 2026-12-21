namespace Guinevere;

/// <summary>How a formatter lays out the text, taken from the editor's settings.</summary>
/// <param name="TabSize">Columns between tab stops.</param>
/// <param name="InsertSpaces">Whether indentation uses spaces instead of tab characters.</param>
public readonly record struct FormattingOptions(int TabSize, bool InsertSpaces);

/// <summary>Reformats a range of a snapshot, typically by asking a language server or running a formatter.</summary>
public interface IFormattingProvider
{
    /// <summary>
    /// The edits that format a range of the snapshot, in the snapshot's offsets; <paramref name="length"/> covers the
    /// whole text when the document is formatted. Cancelled when a newer request supersedes it.
    /// </summary>
    Task<IReadOnlyList<TextEdit>> FormatAsync(TextSnapshot snapshot, int start, int length, FormattingOptions options,
        CancellationToken cancellation);
}
