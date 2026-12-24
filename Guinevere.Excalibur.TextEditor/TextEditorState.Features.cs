namespace Guinevere;

public sealed partial class TextEditorState
{
    const double SemanticDelay = 0.2;
    const double InlayDelay = 0.2;
    const double RestDelay = 0.3;

    readonly StableRequest<IReadOnlyList<SemanticToken>> _semantic = new();
    readonly StableRequest<IReadOnlyList<InlayHint>> _inlay = new();
    readonly StableRequest<IReadOnlyList<DocumentHighlight>> _highlights = new();
    readonly StableRequest<IReadOnlyList<CodeActionItem>> _codeActions = new();
    IReadOnlyList<CodeActionItem> _codeActionList = [];
    RequestKey _codeActionsKey = new(-1, -1, -1);
    IReadOnlyList<LineGap> _gaps = [];

    /// <summary>
    /// The decorations drawn in the gutter and behind lines, such as a debugger's execution line and breakpoint states.
    /// They follow their lines as the text is edited, like <see cref="Breakpoints"/>, which stays separate.
    /// </summary>
    public LineDecorations Decorations { get; } = new();

    /// <summary>The lines that differ from another version, marked in the gutter; they follow edits.</summary>
    public LineChanges Changes { get; } = new();

    /// <summary>Raised with the zero-based line when the user presses the secondary button on the breakpoint or glyph column.</summary>
    public event Action<int>? GutterMenuRequested;

    /// <summary>The empty rows above lines, at most one gap per line; they follow edits.</summary>
    public IReadOnlyList<LineGap> Gaps
    {
        get => _gaps;
        set => _gaps = [.. value.Where(static gap => gap is { Line: >= 0, Rows: > 0 })
            .OrderBy(static gap => gap.Line).DistinctBy(static gap => gap.Line)];
    }

    /// <summary>
    /// The only lines shown, or empty for the whole text. They follow edits, and moving the caret to a hidden line adds
    /// that line and a few around it. Overlapping and touching excerpts become one.
    /// </summary>
    public IReadOnlyList<LineExcerpt> Excerpts
    {
        get => Folds.Excerpts;
        set => Folds.SetExcerpts(value ?? throw new ArgumentNullException(nameof(value)));
    }

    /// <summary>
    /// Raised when the user presses the mark of a changed run; without a listener the press acts on the gutter column
    /// under it.
    /// </summary>
    public event Action<LineChange>? ChangePressed;

    /// <summary>
    /// The distance from the top of the editor to a line's text as last drawn, for controls placed over the text. The
    /// line count gives the end of the text.
    /// </summary>
    public float LineTop(int line) => View.Rows.Top(line < Document.Buffer.LineCount
        ? Folds.RowOfLine(line) : Folds.RowCount(Document.Buffer.LineCount)) * View.LineHeight - ScrollY;

    /// <summary>The height of a row as last drawn.</summary>
    public float RowHeight => View.LineHeight;

    /// <summary>
    /// Raises <see cref="ChangePressed"/> for the run marked on a line; returns whether it was handled.
    /// </summary>
    internal bool PressChange(int line)
    {
        if (ChangePressed is not { } pressed)
        {
            return false;
        }

        foreach (var change in Changes.All)
        {
            // The wedge of removed lines sits between two rows, so either of them takes the press.
            if (change.Count > 0 ? line >= change.Line && line < change.Line + change.Count
                : line == change.Line || line == change.Line - 1)
            {
                pressed(change);
                return true;
            }
        }

        return false;
    }

    internal void RequestGutterMenu(int line) => GutterMenuRequested?.Invoke(line);

    /// <summary>The line the debugger stopped on, drawn as an execution decoration, or null; it follows edits.</summary>
    public int? ExecutionLine
    {
        get
        {
            foreach (var decoration in Decorations.All)
            {
                if (decoration.Kind == LineDecorationKinds.Execution)
                {
                    return decoration.Line;
                }
            }

            return null;
        }
        set
        {
            Decorations.Clear(LineDecorationKinds.Execution);
            if (value is { } line)
            {
                Decorations.Set(line, LineDecorationKinds.Execution);
            }
        }
    }

    /// <summary>The inlay hints drawn in the text, moved along with edits until the provider reports again.</summary>
    public IReadOnlyList<InlayHint> InlayHints => Hints.All;

    /// <summary>The other occurrences of the symbol at the caret, moved along with edits until the provider reports again.</summary>
    public IReadOnlyList<DocumentHighlight> DocumentHighlights { get; private set; } = [];

    /// <summary>The actions offered for the primary selection, or an empty list while none are known for it.</summary>
    public IReadOnlyList<CodeActionItem> CodeActions => _codeActionsKey == SelectionKey ? _codeActionList : [];

    internal SemanticTokenStore SemanticStore { get; } = new();

    internal InlayHintSet Hints { get; } = new();

    /// <summary>Counts replacements of semantic tokens and hints, so cached line layouts know to refresh.</summary>
    internal int OverlayVersion { get; private set; }

    /// <summary>The first and last line drawn, set by the editor control for inlay hint requests.</summary>
    internal (int FirstLine, int LastLine) VisibleLines { get; set; } = (0, 60);

    RequestKey TextKey => new(Document.Version, 0, 0);

    RequestKey SelectionKey => new(Document.Version, Document.Primary.Anchor, Document.Primary.Caret);

    RequestKey InlayKey
    {
        get
        {
            var page = Math.Max(10, VisibleLines.LastLine - VisibleLines.FirstLine + 1);
            return new RequestKey(Document.Version, VisibleLines.FirstLine / page, page);
        }
    }

    bool IsWaitingForFeatures =>
        _signature.IsPending || _resolve.IsPending || _prepareRename.IsPending || _format.IsPending
        || (Language.SemanticTokens is not null && _semantic.IsWaiting(TextKey))
        || (Language.InlayHints is not null && _inlay.IsWaiting(InlayKey))
        || (Language.Highlights is not null && _highlights.IsWaiting(SelectionKey))
        || (Language.CodeActions is not null && _codeActions.IsWaiting(SelectionKey));

    /// <summary>
    /// Asks the semantic tokens provider again for the current text, for a provider whose answer changes without an
    /// edit, such as a language server that finished loading. The tokens shown stay until the new ones arrive.
    /// </summary>
    public void RefreshSemanticTokens() => _semantic.Cancel();

    /// <summary>Starts the requests whose key has settled and takes the results that answer the current text.</summary>
    void UpdateFeatures()
    {
        TakeFeatureResults();
        if (Language.SemanticTokens is { } semantic && _semantic.Observe(TextKey, _now, SemanticDelay))
        {
            StartSemanticTokens(semantic);
        }

        if (Language.InlayHints is { } inlay && _inlay.Observe(InlayKey, _now, InlayDelay))
        {
            StartInlayHints(inlay);
        }

        if (Language.Highlights is { } highlights && _highlights.Observe(SelectionKey, _now, RestDelay))
        {
            StartHighlights(highlights);
        }

        if (Language.CodeActions is { } actions && _codeActions.Observe(SelectionKey, _now, RestDelay))
        {
            StartCodeActions(actions);
        }

        UpdateSignatureHelp();
        UpdateCodeActionMenu();
        ResolveSelectedCompletion();
    }

    void StartSemanticTokens(ISemanticTokensProvider provider)
    {
        var snapshot = new TextSnapshot(Document.Buffer, Document.Version);
        _semantic.Start(TextKey, token => provider.GetTokensAsync(snapshot, token));
    }

    void StartInlayHints(IInlayHintsProvider provider)
    {
        var snapshot = new TextSnapshot(Document.Buffer, Document.Version);
        var buffer = snapshot.Buffer;
        var page = Math.Max(10, VisibleLines.LastLine - VisibleLines.FirstLine + 1);
        var first = Math.Clamp((VisibleLines.FirstLine / page - 1) * page, 0, buffer.LineCount - 1);
        var last = Math.Clamp((VisibleLines.FirstLine / page + 2) * page - 1, 0, buffer.LineCount - 1);
        var start = buffer.LineStart(first);
        var end = buffer.LineStart(last) + buffer.LineLength(last);
        _inlay.Start(InlayKey, token => provider.GetInlayHintsAsync(snapshot, start, end, token));
    }

    void StartHighlights(IDocumentHighlightProvider provider)
    {
        var snapshot = new TextSnapshot(Document.Buffer, Document.Version);
        var offset = Document.Primary.Caret;
        _highlights.Start(SelectionKey, token => provider.GetHighlightsAsync(snapshot, offset, token));
    }

    void StartCodeActions(ICodeActionProvider provider)
    {
        var snapshot = new TextSnapshot(Document.Buffer, Document.Version);
        var start = Document.Primary.Start;
        var length = Document.Primary.Length;
        var touching = Diagnostics.Where(diagnostic => diagnostic.Start <= start + length
            && diagnostic.Start + diagnostic.Length >= start).ToList();
        _codeActions.Start(SelectionKey, token => provider.GetCodeActionsAsync(snapshot, start, length, touching, token));
    }

    /// <summary>Drops the known actions, which were asked for with diagnostics that changed; an open list stays.</summary>
    void ForgetCodeActions()
    {
        if (IsCodeActionMenuOpen || _openActionsWhenReady)
        {
            return;
        }

        _codeActions.AskAgain();
        _codeActionsKey = new RequestKey(-1, -1, -1);
    }

    void TakeFeatureResults()
    {
        var length = Document.Buffer.Length;
        if (_semantic.TryTake(TextKey, out var tokens))
        {
            SemanticStore.Replace(tokens, length);
            OverlayVersion++;
        }

        if (_inlay.TryTake(InlayKey, out var hints))
        {
            Hints.Replace(hints, length);
            OverlayVersion++;
        }

        if (_highlights.TryTake(SelectionKey, out var highlights))
        {
            DocumentHighlights = [.. highlights.Where(highlight => highlight.Start >= 0 && highlight.Length > 0
                && highlight.Start + highlight.Length <= length)];
        }

        if (_codeActions.TryTake(SelectionKey, out var actions))
        {
            _codeActionList = actions;
            _codeActionsKey = SelectionKey;
            OpenCodeActionMenuWhenReady();
        }

        TakeInteractiveResults();
        TakeFormatResult();
    }

    /// <summary>Moves what the providers reported through an edit, or drops it when the change has no edit list.</summary>
    void ShiftFeatures(DocumentChange change)
    {
        Decorations.Shift(change.FirstLine, change.LineDelta);
        Changes.Shift(change.FirstLine, change.LineDelta);
        if (change.LineDelta != 0 && Gaps.Count > 0)
        {
            Gaps = [.. Gaps.Select(gap => gap with
            {
                Line = LineChanges.MoveBoundary(gap.Line, change.FirstLine, change.LineDelta),
            })];
        }

        if (change.Edits.Count == 0)
        {
            SemanticStore.Clear();
            Hints.Clear();
            DocumentHighlights = [];
            CloseSignatureHelp();
        }
        else
        {
            SemanticStore.Shift(change.Edits);
            Hints.Shift(change.Edits);
            DocumentHighlights = [.. DocumentHighlights.Select(highlight => MapHighlight(highlight, change.Edits))];
            SignatureHelp?.Shift(change.Edits);
        }

        OverlayVersion++;
        CancelRename();
    }

    static DocumentHighlight MapHighlight(DocumentHighlight highlight, IReadOnlyList<TextEdit> edits)
    {
        var start = TextEdit.Map(highlight.Start, edits);
        var end = TextEdit.Map(highlight.Start + highlight.Length, edits);
        return highlight with { Start = start, Length = Math.Max(0, end - start) };
    }

    /// <summary>Cancels every request of these features and forgets their results, as a change of language does.</summary>
    void ResetFeatures()
    {
        _semantic.Cancel();
        _inlay.Cancel();
        _highlights.Cancel();
        _codeActions.Cancel();
        _format.Cancel();
        SemanticStore.Clear();
        Hints.Clear();
        DocumentHighlights = [];
        _codeActionList = [];
        _codeActionsKey = new RequestKey(-1, -1, -1);
        CloseCodeActionMenu();
        CloseSignatureHelp();
        CancelRename();
        OverlayVersion++;
    }
}
