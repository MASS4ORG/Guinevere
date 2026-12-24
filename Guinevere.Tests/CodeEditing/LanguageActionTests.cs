using static Guinevere.Tests.CodeEditing.EditorTestText;

namespace Guinevere.Tests.CodeEditing;

/// <summary>Navigation requests, rename, code actions and document highlights, driven without drawing.</summary>
public sealed class LanguageActionTests
{
    /// <summary>The navigation commands raise one request each at the caret, and the keymap binds them.</summary>
    [Theory]
    [InlineData("goToDefinition", NavigationKind.Definition, KeyboardKey.F12, KeyModifiers.None)]
    [InlineData("goToImplementation", NavigationKind.Implementation, KeyboardKey.F12, KeyModifiers.Control)]
    [InlineData("goToReferences", NavigationKind.References, KeyboardKey.F12, KeyModifiers.Shift)]
    [InlineData("goToTypeDefinition", NavigationKind.TypeDefinition, null, KeyModifiers.None)]
    public void NavigationCommandsRaiseRequests(string command, NavigationKind kind, KeyboardKey? key,
        KeyModifiers modifiers)
    {
        var state = Editor("ab|cd");
        var requests = new List<NavigationRequest>();
        state.NavigationRequested += requests.Add;

        Assert.True(state.Execute(command));

        Assert.Equal(new NavigationRequest(kind, 2), requests.Single());
        if (key is { } bound)
        {
            Assert.Equal(command, state.Keymap.CommandFor(new KeyChord(bound, modifiers)));
        }
    }

    /// <summary>A request from a pointer position carries that offset, and nothing happens without a listener.</summary>
    [Fact]
    public void RequestsCarryTheGivenOffset()
    {
        var state = Editor("abcd|");
        state.RequestNavigation(NavigationKind.Definition);
        var requests = new List<NavigationRequest>();
        state.NavigationRequested += requests.Add;

        state.RequestNavigation(NavigationKind.References, 1);

        Assert.Equal(new NavigationRequest(NavigationKind.References, 1), requests.Single());
    }

    static TextEditorState Rename(FakeLanguage? language = null, string marked = "let na|me = 1")
    {
        var state = Editor(marked, language?.Services ?? new LanguageServices());
        state.RenameRequested += static _ => { };
        return state;
    }

    /// <summary>Without a provider the box opens over the word at the caret.</summary>
    [Fact]
    public void RenameStartsFromTheWordAtTheCaret()
    {
        var state = Rename();

        state.Execute("rename");

        Assert.Equal((4, 4, "name"), (state.Rename!.Start, state.Rename.Length, state.Rename.Placeholder));
    }

    /// <summary>With neither a provider nor a listener the command has nothing to do.</summary>
    [Fact]
    public void RenameNeedsAProviderOrAListener()
    {
        var state = Editor("let na|me = 1", new LanguageServices());

        state.Execute("rename");

        Assert.Null(state.Rename);
    }

    /// <summary>A read-only editor does not rename.</summary>
    [Fact]
    public void ReadOnlyEditorsDoNotRename()
    {
        var state = Rename();
        state.Settings = state.Settings with { ReadOnly = true };

        state.Execute("rename");

        Assert.Null(state.Rename);
    }

    /// <summary>The provider decides the bounds, and null means nothing can be renamed there.</summary>
    [Fact]
    public void TheProviderDecidesWhatIsRenameable()
    {
        var language = new FakeLanguage();
        var state = Rename(language);

        state.Execute("rename");
        language.Renames.Complete(0, new RenameTarget(4, 4, "name"));
        state.Update(1);
        Assert.Equal(4, state.Rename!.Start);

        state.CancelRename();
        state.Execute("rename");
        language.Renames.Complete(1, null);
        state.Update(2);

        Assert.Null(state.Rename);
    }

    /// <summary>An answer for a caret that has moved on is dropped.</summary>
    [Fact]
    public void ALateRenameAnswerIsDropped()
    {
        var language = new FakeLanguage();
        var state = Rename(language);
        state.Execute("rename");

        state.Execute("cursorLeft");
        language.Renames.Complete(0, new RenameTarget(4, 4, "name"));
        state.Update(1);

        Assert.Null(state.Rename);
    }

    /// <summary>Confirming raises the request once; an unchanged or empty name raises none.</summary>
    [Fact]
    public void ConfirmingRaisesTheRequestUnlessNothingChanged()
    {
        var state = Editor("let na|me = 1", new LanguageServices());
        var requests = new List<RenameRequest>();
        state.RenameRequested += requests.Add;

        state.Execute("rename");
        state.CommitRename("label");
        state.Execute("rename");
        state.CommitRename("name");
        state.Execute("rename");
        state.CommitRename("");
        state.CommitRename("ignored");

        Assert.Equal(new RenameRequest(4, "label"), requests.Single());
        Assert.Null(state.Rename);
    }

    /// <summary>Editing the document or cancelling closes the box without a request.</summary>
    [Fact]
    public void EditsAndCancelCloseTheBox()
    {
        var state = Rename();
        state.Execute("rename");
        state.Type("x");
        Assert.Null(state.Rename);

        state.Execute("rename");
        state.CancelRename();
        Assert.Null(state.Rename);
    }

    static TextEditorState Actions(FakeLanguage language, string marked = "x|") => Editor(marked, language.Services);

    /// <summary>The provider is asked once the caret rests, with the diagnostics touching the caret range.</summary>
    [Fact]
    public void CodeActionsAreRequestedAfterTheCaretRests()
    {
        var language = new FakeLanguage();
        var services = language.Services with
        {
            Diagnostics = new FixedDiagnostics(new TextDiagnostic(1, 2, DiagnosticSeverity.Warning, "w")),
        };
        var state = Editor("abc|", services);

        state.Update(0);
        state.Update(0.1);
        Assert.Equal(0, language.Actions.Count);
        state.Update(0.35);

        Assert.Equal(1, language.Actions.Count);
        var (start, length, diagnostics) = language.ActionRanges.Single();
        Assert.Equal((3, 0), (start, length));
        Assert.Single(diagnostics);
        Assert.Empty(state.CodeActions);
        language.Actions.Complete(0, [new CodeActionItem("Fix")]);
        state.Update(0.4);
        Assert.Equal("Fix", state.CodeActions.Single().Title);
    }

    sealed class LateDiagnostics : IDiagnosticsProvider
    {
        internal IReadOnlyList<TextDiagnostic> Found { get; set; } = [];

        public Task<IReadOnlyList<TextDiagnostic>> GetDiagnosticsAsync(TextSnapshot snapshot,
            CancellationToken cancellation) => Task.FromResult(Found);
    }

    /// <summary>Actions known from before a diagnostic arrived lack its fixes, so they are asked for again.</summary>
    [Fact]
    public void ANewDiagnosticAsksForTheActionsAgain()
    {
        var language = new FakeLanguage();
        var late = new LateDiagnostics();
        var state = Editor("abc|", language.Services with { Diagnostics = late });
        state.Update(0);
        state.Update(0.4);
        language.Actions.Complete(0, [new CodeActionItem("Refactor")]);
        state.Update(0.5);
        Assert.Single(state.CodeActions);

        late.Found = [new TextDiagnostic(1, 2, DiagnosticSeverity.Warning, "w")];
        state.RefreshDiagnostics();
        for (var now = 1.0; now < 3; now += 0.2)
        {
            state.Update(now);
        }

        Assert.Equal(2, language.Actions.Count);
        Assert.Single(language.ActionRanges[1].Diagnostics);
    }

    /// <summary>Moving the caret hides the actions of the old position and cancels nothing it must keep.</summary>
    [Fact]
    public void MovingTheCaretHidesTheActionsOfTheOldPosition()
    {
        var language = new FakeLanguage();
        var state = Actions(language, "abc|");
        state.Update(0);
        state.Update(0.4);
        language.Actions.Complete(0, [new CodeActionItem("Fix")]);
        state.Update(0.5);
        Assert.NotEmpty(state.CodeActions);

        state.Execute("cursorLeft");

        Assert.Empty(state.CodeActions);
        state.Update(0.6);
        state.Update(1.0);
        Assert.Equal(2, language.Actions.Count);
    }

    /// <summary>An answer for a caret that moved on is not published.</summary>
    [Fact]
    public void AStaleCodeActionAnswerIsDropped()
    {
        var language = new FakeLanguage();
        var state = Actions(language, "abc|");
        state.Update(0);
        state.Update(0.4);

        state.Execute("cursorLeft");
        language.Actions.Complete(0, [new CodeActionItem("Fix")]);
        state.Update(0.5);

        Assert.Empty(state.CodeActions);
    }

    /// <summary>The command asks at once when nothing is known yet, and opens the list when the answer arrives.</summary>
    [Fact]
    public void TheCommandOpensTheListWhenTheAnswerArrives()
    {
        var language = new FakeLanguage();
        var state = Actions(language);

        state.Execute("codeActions");
        Assert.Equal(1, language.Actions.Count);
        Assert.False(state.IsCodeActionMenuOpen);
        language.Actions.Complete(0, [new CodeActionItem("Other"), new CodeActionItem("Best", "quickfix", true)]);
        state.Update(0);

        Assert.True(state.IsCodeActionMenuOpen);
        Assert.Equal(1, state.CodeActionSelected);
    }

    /// <summary>Choosing an action raises the event once and closes the list; the keys move and accept.</summary>
    [Fact]
    public void ChoosingAnActionRaisesTheEvent()
    {
        var language = new FakeLanguage();
        var state = Actions(language);
        var chosen = new List<CodeActionItem>();
        state.CodeActionChosen += chosen.Add;
        state.Execute("codeActions");
        language.Actions.Complete(0, [new CodeActionItem("A", Tag: 1), new CodeActionItem("B", Tag: 2)]);
        state.Update(0);

        state.Execute("nextCodeAction");
        state.Execute("acceptCodeAction");

        Assert.Equal(2, chosen.Single().Tag);
        Assert.False(state.IsCodeActionMenuOpen);
    }

    /// <summary>The command is repeatable and cancel closes the list before anything else.</summary>
    [Fact]
    public void CancelClosesTheList()
    {
        var language = new FakeLanguage();
        var state = Actions(language);
        state.Execute("codeActions");
        language.Actions.Complete(0, [new CodeActionItem("A")]);
        state.Update(0);
        Assert.True(state.IsCodeActionMenuOpen);

        state.Execute("cancel");

        Assert.False(state.IsCodeActionMenuOpen);
        state.Execute("codeActions");
        Assert.True(state.IsCodeActionMenuOpen);
        state.Execute("previousCodeAction");
        Assert.Equal(0, state.CodeActionSelected);
    }

    /// <summary>Moving the caret closes the open list.</summary>
    [Fact]
    public void MovingTheCaretClosesTheList()
    {
        var language = new FakeLanguage();
        var state = Actions(language, "ab|");
        state.Execute("codeActions");
        language.Actions.Complete(0, [new CodeActionItem("A")]);
        state.Update(0);

        state.Execute("cursorLeft");
        state.Update(0.1);

        Assert.False(state.IsCodeActionMenuOpen);
    }

    /// <summary>An empty answer opens nothing, and no provider means the command is inert.</summary>
    [Fact]
    public void NoActionsOpenNothing()
    {
        var language = new FakeLanguage();
        var state = Actions(language);
        state.Execute("codeActions");
        language.Actions.Complete(0, []);
        state.Update(0);
        Assert.False(state.IsCodeActionMenuOpen);

        state.Execute("codeActions");
        Assert.Equal(1, language.Actions.Count);
        Assert.False(state.IsCodeActionMenuOpen);

        var plain = Editor("x|", new LanguageServices());
        plain.Execute("codeActions");
        Assert.False(plain.IsCodeActionMenuOpen);
    }

    /// <summary>Highlights follow the caret's rest, shift with edits and drop invalid ranges.</summary>
    [Fact]
    public void HighlightsAppearAfterTheCaretRestsAndFollowEdits()
    {
        var language = new FakeLanguage();
        var state = Editor("aa bb aa|", language.Services);
        state.Update(0);
        state.Update(0.4);

        language.Highlights.Complete(0, [new DocumentHighlight(0, 2, DocumentHighlightKind.Write),
            new DocumentHighlight(6, 2), new DocumentHighlight(50, 2)]);
        state.Update(0.5);
        Assert.Equal(2, state.DocumentHighlights.Count);

        state.ApplyEdits([new TextEdit(0, 0, "xx")]);

        Assert.Equal([2, 8], state.DocumentHighlights.Select(static highlight => highlight.Start));
        state.Document.Undo();
        Assert.Empty(state.DocumentHighlights);
    }

    /// <summary>Changing the language clears and cancels everything the new features published.</summary>
    [Fact]
    public void ChangingTheLanguageClearsTheFeatureResults()
    {
        var language = new FakeLanguage();
        var state = Editor("aa|", language.Services);
        state.Update(0);
        state.Update(0.4);
        language.Highlights.Complete(0, [new DocumentHighlight(0, 2)]);
        language.Actions.Complete(0, [new CodeActionItem("A")]);
        state.Update(0.5);
        Assert.NotEmpty(state.DocumentHighlights);

        state.Language = new LanguageServices();

        Assert.Empty(state.DocumentHighlights);
        Assert.Empty(state.CodeActions);
        Assert.False(state.IsWaitingForProviders);
    }
}
