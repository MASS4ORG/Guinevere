namespace Guinevere;

/// <summary>Why signature help is being requested.</summary>
public enum SignatureHelpTrigger
{
    /// <summary>The user asked for it, for example with the signature help command.</summary>
    Invoked,

    /// <summary>A character the provider listed in <see cref="ISignatureHelpProvider.TriggerCharacters"/> was typed.</summary>
    TriggerCharacter,

    /// <summary>The help is already open and the caret moved or a retrigger character was typed.</summary>
    Retrigger,
}

/// <summary>One parameter of a signature, as a range of the signature label.</summary>
/// <param name="LabelStart">Index in the signature label where the parameter starts.</param>
/// <param name="LabelLength">Length of the parameter in the signature label.</param>
/// <param name="Documentation">What the parameter means, as Markdown, or null.</param>
public sealed record ParameterInfo(int LabelStart, int LabelLength, string? Documentation = null);

/// <summary>One callable shape, such as an overload.</summary>
/// <param name="Label">The whole signature as text, such as <c>Add(int a, int b)</c>.</param>
/// <param name="Documentation">What the callable does, as Markdown, or null.</param>
/// <param name="Parameters">The parameters, as ranges of <paramref name="Label"/>.</param>
public sealed record SignatureInfo(string Label, string? Documentation, IReadOnlyList<ParameterInfo> Parameters);

/// <summary>The signatures of the call around the caret.</summary>
/// <param name="Signatures">The candidate signatures.</param>
/// <param name="ActiveSignature">Index of the signature shown first.</param>
/// <param name="ActiveParameter">Index of the parameter the caret is on.</param>
public sealed record SignatureHelp(IReadOnlyList<SignatureInfo> Signatures, int ActiveSignature = 0,
    int ActiveParameter = 0);

/// <summary>Describes the call being written around the caret.</summary>
public interface ISignatureHelpProvider
{
    /// <summary>Characters that open the help when typed, such as an opening parenthesis.</summary>
    IReadOnlyList<char> TriggerCharacters { get; }

    /// <summary>Characters that refresh the open help when typed, such as a comma.</summary>
    IReadOnlyList<char> RetriggerCharacters => [];

    /// <summary>The signatures at an offset, or null; cancelled when the caret or text moves on.</summary>
    Task<SignatureHelp?> GetSignatureHelpAsync(TextSnapshot snapshot, int offset, SignatureHelpTrigger trigger,
        CancellationToken cancellation);
}

/// <summary>What a navigation request wants to reach.</summary>
public enum NavigationKind
{
    /// <summary>Where the symbol is defined.</summary>
    Definition,

    /// <summary>Where the type of the symbol is defined.</summary>
    TypeDefinition,

    /// <summary>The implementations of the symbol.</summary>
    Implementation,

    /// <summary>Every use of the symbol.</summary>
    References,
}

/// <summary>A request for the host to navigate from a position of the text.</summary>
/// <param name="Kind">What to reach.</param>
/// <param name="Offset">The offset the request starts from, the caret or the clicked position.</param>
public readonly record struct NavigationRequest(NavigationKind Kind, int Offset);

/// <summary>An action offered for a range, such as a quick fix or a refactoring.</summary>
/// <param name="Title">The text shown in the list.</param>
/// <param name="Kind">A host-defined category such as <c>quickfix</c>, or null.</param>
/// <param name="IsPreferred">Whether it is the best choice for the range.</param>
/// <param name="Tag">Anything the host needs to apply the action when it is chosen.</param>
public sealed record CodeActionItem(string Title, string? Kind = null, bool IsPreferred = false, object? Tag = null);

/// <summary>Offers actions for a range of a snapshot.</summary>
public interface ICodeActionProvider
{
    /// <summary>The actions for a range with the diagnostics touching it; cancelled when the caret or text moves on.</summary>
    Task<IReadOnlyList<CodeActionItem>> GetCodeActionsAsync(TextSnapshot snapshot, int start, int length,
        IReadOnlyList<TextDiagnostic> diagnostics, CancellationToken cancellation);
}

/// <summary>The text a rename replaces and the name it starts from.</summary>
/// <param name="Start">First offset of the name.</param>
/// <param name="Length">Length of the name.</param>
/// <param name="Placeholder">The text the rename box starts with.</param>
public readonly record struct RenameTarget(int Start, int Length, string Placeholder);

/// <summary>A new name the user confirmed for the symbol at an offset.</summary>
/// <param name="Offset">An offset inside the renamed name.</param>
/// <param name="NewName">The name typed into the rename box.</param>
public readonly record struct RenameRequest(int Offset, string NewName);

/// <summary>Decides what can be renamed at a position.</summary>
public interface IRenameProvider
{
    /// <summary>The name at an offset, or null when nothing there can be renamed; cancelled when the caret moves on.</summary>
    Task<RenameTarget?> PrepareAsync(TextSnapshot snapshot, int offset, CancellationToken cancellation);
}
