namespace Guinevere.Tests.CodeEditing;

/// <summary>Answers provider calls on demand, remembering each call's arguments and cancellation token.</summary>
sealed class Pending<TResult>
{
    readonly List<(CancellationToken Token, TaskCompletionSource<TResult> Source)> _calls = [];

    internal int Count => _calls.Count;

    internal CancellationToken TokenOf(int call) => _calls[call].Token;

    internal Task<TResult> Next(CancellationToken token)
    {
        var source = new TaskCompletionSource<TResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _calls.Add((token, source));
        return source.Task;
    }

    internal void Complete(int call, TResult result) => _calls[call].Source.SetResult(result);
}

/// <summary>A signature help provider that records its calls.</summary>
sealed class FakeSignatureProvider : ISignatureHelpProvider
{
    internal Pending<SignatureHelp?> Calls { get; } = new();

    internal List<(int Offset, SignatureHelpTrigger Trigger)> Asked { get; } = [];

    public IReadOnlyList<char> TriggerCharacters => ['('];

    public IReadOnlyList<char> RetriggerCharacters => [','];

    public Task<SignatureHelp?> GetSignatureHelpAsync(TextSnapshot snapshot, int offset, SignatureHelpTrigger trigger,
        CancellationToken cancellation)
    {
        Asked.Add((offset, trigger));
        return Calls.Next(cancellation);
    }

    internal static SignatureHelp Help(int signatures = 1, int active = 0) => new(
        [.. Enumerable.Range(0, signatures).Select(static i => new SignatureInfo($"add{i}(int a, int b)",
            "adds **two** numbers", [new ParameterInfo(5, 5, "the first"), new ParameterInfo(12, 5, "the second")]))],
        0, active);
}

/// <summary>A provider of every other feature, recording what it was asked and answering when told.</summary>
sealed class FakeLanguage : ISemanticTokensProvider, IInlayHintsProvider, ICodeActionProvider,
    IDocumentHighlightProvider, IRenameProvider
{
    internal Pending<IReadOnlyList<SemanticToken>> Tokens { get; } = new();

    internal Pending<IReadOnlyList<InlayHint>> Hints { get; } = new();

    internal Pending<IReadOnlyList<CodeActionItem>> Actions { get; } = new();

    internal Pending<IReadOnlyList<DocumentHighlight>> Highlights { get; } = new();

    internal Pending<RenameTarget?> Renames { get; } = new();

    internal List<(int Start, int End)> HintRanges { get; } = [];

    internal List<(int Start, int Length, IReadOnlyList<TextDiagnostic> Diagnostics)> ActionRanges { get; } = [];

    internal LanguageServices Services => new()
    {
        SemanticTokens = this,
        InlayHints = this,
        CodeActions = this,
        Highlights = this,
        Rename = this,
    };

    public Task<IReadOnlyList<SemanticToken>> GetTokensAsync(TextSnapshot snapshot, CancellationToken cancellation) =>
        Tokens.Next(cancellation);

    public Task<IReadOnlyList<InlayHint>> GetInlayHintsAsync(TextSnapshot snapshot, int startOffset, int endOffset,
        CancellationToken cancellation)
    {
        HintRanges.Add((startOffset, endOffset));
        return Hints.Next(cancellation);
    }

    public Task<IReadOnlyList<CodeActionItem>> GetCodeActionsAsync(TextSnapshot snapshot, int start, int length,
        IReadOnlyList<TextDiagnostic> diagnostics, CancellationToken cancellation)
    {
        ActionRanges.Add((start, length, diagnostics));
        return Actions.Next(cancellation);
    }

    public Task<IReadOnlyList<DocumentHighlight>> GetHighlightsAsync(TextSnapshot snapshot, int offset,
        CancellationToken cancellation) => Highlights.Next(cancellation);

    public Task<RenameTarget?> PrepareAsync(TextSnapshot snapshot, int offset, CancellationToken cancellation) =>
        Renames.Next(cancellation);
}

/// <summary>A diagnostics provider that always reports the same problems.</summary>
sealed class FixedDiagnostics(params TextDiagnostic[] diagnostics) : IDiagnosticsProvider
{
    public Task<IReadOnlyList<TextDiagnostic>> GetDiagnosticsAsync(TextSnapshot snapshot,
        CancellationToken cancellation) => Task.FromResult<IReadOnlyList<TextDiagnostic>>(diagnostics);
}

/// <summary>A completion provider with documentation to resolve.</summary>
sealed class FakeCompletion(CompletionList list) : ICompletionProvider
{
    internal Pending<CompletionItem> Resolves { get; } = new();

    internal List<CompletionItem> Resolved { get; } = [];

    public Task<CompletionList?> GetCompletionsAsync(TextSnapshot snapshot, int offset,
        CancellationToken cancellation) => Task.FromResult<CompletionList?>(list);

    public Task<CompletionItem> ResolveAsync(CompletionItem item, CancellationToken cancellation)
    {
        Resolved.Add(item);
        return Resolves.Next(cancellation);
    }
}
