using static Guinevere.Tests.CodeEditing.EditorTestText;

namespace Guinevere.Tests.CodeEditing;

/// <summary>Semantic tokens and inlay hints: their requests, shifting with edits and the line maps they use.</summary>
public sealed class LanguageOverlayTests
{
    static SemanticToken Token(int start, int length, string type = "class") => new(start, length, type);

    /// <summary>The tokens arrive sorted and clipped to the text, with empty and out-of-range ones dropped.</summary>
    [Fact]
    public void TheStoreSortsAndDropsInvalidTokens()
    {
        var store = new SemanticTokenStore();

        store.Replace([Token(6, 2), Token(0, 3), Token(-1, 2), Token(2, 0), Token(9, 5), Token(0, 2, "")], 10);

        Assert.Equal(2, store.Count);
        Assert.Equal([0, 6], store.InRange(0, 10).ToArray().Select(static token => token.Start));
        Assert.Equal([6], store.InRange(4, 10).ToArray().Select(static token => token.Start));
        Assert.True(store.InRange(7, 9).IsEmpty);
    }

    /// <summary>An edit drops the tokens it touches and moves the later ones.</summary>
    [Fact]
    public void TheStoreShiftsThroughEdits()
    {
        var store = new SemanticTokenStore();
        store.Replace([Token(0, 3), Token(4, 3), Token(8, 3), Token(12, 2)], 20);

        store.Shift([new TextEdit(0, 0, "ab"), new TextEdit(5, 1, ""), new TextEdit(14, 0, "z")]);

        Assert.Equal([2, 9, 13], store.InRange(0, 20).ToArray().Select(static token => token.Start));
        store.Shift([]);
        Assert.Equal(3, store.Count);
        store.Clear();
        Assert.Equal(0, store.Count);
    }

    /// <summary>A semantic request starts once the text settles, with the whole snapshot, and its answer is kept.</summary>
    [Fact]
    public void SemanticTokensAreRequestedWhenTheTextSettles()
    {
        var language = new FakeLanguage();
        var state = Editor("class A { }|", new LanguageServices { SemanticTokens = language });

        state.Update(0);
        Assert.Equal(0, language.Tokens.Count);
        state.Update(0.25);
        language.Tokens.Complete(0, [Token(6, 1)]);
        state.Update(0.3);

        Assert.Equal(1, language.Tokens.Count);
        Assert.Equal(1, state.SemanticStore.Count);
        Assert.Equal(1, state.OverlayVersion);
    }

    /// <summary>Typing moves later tokens, drops the touched one and waits for the provider to report again.</summary>
    [Fact]
    public void SemanticTokensShiftWithTypingAndAreRequestedAgain()
    {
        var language = new FakeLanguage();
        var state = Editor("class A { }|", new LanguageServices { SemanticTokens = language });
        state.Update(0);
        state.Update(0.25);
        language.Tokens.Complete(0, [Token(0, 5, "keyword"), Token(6, 1)]);
        state.Update(0.3);

        state.Document.SetSelections([TextSelection.At(0)]);
        state.Type("  ");
        Assert.Equal([2, 8], state.SemanticStore.InRange(0, 20).ToArray().Select(static token => token.Start));
        state.Document.SetSelections([new TextSelection(8, 9)]);
        state.Type("B");
        Assert.Equal([2], state.SemanticStore.InRange(0, 20).ToArray().Select(static token => token.Start));

        state.Update(0.35);
        state.Update(0.7);
        Assert.Equal(2, language.Tokens.Count);
        language.Tokens.Complete(1, [Token(8, 2)]);
        state.Update(0.8);
        Assert.Equal([8], state.SemanticStore.InRange(0, 20).ToArray().Select(static token => token.Start));
    }

    /// <summary>An answer for an older version is dropped, and starting a new request cancels the old one.</summary>
    [Fact]
    public void ALateSemanticAnswerIsDropped()
    {
        var language = new FakeLanguage();
        var state = Editor("ab|", new LanguageServices { SemanticTokens = language });
        state.Update(0);
        state.Update(0.25);

        state.Type("c");
        language.Tokens.Complete(0, [Token(0, 2)]);
        state.Update(0.3);
        Assert.Equal(0, state.SemanticStore.Count);

        state.Update(0.6);
        state.Type("d");
        state.Update(1.0);
        state.Update(1.3);
        Assert.Equal(3, language.Tokens.Count);
        Assert.True(language.Tokens.TokenOf(1).IsCancellationRequested);
    }

    /// <summary>A refresh asks the provider again for the same text and keeps the old tokens until it answers.</summary>
    [Fact]
    public void ARefreshAsksForTheTokensAgain()
    {
        var language = new FakeLanguage();
        var state = Editor("class A { }|", new LanguageServices { SemanticTokens = language });
        state.Update(0);
        state.Update(0.25);
        language.Tokens.Complete(0, [Token(6, 1)]);
        state.Update(0.3);
        state.Update(0.6);
        Assert.Equal(1, language.Tokens.Count);

        state.RefreshSemanticTokens();
        state.Update(0.7);
        Assert.Equal(1, state.SemanticStore.Count);
        state.Update(1.0);

        Assert.Equal(2, language.Tokens.Count);
        language.Tokens.Complete(1, [Token(0, 5, "keyword"), Token(6, 1)]);
        state.Update(1.1);
        Assert.Equal(2, state.SemanticStore.Count);
    }

    /// <summary>Undo has no edit list, so tokens that could be misplaced are dropped.</summary>
    [Fact]
    public void UndoDropsTheTokens()
    {
        var language = new FakeLanguage();
        var state = Editor("ab|", new LanguageServices { SemanticTokens = language });
        state.Type("c");
        state.Update(0.25);
        state.Update(0.6);
        language.Tokens.Complete(0, [Token(0, 2)]);
        state.Update(0.7);
        Assert.Equal(1, state.SemanticStore.Count);

        state.Document.Undo();

        Assert.Equal(0, state.SemanticStore.Count);
    }

    /// <summary>The first request covers the visible page and a page on each side, and answers are sorted.</summary>
    [Fact]
    public void InlayHintsAreRequestedForTheVisibleRange()
    {
        var language = new FakeLanguage();
        var text = string.Join("\n", Enumerable.Range(0, 300).Select(static i => $"line{i}"));
        var state = Editor(text, new LanguageServices { InlayHints = language });
        state.VisibleLines = (100, 129);

        state.Update(0);
        state.Update(0.25);

        var buffer = state.Document.Buffer;
        Assert.Equal((buffer.LineStart(60), buffer.LineStart(149) + buffer.LineLength(149)), language.HintRanges.Single());
        language.Hints.Complete(0, [new InlayHint(10, "b"), new InlayHint(2, "a"), new InlayHint(-4, "x"),
            new InlayHint(3, "")]);
        state.Update(0.3);
        Assert.Equal(["a", "b"], state.InlayHints.Select(static hint => hint.Label));

        state.VisibleLines = (110, 139);
        state.Update(0.35);
        state.Update(0.7);
        Assert.Equal(1, language.Hints.Count);
        state.VisibleLines = (200, 229);
        state.Update(0.75);
        state.Update(1.1);
        Assert.Equal(2, language.Hints.Count);
        Assert.True(language.Hints.TokenOf(0).IsCancellationRequested);
    }

    /// <summary>Hints move with typing and are dropped by undo.</summary>
    [Fact]
    public void InlayHintsShiftWithEdits()
    {
        var language = new FakeLanguage();
        var state = Editor("f(a, b)|", new LanguageServices { InlayHints = language });
        state.Update(0);
        state.Update(0.25);
        language.Hints.Complete(0, [new InlayHint(2, "x:"), new InlayHint(5, "y:")]);
        state.Update(0.3);

        state.Document.SetSelections([TextSelection.At(0)]);
        state.Type("zz");
        Assert.Equal([4, 7], state.InlayHints.Select(static hint => hint.Offset));
        state.Document.Undo();

        Assert.Empty(state.InlayHints);
    }

    /// <summary>The line map converts columns to offsets in the line with labels and back.</summary>
    [Fact]
    public void TheHintMapConvertsBetweenColumnsAndLayoutOffsets()
    {
        var map = new InlineHintMap([new InlayHint(2, "ab", PaddingRight: true), new InlayHint(5, "c", PaddingLeft: true)],
            0, 8);

        Assert.Equal("01ab 234 c567", map.Insert("01234567"));
        Assert.Equal(2, map.Count);
        Assert.Equal((2, 3), (map.LabelStart(0), map.LabelLength(0)));
        Assert.Equal(0, map.ToLayout(0, true));
        Assert.Equal(2, map.ToLayout(2, false));
        Assert.Equal(5, map.ToLayout(2, true));
        Assert.Equal(6, map.ToLayout(3, true));
        Assert.Equal(8, map.ToLayout(5, false));
        Assert.Equal(10, map.ToLayout(5, true));
        Assert.Equal(1, map.ToSource(1));
        Assert.Equal(2, map.ToSource(3));
        Assert.Equal(2, map.ToSource(5));
        Assert.Equal(3, map.ToSource(6));
        Assert.Equal(5, map.ToSource(10));
        Assert.Equal(8, map.ToSource(13));
    }

    /// <summary>Hints clamp to their line and line breaks in labels become spaces.</summary>
    [Fact]
    public void TheHintMapClampsAndFlattensLabels()
    {
        var map = new InlineHintMap([new InlayHint(40, "a\nb")], 10, 4);

        Assert.Equal("abcd" + "a b", map.Insert("abcd"));
        Assert.Equal(4, map.LabelStart(0));
    }

    /// <summary>The set finds the hints of a line range, inclusive of its end.</summary>
    [Fact]
    public void TheHintSetFindsHintsByRange()
    {
        var set = new InlayHintSet();
        set.Replace([new InlayHint(1, "a"), new InlayHint(4, "b"), new InlayHint(9, "c")], 20);

        Assert.Equal(2, set.InRange(0, 4).Length);
        Assert.Equal(1, set.InRange(5, 9).Length);
        Assert.True(set.InRange(10, 20).IsEmpty);
        set.Shift([]);
        Assert.Equal(3, set.Count);
        set.Clear();
        Assert.Equal(0, set.Count);
    }
}
