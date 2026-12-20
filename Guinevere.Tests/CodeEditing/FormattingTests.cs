using static Guinevere.Tests.CodeEditing.EditorTestText;

namespace Guinevere.Tests.CodeEditing;

/// <summary>The formatting commands, driven without drawing: what is asked, when the answer applies and its undo
/// step.</summary>
public sealed class FormattingTests
{
    sealed class FakeFormatter : IFormattingProvider
    {
        internal Pending<IReadOnlyList<TextEdit>> Calls { get; } = new();

        internal List<(int Start, int Length, FormattingOptions Options)> Asked { get; } = [];

        internal LanguageServices Services => new() { Formatting = this };

        public Task<IReadOnlyList<TextEdit>> FormatAsync(TextSnapshot snapshot, int start, int length,
            FormattingOptions options, CancellationToken cancellation)
        {
            Asked.Add((start, length, options));
            return Calls.Next(cancellation);
        }
    }

    static (TextEditorState State, FakeFormatter Formatter) Formatted(
        string marked, TextEditorSettings? settings = null)
    {
        var formatter = new FakeFormatter();
        return (Editor(marked, formatter.Services, settings), formatter);
    }

    /// <summary>The default keymap binds Shift+Alt+F to the document command.</summary>
    [Fact]
    public void ShiftAltFFormatsTheDocument() =>
        Assert.Equal("formatDocument",
            EditorKeymap.CreateDefault()
                .CommandFor(new KeyChord(KeyboardKey.F, KeyModifiers.Shift | KeyModifiers.Alt)));

    /// <summary>The whole text is asked for, with the indentation settings of the editor.</summary>
    [Fact]
    public void FormatDocumentAsksForTheWholeTextWithTheEditorsOptions()
    {
        var (state, formatter) = Formatted("a  b|", new TextEditorSettings { TabSize = 2, InsertSpaces = false });

        Assert.True(state.Execute("formatDocument"));

        Assert.Equal((0, 4, new FormattingOptions(2, false)), formatter.Asked.Single());
    }

    /// <summary>A selection is asked for as it is; without one the caret's line is.</summary>
    [Fact]
    public void FormatSelectionAsksForTheSelectionOrTheCaretLine()
    {
        var (state, formatter) = Formatted("one\ntw«o\nthr»ee");
        state.Execute("formatSelection");
        state.Document.SetSelections([TextSelection.At(5)]);
        state.Execute("formatSelection");

        Assert.Equal([(6, 5), (4, 3)], formatter.Asked.Select(static call => (call.Start, call.Length)));
    }

    /// <summary>The edits of the answer become one undo step that one undo reverts.</summary>
    [Fact]
    public void TheAnswerIsAppliedAsOneUndoStep()
    {
        var (state, formatter) = Formatted("a  b  c|");
        state.Execute("formatDocument");

        formatter.Calls.Complete(0, [new TextEdit(1, 2, " "), new TextEdit(4, 2, " ")]);
        state.Update(0);

        Assert.Equal("a b c|", Show(state));
        Assert.Equal("Format Document", state.Document.UndoLabel);
        Assert.True(state.Document.Undo());
        Assert.Equal("a  b  c", state.Text);
    }

    /// <summary>A selection format labels its step by what it formatted.</summary>
    [Fact]
    public void ASelectionStepIsLabelled()
    {
        var (state, formatter) = Formatted("«a  b»");
        state.Execute("formatSelection");

        formatter.Calls.Complete(0, [new TextEdit(1, 2, " ")]);
        state.Update(0);

        Assert.Equal("Format Selection", state.Document.UndoLabel);
    }

    /// <summary>An answer for a text that was edited meanwhile is dropped instead of corrupting the new text.</summary>
    [Fact]
    public void AStaleAnswerIsDropped()
    {
        var (state, formatter) = Formatted("a  b|");
        state.Execute("formatDocument");

        state.Type("!");
        formatter.Calls.Complete(0, [new TextEdit(1, 2, " ")]);
        state.Update(0);

        Assert.Equal("a  b!", state.Text);
    }

    /// <summary>Asking again cancels the request that is still running.</summary>
    [Fact]
    public void AskingAgainCancelsThePreviousRequest()
    {
        var (state, formatter) = Formatted("a|");
        state.Execute("formatDocument");

        state.Execute("formatDocument");

        Assert.True(formatter.Calls.TokenOf(0).IsCancellationRequested);
        Assert.False(formatter.Calls.TokenOf(1).IsCancellationRequested);
        Assert.True(state.IsWaitingForProviders);
    }

    /// <summary>Edits outside the text are skipped and the valid ones still apply.</summary>
    [Fact]
    public void EditsOutsideTheTextAreSkipped()
    {
        var (state, formatter) = Formatted("a  b|");
        state.Execute("formatDocument");

        formatter.Calls.Complete(0, [new TextEdit(1, 2, " "), new TextEdit(40, 2, "x"), new TextEdit(-1, 1, "y")]);
        state.Update(0);

        Assert.Equal("a b", state.Text);
    }

    /// <summary>An empty answer changes nothing and leaves no undo step.</summary>
    [Fact]
    public void AnEmptyAnswerChangesNothing()
    {
        var (state, formatter) = Formatted("a|");
        state.Execute("formatDocument");

        formatter.Calls.Complete(0, []);
        state.Update(0);

        Assert.Equal("a", state.Text);
        Assert.Null(state.Document.UndoLabel);
    }

    /// <summary>A read-only editor and a language without a formatter ask for nothing.</summary>
    [Fact]
    public void ReadOnlyEditorsAndPlainLanguagesAskForNothing()
    {
        var (state, formatter) = Formatted("a|", new TextEditorSettings { ReadOnly = true });
        state.Execute("formatDocument");
        state.Execute("formatSelection");
        var plain = Editor("a|", new LanguageServices());

        Assert.True(plain.Execute("formatDocument"));

        Assert.Empty(formatter.Asked);
        Assert.False(plain.IsWaitingForProviders);
    }

    /// <summary>Changing the language cancels a running request.</summary>
    [Fact]
    public void ChangingTheLanguageCancelsTheRequest()
    {
        var (state, formatter) = Formatted("a|");
        state.Execute("formatDocument");

        state.Language = new LanguageServices();

        Assert.True(formatter.Calls.TokenOf(0).IsCancellationRequested);
        Assert.False(state.IsWaitingForProviders);
    }
}
