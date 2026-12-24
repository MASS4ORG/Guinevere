namespace Guinevere;

/// <summary>An immutable version of a document handed to language providers, safe to read on any thread.</summary>
/// <param name="Buffer">The text of the version.</param>
/// <param name="Version">The document version it was taken at.</param>
public readonly record struct TextSnapshot(ITextBuffer Buffer, int Version);

/// <summary>How serious a diagnostic is.</summary>
public enum DiagnosticSeverity
{
    /// <summary>A hint, drawn faintly.</summary>
    Hint,

    /// <summary>Information.</summary>
    Information,

    /// <summary>A warning.</summary>
    Warning,

    /// <summary>An error.</summary>
    Error,
}

/// <summary>A problem reported for a range of a snapshot.</summary>
/// <param name="Start">First offset of the range.</param>
/// <param name="Length">Length of the range; zero marks a point.</param>
/// <param name="Severity">How serious it is.</param>
/// <param name="Message">Text shown on hover.</param>
public sealed record TextDiagnostic(int Start, int Length, DiagnosticSeverity Severity, string Message)
{
    /// <summary>The code of the rule that reported it, or null when the provider gives none.</summary>
    public string? Code { get; init; }

    /// <summary>Where the rule is documented, or null.</summary>
    public string? HelpLink { get; init; }
}

/// <summary>Lines that can collapse into their first line.</summary>
/// <param name="StartLine">The line that stays visible when folded.</param>
/// <param name="EndLine">The last line hidden when folded.</param>
public readonly record struct FoldingRange(int StartLine, int EndLine);

/// <summary>A completion offered at the caret.</summary>
/// <param name="Label">The text shown in the list and inserted by default.</param>
/// <param name="Kind">What it completes, shown as a hint.</param>
/// <param name="Detail">Extra text shown beside the label, or null.</param>
/// <param name="InsertText">Text inserted instead of the label, or null.</param>
public sealed record CompletionItem(string Label, SyntaxKind Kind = SyntaxKind.Plain, string? Detail = null,
    string? InsertText = null)
{
    /// <summary>What the item does, as Markdown, shown beside the list while it is selected; null for none.</summary>
    public string? Documentation { get; init; }

    /// <summary>The text typed prefixes are matched against instead of <see cref="Label"/>, or null.</summary>
    public string? FilterText { get; init; }

    /// <summary>The key the list is ordered by instead of the provider's order when any item has one, or null.</summary>
    public string? SortText { get; init; }

    /// <summary>Start of the range accepting this item replaces instead of the list's, or null.</summary>
    public int? ReplaceStart { get; init; }

    /// <summary>Length of the range accepting this item replaces, extended to the caret; null for the typed prefix.</summary>
    public int? ReplaceLength { get; init; }

    /// <summary>Edits applied together with the insertion, as one undo step, such as adding a missing import.</summary>
    public IReadOnlyList<TextEdit>? AdditionalEdits { get; init; }

    /// <summary>Characters that accept this item when typed while it is selected, or null for none.</summary>
    public IReadOnlyList<char>? CommitCharacters { get; init; }
}

/// <summary>Completions for one position.</summary>
/// <param name="ReplaceStart">Start of the range an accepted item replaces, normally the word before the caret.</param>
/// <param name="Items">The items, best first.</param>
public sealed record CompletionList(int ReplaceStart, IReadOnlyList<CompletionItem> Items);

/// <summary>Information shown while the pointer rests on a range.</summary>
/// <param name="Start">First offset the information is about.</param>
/// <param name="Length">Length of that range.</param>
/// <param name="Text">The text shown, as Markdown.</param>
public sealed record HoverInfo(int Start, int Length, string Text);

/// <summary>Reports problems in a snapshot, typically by running a compiler or linter.</summary>
public interface IDiagnosticsProvider
{
    /// <summary>The diagnostics of a snapshot; cancelled when a newer version supersedes it.</summary>
    Task<IReadOnlyList<TextDiagnostic>> GetDiagnosticsAsync(TextSnapshot snapshot, CancellationToken cancellation);
}

/// <summary>Finds the foldable regions of a snapshot.</summary>
public interface IFoldingProvider
{
    /// <summary>The foldable ranges, in any order; cancelled when a newer version supersedes it.</summary>
    Task<IReadOnlyList<FoldingRange>> GetFoldingRangesAsync(TextSnapshot snapshot, CancellationToken cancellation);
}

/// <summary>Offers completions at a position.</summary>
public interface ICompletionProvider
{
    /// <summary>Completions at an offset, or null for none; cancelled when the caret or text moves on.</summary>
    Task<CompletionList?> GetCompletionsAsync(TextSnapshot snapshot, int offset, CancellationToken cancellation);

    /// <summary>The item with its documentation and edits filled in, asked for when it is selected; cancelled on the next selection.</summary>
    Task<CompletionItem> ResolveAsync(CompletionItem item, CancellationToken cancellation) => Task.FromResult(item);
}

/// <summary>Describes what is under the pointer.</summary>
public interface IHoverProvider
{
    /// <summary>Information about an offset, or null; cancelled when the pointer moves on.</summary>
    Task<HoverInfo?> GetHoverAsync(TextSnapshot snapshot, int offset, CancellationToken cancellation);
}

/// <summary>
/// The language-specific parts of an editor. Every provider is optional and runs asynchronously against an immutable
/// snapshot, so language logic never blocks or reaches into the editor.
/// </summary>
public sealed record LanguageServices
{
    /// <summary>Plain text: no highlighting, indentation folding and word completion.</summary>
    public static LanguageServices PlainText { get; } = new()
    {
        Folding = IndentationFoldingProvider.Instance,
        Completion = WordCompletionProvider.Instance,
    };

    /// <summary>Tokenizes lines for coloring, or null for plain text.</summary>
    public ISyntaxHighlighter? Highlighter { get; init; }

    /// <summary>Reports problems, or null.</summary>
    public IDiagnosticsProvider? Diagnostics { get; init; }

    /// <summary>Finds foldable regions, or null.</summary>
    public IFoldingProvider? Folding { get; init; }

    /// <summary>Offers completions, or null.</summary>
    public ICompletionProvider? Completion { get; init; }

    /// <summary>Describes what is under the pointer, or null.</summary>
    public IHoverProvider? Hover { get; init; }

    /// <summary>Describes the call around the caret, or null.</summary>
    public ISignatureHelpProvider? SignatureHelp { get; init; }

    /// <summary>Decides what can be renamed; when null, rename works on the word at the caret.</summary>
    public IRenameProvider? Rename { get; init; }

    /// <summary>Classifies tokens beyond what the highlighter knows, or null.</summary>
    public ISemanticTokensProvider? SemanticTokens { get; init; }

    /// <summary>Draws hints inline in the visible lines, or null.</summary>
    public IInlayHintsProvider? InlayHints { get; init; }

    /// <summary>Offers actions for the caret's range, or null.</summary>
    public ICodeActionProvider? CodeActions { get; init; }

    /// <summary>Finds the other occurrences of the symbol at the caret, or null.</summary>
    public IDocumentHighlightProvider? Highlights { get; init; }

    /// <summary>Reformats the document or a range of it, or null.</summary>
    public IFormattingProvider? Formatting { get; init; }

    /// <summary>The line comment marker toggled by the comment command, or null when the language has none.</summary>
    public string? LineComment { get; init; }

    /// <summary>Bracket pairs used for matching, auto-closing and indentation, as open/close characters.</summary>
    public IReadOnlyList<(char Open, char Close)> Brackets { get; init; } = [('(', ')'), ('[', ']'), ('{', '}')];

    /// <summary>Quote characters closed automatically.</summary>
    public IReadOnlyList<char> Quotes { get; init; } = ['"', '\''];

    /// <summary>Services for a language name from <see cref="SyntaxHighlighting"/>, or plain text when unknown.</summary>
    public static LanguageServices ForLanguage(string? language)
    {
        var highlighter = SyntaxHighlighting.ForLanguage(language);
        if (highlighter is null)
        {
            return PlainText;
        }

        var (lineComment, indented) = Conventions.GetValueOrDefault(language!, ("//", false));
        return PlainText with
        {
            Highlighter = highlighter,
            Folding = indented ? IndentationFoldingProvider.Instance : BracketFoldingProvider.Instance,
            LineComment = lineComment,
        };
    }

    /// <summary>Languages whose line comment or folding differ from <c>//</c> and brackets.</summary>
    static readonly Dictionary<string, (string? LineComment, bool Indented)> Conventions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["python"] = ("#", true),
            ["py"] = ("#", true),
            ["yaml"] = ("#", true),
            ["yml"] = ("#", true),
            ["toml"] = ("#", false),
            ["shellscript"] = ("#", false),
            ["sh"] = ("#", false),
            ["bash"] = ("#", false),
            ["shell"] = ("#", false),
            ["ini"] = (";", false),
            ["json"] = (null, false),
            ["xml"] = (null, false),
            ["html"] = (null, false),
            ["css"] = (null, false),
            ["markdown"] = (null, false),
            ["md"] = (null, false),
        };
}
