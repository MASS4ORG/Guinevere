using static Guinevere.Tests.CodeEditing.EditorTestText;

namespace Guinevere.Tests.CodeEditing;

/// <summary>The host-facing editing API: line decorations, applying edits, revealing offsets and richer completions.</summary>
public sealed class EditorApiTests
{
    static string Lines(int count) => string.Join("\n", Enumerable.Range(0, count).Select(static i => $"line {i}"));

    /// <summary>A decoration keeps its identity while its line moves with edits, like a breakpoint.</summary>
    [Fact]
    public void DecorationsFollowTheirLines()
    {
        var state = Editor("|" + Lines(5));
        var changes = 0;
        state.Decorations.Changed += () => changes++;
        var added = state.Decorations.Set(3, LineDecorationKinds.Breakpoint);

        state.Type("\n");

        Assert.False(state.Decorations.TryGet(3, out _));
        Assert.True(state.Decorations.TryGet(4, out var moved));
        Assert.Equal(added.Id, moved.Id);
        Assert.Equal(LineDecorationKinds.Breakpoint, moved.Kind);
        Assert.True(changes >= 2);
    }

    /// <summary>Replacing a decoration on a line keeps one per line; removing and clearing by kind work.</summary>
    [Fact]
    public void DecorationsAreOnePerLineAndCanBeClearedByKind()
    {
        var decorations = new LineDecorations();
        decorations.Set(1, LineDecorationKinds.Error);
        decorations.Set(1, LineDecorationKinds.Warning, Color.Red);
        decorations.Set(4, LineDecorationKinds.Error);
        decorations.Set(6, LineDecorationKinds.Execution);

        Assert.Equal(3, decorations.Count);
        Assert.Equal([1, 4, 6], decorations.All.Select(static decoration => decoration.Line));
        Assert.Equal((LineDecorationKinds.Warning, (Color?)Color.Red), (decorations.All[0].Kind, decorations.All[0].Background));
        Assert.Equal(1, decorations.Clear(LineDecorationKinds.Error));
        Assert.True(decorations.Remove(6));
        Assert.False(decorations.Remove(6));
        decorations.Clear();
        Assert.Equal(0, decorations.Count);
        Assert.Throws<ArgumentException>(() => decorations.Set(0, " "));
    }

    /// <summary>Deleting lines moves their decorations onto the first line of the deletion, dropping duplicates.</summary>
    [Fact]
    public void DeletedLinesMergeTheirDecorations()
    {
        var state = Editor(Lines(6));
        state.Decorations.Set(1, LineDecorationKinds.Warning);
        state.Decorations.Set(3, LineDecorationKinds.Error);
        state.Decorations.Set(5, LineDecorationKinds.Breakpoint);
        var start = state.Document.Buffer.LineStart(1);
        state.Document.SetSelections([new TextSelection(start + 2, state.Document.Buffer.LineStart(4) + 2)]);

        state.Execute("deleteLeft");

        Assert.Equal([1, 2], state.Decorations.All.Select(static decoration => decoration.Line));
        Assert.Equal(LineDecorationKinds.Warning, state.Decorations.All[0].Kind);
        Assert.Equal(LineDecorationKinds.Breakpoint, state.Decorations.All[1].Kind);
        Assert.Equal(2, state.Decorations.Count);
    }

    /// <summary>The execution line is one decoration that moves with edits, and replacing the text clears it.</summary>
    [Fact]
    public void TheExecutionLineFollowsEditsAndIsReplaced()
    {
        var state = Editor("|" + Lines(5));
        Assert.Null(state.ExecutionLine);

        state.ExecutionLine = 2;
        state.ExecutionLine = 3;
        state.Type("\n");

        Assert.Equal(4, state.ExecutionLine);
        Assert.Equal(1, state.Decorations.Count);
        state.ExecutionLine = null;
        Assert.Null(state.ExecutionLine);

        state.ExecutionLine = 1;
        state.Breakpoints.Add(2);
        state.Text = "fresh";
        Assert.Null(state.ExecutionLine);
        Assert.Equal(0, state.Decorations.Count);
    }

    /// <summary>Breakpoint toggling is unchanged by decorations, which are a separate set.</summary>
    [Fact]
    public void BreakpointsAndDecorationsAreIndependent()
    {
        var state = Editor(Lines(3));

        state.Decorations.Set(1, LineDecorationKinds.BreakpointDisabled);
        state.Breakpoints.Toggle(1);

        Assert.True(state.Breakpoints.Contains(1));
        Assert.True(state.Decorations.TryGet(1, out _));
        state.Breakpoints.Toggle(1);
        Assert.Equal(1, state.Decorations.Count);
    }

    /// <summary>Several edits are one undo step that restores the text and the selections.</summary>
    [Fact]
    public void ApplyEditsIsOneUndoStep()
    {
        var state = Editor("one two three|");

        var changed = state.ApplyEdits([new TextEdit(8, 5, "3"), new TextEdit(0, 3, "1"), new TextEdit(4, 3, "2")],
            "Rename");

        Assert.True(changed);
        Assert.Equal("1 2 3|", Show(state));
        Assert.Equal("Rename", state.Document.UndoLabel);
        state.Document.Undo();
        Assert.Equal("one two three|", Show(state));
        Assert.False(state.Document.CanUndo);
        Assert.Equal("Rename", state.Document.RedoLabel);
        state.Document.Redo();
        Assert.Equal("1 2 3|", Show(state));
    }

    /// <summary>Selections and carets move through the edits, so they stay on their text.</summary>
    [Fact]
    public void ApplyEditsKeepsSelectionsOnTheirText()
    {
        var state = Editor("a b |c d «ef» g");

        state.ApplyEdits([new TextEdit(0, 1, "alpha"), new TextEdit(4, 1, ""), new TextEdit(6, 0, "X")]);

        Assert.Equal("alpha b | Xd «ef» g", Show(state));
    }

    /// <summary>Overlapping edits are dropped, empty lists change nothing, and edits outside the text throw.</summary>
    [Fact]
    public void ApplyEditsValidatesItsInput()
    {
        var state = Editor("abcdef|");

        Assert.False(state.ApplyEdits([]));
        Assert.False(state.Document.CanUndo);
        Assert.True(state.ApplyEdits([new TextEdit(0, 3, "X"), new TextEdit(2, 2, "Y")]));
        Assert.Equal("Xdef", state.Text);
        Assert.Throws<ArgumentOutOfRangeException>(() => state.ApplyEdits([new TextEdit(9, 1, "z")]));
        Assert.Throws<ArgumentNullException>(() => state.ApplyEdits(null!));
    }

    /// <summary>A host observes every change with its edits through the document event.</summary>
    [Fact]
    public void TheDocumentReportsEachChangeWithItsEdits()
    {
        var state = Editor("abc|");
        var changes = new List<DocumentChange>();
        state.Document.Changed += changes.Add;

        state.ApplyEdits([new TextEdit(1, 1, "XY")]);
        state.Document.Undo();

        Assert.Equal([new TextEdit(1, 1, "XY")], changes[0].Edits);
        Assert.Empty(changes[1].Edits);
    }

    /// <summary>Revealing an offset moves the caret there and asks the control to scroll it into view, centered.</summary>
    [Fact]
    public void RevealOffsetMovesTheCaretAndAsksForCentering()
    {
        var state = Editor("|" + Lines(50));

        state.RevealOffset(state.Document.Buffer.LineStart(30) + 2);

        Assert.Equal(state.Document.Buffer.LineStart(30) + 2, state.Document.Primary.Caret);
        Assert.True(state.RevealCaret);
        Assert.True(state.CenterCaret);
        state.RevealOffset(10_000);
        Assert.Equal(state.Document.Buffer.Length, state.Document.Primary.Caret);
        state.RevealOffset(-4);
        Assert.Equal(0, state.Document.Primary.Caret);
    }

    /// <summary>Going to a line and column clamps both to the text.</summary>
    [Fact]
    public void GoToClampsLineAndColumn()
    {
        var state = Editor("|" + Lines(5));

        state.GoTo(2, 3);
        Assert.Equal(state.Document.Buffer.LineStart(2) + 3, state.Document.Primary.Caret);
        state.GoTo(2, 500);
        Assert.Equal(state.Document.Buffer.LineStart(2) + 6, state.Document.Primary.Caret);
        state.GoTo(500, 0);
        Assert.Equal(state.Document.Buffer.LineStart(4), state.Document.Primary.Caret);
        state.GoTo(-1, -1);
        Assert.Equal(0, state.Document.Primary.Caret);
    }

    static CompletionSession Session(params CompletionItem[] items) => new(new CompletionList(0, items));

    /// <summary>Filter text replaces the label for matching, and sort text orders the list.</summary>
    [Fact]
    public void CompletionItemsFilterAndSortByTheirOwnText()
    {
        var session = Session(new CompletionItem("Zeta") { SortText = "b", FilterText = "zeta_x" },
            new CompletionItem("Alpha") { SortText = "c" }, new CompletionItem("Beta") { SortText = "a" });

        Assert.Equal(["Beta", "Zeta", "Alpha"], session.Items.Select(static item => item.Label));
        Assert.True(session.Filter("zeta_"));
        Assert.Equal(["Zeta"], session.Items.Select(static item => item.Label));
        Assert.False(session.Filter("zzz"));
    }

    static TextEditorState Completing(string marked, CompletionList list)
    {
        var state = Editor(marked, new LanguageServices { Completion = new FakeCompletion(list) });
        state.TriggerCompletion();
        state.Update(0);
        return state;
    }

    /// <summary>An item can replace its own range, and brings extra edits that land in the same undo step.</summary>
    [Fact]
    public void AcceptingAnItemAppliesItsRangeAndAdditionalEdits()
    {
        var item = new CompletionItem("Console", InsertText: "Console.WriteLine")
        {
            ReplaceStart = 4,
            ReplaceLength = 3,
            AdditionalEdits = [new TextEdit(0, 0, "using System;\n")],
        };
        var state = Completing("use Cons|", new CompletionList(4, [item]));

        state.Execute("acceptSuggestion");

        Assert.Equal("using System;\nuse Console.WriteLine|", Show(state));
        state.Document.Undo();
        Assert.Equal("use Cons|", Show(state));
    }

    /// <summary>The default replace range is the typed prefix.</summary>
    [Fact]
    public void AcceptingAPlainItemReplacesThePrefix()
    {
        var state = Completing("foo ba|", new CompletionList(4, [new CompletionItem("bar")]));

        state.Execute("acceptSuggestion");

        Assert.Equal("foo bar|", Show(state));
    }

    /// <summary>Typing a commit character accepts the selected item first.</summary>
    [Fact]
    public void CommitCharactersAcceptTheItem()
    {
        var item = new CompletionItem("count") { CommitCharacters = ['.'] };
        var state = Completing("co|", new CompletionList(0, [item]));

        state.Type(".");

        Assert.Equal("count.|", Show(state));
        Assert.Null(state.Completion);
    }

    /// <summary>The selected item is resolved once, the answer is used and an answer for an older version is not.</summary>
    [Fact]
    public void TheSelectedItemIsResolvedLazily()
    {
        var provider = new FakeCompletion(new CompletionList(0, [new CompletionItem("alpha"),
            new CompletionItem("alpine")]));
        var state = Editor("al|", new LanguageServices { Completion = provider });
        state.TriggerCompletion();
        state.Update(0);

        Assert.Equal("alpha", provider.Resolved.Single().Label);
        provider.Resolves.Complete(0, new CompletionItem("alpha") { Documentation = "the **first**" });
        state.Update(0.1);

        Assert.Equal("the **first**", state.Completion!.SelectedItem!.Documentation);
        state.Execute("nextSuggestion");
        state.Update(0.2);
        Assert.Equal(2, provider.Resolved.Count);
        Assert.Null(state.Completion.SelectedItem!.Documentation);
        state.Type("p");
        provider.Resolves.Complete(1, new CompletionItem("alpine") { Documentation = "late" });
        state.Update(0.3);
        Assert.NotEqual("late", state.Completion?.SelectedItem?.Documentation);
    }

    /// <summary>Providers that do not resolve keep working: the default returns the item unchanged.</summary>
    [Fact]
    public async Task TheDefaultResolveReturnsTheItem()
    {
        ICompletionProvider provider = WordCompletionProvider.Instance;
        var item = new CompletionItem("x");

        Assert.Same(item, await provider.ResolveAsync(item, TestContext.Current.CancellationToken));
    }
}
