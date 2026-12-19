using static Guinevere.Tests.CodeEditing.EditorTestText;

namespace Guinevere.Tests.CodeEditing;

/// <summary>Signature help: how it opens, refreshes, cycles and closes.</summary>
public sealed class SignatureHelpTests
{
    static TextEditorState Start(FakeSignatureProvider provider, string marked = "add|") =>
        Editor(marked, new LanguageServices { SignatureHelp = provider });

    /// <summary>Typing a trigger character asks the provider and its answer opens the help.</summary>
    [Fact]
    public void TypingATriggerCharacterOpensTheHelp()
    {
        var provider = new FakeSignatureProvider();
        var state = Start(provider);

        state.Type("(");
        provider.Calls.Complete(0, FakeSignatureProvider.Help(2, 1));
        state.Update(1);

        Assert.Equal((4, SignatureHelpTrigger.TriggerCharacter), provider.Asked.Single());
        Assert.NotNull(state.SignatureHelp);
        Assert.Equal(2, state.SignatureHelp.Signatures.Count);
        Assert.Equal(1, state.SignatureHelp.ActiveParameter);
        Assert.Equal("add0(int a, int b)", state.SignatureHelp.Signature.Label);
    }

    /// <summary>The invoke command asks without a typed character.</summary>
    [Fact]
    public void TheCommandInvokesTheProvider()
    {
        var provider = new FakeSignatureProvider();
        var state = Start(provider, "add(|)");

        Assert.True(state.Execute("triggerSignatureHelp"));

        Assert.Equal((4, SignatureHelpTrigger.Invoked), provider.Asked.Single());
    }

    /// <summary>Without a provider nothing is asked and no state is kept.</summary>
    [Fact]
    public void WithoutAProviderTheCommandDoesNothing()
    {
        var state = Editor("add(|)", new LanguageServices());

        Assert.True(state.Execute("triggerSignatureHelp"));
        state.Type(",");
        state.Update(1);

        Assert.Null(state.SignatureHelp);
        Assert.False(state.IsWaitingForProviders);
    }

    /// <summary>A newer request cancels the one before it, and an answer to an older version is not shown.</summary>
    [Fact]
    public void ANewerRequestCancelsTheOlderOne()
    {
        var provider = new FakeSignatureProvider();
        var state = Start(provider);
        state.Type("(");

        state.Type("(");
        provider.Calls.Complete(0, FakeSignatureProvider.Help());
        state.Update(1);

        Assert.True(provider.Calls.TokenOf(0).IsCancellationRequested);
        Assert.Null(state.SignatureHelp);
    }

    /// <summary>An answer that arrives after the text changed again describes old text and is dropped.</summary>
    [Fact]
    public void AnAnswerForAnOlderVersionIsDropped()
    {
        var provider = new FakeSignatureProvider();
        var state = Start(provider);
        state.Type("(");

        state.Type("x");
        provider.Calls.Complete(0, FakeSignatureProvider.Help());
        state.Update(1);

        Assert.Null(state.SignatureHelp);
    }

    /// <summary>Typing a retrigger character while the help is open asks again and keeps the cycled signature.</summary>
    [Fact]
    public void RetriggeringRefreshesTheActiveParameterButKeepsTheCycledSignature()
    {
        var provider = new FakeSignatureProvider();
        var state = Start(provider);
        state.Type("(");
        provider.Calls.Complete(0, FakeSignatureProvider.Help(3));
        state.Update(1);
        state.Execute("nextSignature");

        state.Type(",");
        provider.Calls.Complete(1, FakeSignatureProvider.Help(3, 1));
        state.Update(2);

        Assert.Equal(SignatureHelpTrigger.Retrigger, provider.Asked[1].Trigger);
        Assert.Equal(1, state.SignatureHelp!.ActiveSignature);
        Assert.Equal(1, state.SignatureHelp.ActiveParameter);
    }

    /// <summary>The cycle commands wrap around the candidates.</summary>
    [Fact]
    public void CyclingWrapsAroundTheSignatures()
    {
        var provider = new FakeSignatureProvider();
        var state = Start(provider);
        state.Type("(");
        provider.Calls.Complete(0, FakeSignatureProvider.Help(3));
        state.Update(1);

        state.Execute("previousSignature");
        Assert.Equal(2, state.SignatureHelp!.ActiveSignature);
        state.Execute("nextSignature");
        state.Execute("nextSignature");

        Assert.Equal(1, state.SignatureHelp.ActiveSignature);
    }

    /// <summary>Escape (the cancel command) closes the help before touching the selection.</summary>
    [Fact]
    public void CancelClosesTheHelp()
    {
        var provider = new FakeSignatureProvider();
        var state = Start(provider);
        state.Type("(");
        provider.Calls.Complete(0, FakeSignatureProvider.Help());
        state.Update(1);

        state.Execute("cancel");

        Assert.Null(state.SignatureHelp);
    }

    /// <summary>Moving the caret out of the call closes the help; moving inside it asks again.</summary>
    [Fact]
    public void LeavingTheCallClosesTheHelp()
    {
        var provider = new FakeSignatureProvider();
        var state = Start(provider);
        state.Type("(");
        provider.Calls.Complete(0, FakeSignatureProvider.Help());
        state.Update(1);
        state.Type("a");
        state.Update(2);
        provider.Calls.Complete(1, FakeSignatureProvider.Help());
        state.Update(3);
        Assert.NotNull(state.SignatureHelp);
        Assert.Equal(SignatureHelpTrigger.Retrigger, provider.Asked[1].Trigger);

        state.Document.SetSelections([TextSelection.At(state.Text.Length)]);
        state.Update(4);

        Assert.Null(state.SignatureHelp);
    }

    /// <summary>A caret before the opening bracket is outside the call.</summary>
    [Fact]
    public void MovingBeforeTheOpeningBracketClosesTheHelp()
    {
        var provider = new FakeSignatureProvider();
        var state = Start(provider);
        state.Type("(");
        provider.Calls.Complete(0, FakeSignatureProvider.Help());
        state.Update(1);

        state.Document.SetSelections([TextSelection.At(1)]);
        state.Update(2);

        Assert.Null(state.SignatureHelp);
    }

    /// <summary>An edit before the call moves its start along, so the help stays open.</summary>
    [Fact]
    public void EditsBeforeTheCallKeepTheHelpOpen()
    {
        var provider = new FakeSignatureProvider();
        var state = Start(provider, "x add|");
        state.Type("(");
        provider.Calls.Complete(0, FakeSignatureProvider.Help());
        state.Update(1);

        state.ApplyEdits([new TextEdit(0, 0, "yy")]);
        state.Update(2);

        Assert.NotNull(state.SignatureHelp);
    }

    /// <summary>An answer of null or without signatures closes an open help.</summary>
    [Fact]
    public void AnEmptyAnswerClosesTheHelp()
    {
        var provider = new FakeSignatureProvider();
        var state = Start(provider);
        state.Type("(");
        provider.Calls.Complete(0, FakeSignatureProvider.Help());
        state.Update(1);

        state.Type(",");
        provider.Calls.Complete(1, null);
        state.Update(2);

        Assert.Null(state.SignatureHelp);
    }

    /// <summary>A selection or several carets are not inside one call.</summary>
    [Fact]
    public void ASelectionClosesTheHelp()
    {
        var provider = new FakeSignatureProvider();
        var state = Start(provider);
        state.Type("(");
        provider.Calls.Complete(0, FakeSignatureProvider.Help());
        state.Update(1);

        state.Execute("selectAll");
        state.Update(2);

        Assert.Null(state.SignatureHelp);
    }

    /// <summary>Replacing the language drops an open help and its request.</summary>
    [Fact]
    public void ChangingTheLanguageClosesTheHelp()
    {
        var provider = new FakeSignatureProvider();
        var state = Start(provider);
        state.Type("(");

        state.Language = new LanguageServices();

        Assert.True(provider.Calls.TokenOf(0).IsCancellationRequested);
        Assert.Null(state.SignatureHelp);
    }
}
