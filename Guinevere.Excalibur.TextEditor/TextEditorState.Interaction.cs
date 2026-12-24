namespace Guinevere;

public sealed partial class TextEditorState
{
    /// <summary>How far back and forward the caret's call is looked for, so a huge unbalanced file stays fast.</summary>
    const int CallScanLimit = 10_000;

    readonly ProviderRequest<SignatureHelp?> _signature = new();
    readonly ProviderRequest<RenameTarget?> _prepareRename = new();
    readonly ProviderRequest<CompletionItem> _resolve = new();
    CompletionItem? _resolveItem;
    RequestKey _menuKey = new(-1, -1, -1);
    bool _openActionsWhenReady;
    int _renames;

    /// <summary>The open signature help, or null.</summary>
    public SignatureHelpSession? SignatureHelp { get; private set; }

    /// <summary>The open rename box, or null.</summary>
    public RenameSession? Rename { get; private set; }

    /// <summary>Whether the list of code actions is open.</summary>
    public bool IsCodeActionMenuOpen { get; private set; }

    /// <summary>Index of the highlighted code action while the list is open.</summary>
    public int CodeActionSelected { get; internal set; }

    /// <summary>
    /// Raised when the user asks to go somewhere from a position, by key or Ctrl+click. The host finds the target
    /// and moves the editor with <see cref="RevealOffset"/> or opens another document.
    /// </summary>
    public event Action<NavigationRequest>? NavigationRequested;

    /// <summary>Raised when the user confirms a new name in the rename box. The host renames and applies the edits.</summary>
    public event Action<RenameRequest>? RenameRequested;

    /// <summary>Raised when the user chooses an action from the list. The host applies it, for example with <see cref="ApplyEdits"/>.</summary>
    public event Action<CodeActionItem>? CodeActionChosen;

    /// <summary>Raised when the list of code actions was asked for and the provider has none for the selection.</summary>
    public event Action? NoCodeActions;

    /// <summary>Whether a host listens for navigation, so Ctrl+click and Ctrl+hover act as links.</summary>
    internal bool HandlesNavigation => NavigationRequested is not null;

    /// <summary>Raises <see cref="NavigationRequested"/> for the primary caret, or for <paramref name="offset"/> when given.</summary>
    public void RequestNavigation(NavigationKind kind, int? offset = null) =>
        NavigationRequested?.Invoke(new NavigationRequest(kind, offset ?? Document.Primary.Caret));

    /// <summary>Applies edits made against the current text as one undo step, keeping every selection on its text.</summary>
    /// <param name="edits">Replacements in current offsets, in any order; overlapping ones are dropped.</param>
    /// <param name="label">What the step is called, reported by <see cref="TextDocument.UndoLabel"/>, or null.</param>
    /// <returns>Whether the text changed.</returns>
    public bool ApplyEdits(IReadOnlyList<TextEdit> edits, string? label = null) => Document.ApplyEdits(edits, label);

    /// <summary>Puts the caret at an offset and scrolls it into view, to the middle of the view when it was off screen.</summary>
    public void RevealOffset(int offset)
    {
        Document.SetSelections([TextSelection.At(Math.Clamp(offset, 0, Document.Buffer.Length))]);
        Document.BreakUndoGroup();
        RevealCaret = true;
        CenterCaret = true;
    }

    /// <summary>Like <see cref="RevealOffset"/> for a zero-based line and column, clamped to the text.</summary>
    public void GoTo(int line, int column)
    {
        var buffer = Document.Buffer;
        var clamped = Math.Clamp(line, 0, buffer.LineCount - 1);
        RevealOffset(buffer.LineStart(clamped) + Math.Clamp(column, 0, buffer.LineLength(clamped)));
    }

    /// <summary>Set with <see cref="RevealCaret"/> to center the caret when it is outside the view.</summary>
    internal bool CenterCaret { get; set; }

    /// <summary>Asks the signature help provider about the primary caret; the result appears in <see cref="SignatureHelp"/>.</summary>
    public void TriggerSignatureHelp(SignatureHelpTrigger trigger = SignatureHelpTrigger.Invoked)
    {
        if (Language.SignatureHelp is not { } provider)
        {
            return;
        }

        var snapshot = new TextSnapshot(Document.Buffer, Document.Version);
        var offset = Document.Primary.Caret;
        if (SignatureHelp is { } open)
        {
            open.AskedAt = (snapshot.Version, offset);
        }

        _signature.Start(token => provider.GetSignatureHelpAsync(snapshot, offset, trigger, token), snapshot.Version,
            offset);
    }

    /// <summary>Closes the signature help and drops any pending request.</summary>
    public void CloseSignatureHelp()
    {
        SignatureHelp = null;
        _signature.Cancel();
    }

    /// <summary>Opens or refreshes the signature help when a typed character is one the provider listens for.</summary>
    internal void NotifyTyped(string text)
    {
        if (Language.SignatureHelp is not { } provider || text.Length != 1)
        {
            return;
        }

        if (provider.TriggerCharacters.Contains(text[0]))
        {
            TriggerSignatureHelp(SignatureHelp is null ? SignatureHelpTrigger.TriggerCharacter
                : SignatureHelpTrigger.Retrigger);
        }
        else if (SignatureHelp is not null && provider.RetriggerCharacters.Contains(text[0]))
        {
            TriggerSignatureHelp(SignatureHelpTrigger.Retrigger);
        }
    }

    void ApplySignatureHelp(SignatureHelp? help)
    {
        if (help is not { Signatures.Count: > 0 })
        {
            CloseSignatureHelp();
            return;
        }

        var session = SignatureHelp;
        if (session is null)
        {
            session = new SignatureHelpSession(help, FindCallStart(Document.Primary.Caret));
            SignatureHelp = session;
        }
        else
        {
            session.Update(help);
        }

        session.AskedAt = (Document.Version, Document.Primary.Caret);
    }

    /// <summary>Closes the help when the caret left its call, and asks again when the caret or text changed inside it.</summary>
    void UpdateSignatureHelp()
    {
        if (SignatureHelp is not { } session || session.AskedAt == (Document.Version, Document.Primary.Caret))
        {
            return;
        }

        if (IsInsideCall(session))
        {
            TriggerSignatureHelp(SignatureHelpTrigger.Retrigger);
        }
        else
        {
            CloseSignatureHelp();
        }
    }

    bool IsInsideCall(SignatureHelpSession session)
    {
        var caret = Document.Primary.Caret;
        if (Document.Selections.Count != 1 || !Document.Primary.IsEmpty || session.CallStart < 0
            || caret <= session.CallStart)
        {
            return false;
        }

        var text = Document.Buffer.GetText(session.CallStart + 1, Math.Min(caret - session.CallStart - 1, CallScanLimit));
        var depth = 0;
        foreach (var c in text)
        {
            if (Language.Brackets.Any(pair => pair.Open == c))
            {
                depth++;
            }
            else if (Language.Brackets.Any(pair => pair.Close == c) && depth-- == 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The offset of the bracket that opens the call around a caret, or -1.</summary>
    int FindCallStart(int caret)
    {
        var start = Math.Max(0, caret - CallScanLimit);
        var text = Document.Buffer.GetText(start, caret - start);
        var depth = 0;
        for (var i = text.Length - 1; i >= 0; i--)
        {
            if (Language.Brackets.Any(pair => pair.Close == text[i]))
            {
                depth++;
            }
            else if (Language.Brackets.Any(pair => pair.Open == text[i]) && depth-- == 0)
            {
                return start + i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Opens the rename box over the name at the primary caret: the provider's, or the word there when the language
    /// has none. Does nothing in a read-only editor or when nobody listens for <see cref="RenameRequested"/>.
    /// </summary>
    public void BeginRename()
    {
        if (Settings.ReadOnly)
        {
            return;
        }

        var offset = Document.Primary.Caret;
        if (Language.Rename is { } provider)
        {
            var snapshot = new TextSnapshot(Document.Buffer, Document.Version);
            _prepareRename.Start(token => provider.PrepareAsync(snapshot, offset, token), snapshot.Version, offset);
        }
        else if (RenameRequested is not null)
        {
            var (start, end) = TextNavigation.WordAt(Document.Buffer, offset);
            OpenRename(new RenameTarget(start, end - start, Document.Buffer.GetText(start, end - start)));
        }
    }

    void OpenRename(RenameTarget target)
    {
        if (target.Length > 0 && target.Start >= 0 && target.Start + target.Length <= Document.Buffer.Length)
        {
            Rename = new RenameSession(target.Start, target.Length, target.Placeholder) { Id = ++_renames };
        }
    }

    /// <summary>Closes the rename box without raising a request.</summary>
    public void CancelRename()
    {
        Rename = null;
        _prepareRename.Cancel();
    }

    /// <summary>Closes the rename box and raises <see cref="RenameRequested"/> unless the name is empty or unchanged.</summary>
    public void CommitRename(string newName)
    {
        ArgumentNullException.ThrowIfNull(newName);
        if (Rename is not { } session)
        {
            return;
        }

        CancelRename();
        if (newName.Length > 0 && !string.Equals(newName, session.Placeholder, StringComparison.Ordinal))
        {
            RenameRequested?.Invoke(new RenameRequest(session.Start, newName));
        }
    }

    /// <summary>
    /// Opens the list of code actions for the primary selection, asking the provider first when it has not answered
    /// for it yet. Raises <see cref="NoCodeActions"/> when there are none.
    /// </summary>
    public void OpenCodeActionMenu()
    {
        if (Language.CodeActions is not { } provider)
        {
            return;
        }

        if (CodeActions.Count > 0)
        {
            ShowCodeActionMenu();
        }
        else if (_codeActions.HasRequested(SelectionKey))
        {
            _openActionsWhenReady = _codeActions.IsPending;
            if (!_openActionsWhenReady)
            {
                NoCodeActions?.Invoke();
            }
        }
        else
        {
            _openActionsWhenReady = true;
            StartCodeActions(provider);
        }
    }

    void OpenCodeActionMenuWhenReady()
    {
        if (_openActionsWhenReady)
        {
            _openActionsWhenReady = false;
            if (CodeActions.Count > 0)
            {
                ShowCodeActionMenu();
            }
            else
            {
                NoCodeActions?.Invoke();
            }
        }
    }

    void ShowCodeActionMenu()
    {
        IsCodeActionMenuOpen = true;
        _menuKey = SelectionKey;
        var preferred = CodeActions.ToList().FindIndex(static action => action.IsPreferred);
        CodeActionSelected = Math.Max(0, preferred);
    }

    /// <summary>Closes the list of code actions.</summary>
    public void CloseCodeActionMenu()
    {
        IsCodeActionMenuOpen = false;
        _openActionsWhenReady = false;
    }

    /// <summary>Moves the highlight in the list of code actions, wrapping around.</summary>
    internal void MoveCodeAction(int delta)
    {
        var count = CodeActions.Count;
        if (count > 0)
        {
            CodeActionSelected = ((CodeActionSelected + delta) % count + count) % count;
        }
    }

    /// <summary>Closes the list and raises <see cref="CodeActionChosen"/> for the action at an index.</summary>
    public void ChooseCodeAction(int index)
    {
        var actions = CodeActions;
        CloseCodeActionMenu();
        if (index >= 0 && index < actions.Count)
        {
            CodeActionChosen?.Invoke(actions[index]);
        }
    }

    void UpdateCodeActionMenu()
    {
        if (IsCodeActionMenuOpen && _menuKey != SelectionKey)
        {
            CloseCodeActionMenu();
        }
    }

    void ResolveSelectedCompletion()
    {
        if (Completion is not { } session || Language.Completion is not { } provider
            || session.RawSelectedItem is not { } item || ReferenceEquals(item, _resolveItem))
        {
            return;
        }

        _resolveItem = item;
        _resolve.Start(token => provider.ResolveAsync(item, token), Document.Version);
    }

    void TakeInteractiveResults()
    {
        if (TryTakeCurrent(_signature, out var help) && _signature.Key == Document.Primary.Caret)
        {
            ApplySignatureHelp(help);
        }

        if (TryTakeCurrent(_prepareRename, out var target) && _prepareRename.Key == Document.Primary.Caret
            && target is { } name)
        {
            OpenRename(name);
        }

        if (_resolve.TryTake(out var resolved))
        {
            if (_resolve.Version == Document.Version && Completion is { } open && _resolveItem is { } requested
                && ReferenceEquals(open.RawSelectedItem, requested))
            {
                open.SetResolved(requested, resolved);
            }
            else
            {
                _resolveItem = null;
            }
        }
    }
}
