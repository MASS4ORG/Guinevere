namespace Guinevere;

/// <summary>A classified range of the text, colored over the highlighter's tokens.</summary>
/// <param name="Start">First offset of the token.</param>
/// <param name="Length">Length of the token; tokens spanning lines color their first line only.</param>
/// <param name="Type">The kind, such as <c>class</c> or <c>function</c>, looked up as the <c>semantic-&lt;type&gt;</c> rule.</param>
/// <param name="Modifiers">Extra qualities such as <c>static</c>, looked up as <c>semantic-&lt;type&gt;-&lt;modifier&gt;</c>.</param>
public readonly record struct SemanticToken(int Start, int Length, string Type,
    IReadOnlyList<string>? Modifiers = null);

/// <summary>Classifies the whole text of a snapshot.</summary>
public interface ISemanticTokensProvider
{
    /// <summary>The tokens of a snapshot, in any order; cancelled when a newer version supersedes it.</summary>
    Task<IReadOnlyList<SemanticToken>> GetTokensAsync(TextSnapshot snapshot, CancellationToken cancellation);
}

/// <summary>What an inlay hint annotates.</summary>
public enum InlayHintKind
{
    /// <summary>An inferred type.</summary>
    Type,

    /// <summary>The name of an argument's parameter.</summary>
    Parameter,

    /// <summary>Anything else.</summary>
    Other,
}

/// <summary>Text drawn inline before an offset that is not part of the document.</summary>
/// <param name="Offset">The offset the hint is drawn before.</param>
/// <param name="Label">The hint text.</param>
/// <param name="Kind">What the hint annotates.</param>
/// <param name="PaddingLeft">Whether a space is drawn before the label.</param>
/// <param name="PaddingRight">Whether a space is drawn after the label.</param>
public readonly record struct InlayHint(int Offset, string Label, InlayHintKind Kind = InlayHintKind.Other,
    bool PaddingLeft = false, bool PaddingRight = false);

/// <summary>Annotates a range of a snapshot with inline hints.</summary>
public interface IInlayHintsProvider
{
    /// <summary>The hints between two offsets; cancelled when the text or the visible range moves on.</summary>
    Task<IReadOnlyList<InlayHint>> GetInlayHintsAsync(TextSnapshot snapshot, int startOffset, int endOffset,
        CancellationToken cancellation);
}

/// <summary>How a highlighted occurrence is used.</summary>
public enum DocumentHighlightKind
{
    /// <summary>A textual occurrence.</summary>
    Text,

    /// <summary>The symbol is read.</summary>
    Read,

    /// <summary>The symbol is written.</summary>
    Write,
}

/// <summary>An occurrence of the symbol at the caret.</summary>
/// <param name="Start">First offset of the occurrence.</param>
/// <param name="Length">Length of the occurrence.</param>
/// <param name="Kind">How it is used.</param>
public readonly record struct DocumentHighlight(int Start, int Length,
    DocumentHighlightKind Kind = DocumentHighlightKind.Text);

/// <summary>Finds the other occurrences of the symbol at the caret.</summary>
public interface IDocumentHighlightProvider
{
    /// <summary>The occurrences of the symbol at an offset; cancelled when the caret or text moves on.</summary>
    Task<IReadOnlyList<DocumentHighlight>> GetHighlightsAsync(TextSnapshot snapshot, int offset,
        CancellationToken cancellation);
}
