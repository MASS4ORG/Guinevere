using Guinevere.Tests.Mocks;
using static Guinevere.Tests.CodeEditing.EditorTestText;

namespace Guinevere.Tests.CodeEditing;

/// <summary>The language features of the editor control, driven through whole frames with scripted input.</summary>
public sealed class TextEditorViewLanguageTests : IDisposable
{
    readonly FrameHarness _harness = new(600, 400);
    LayoutNode? _node;

    static readonly TextEditorOptions Options = new() { FontSize = 14, Glyphs = true };

    public void Dispose() => _harness.Dispose();

    void Frame(TextEditorState state, double deltaTime = 0.016) =>
        _harness.Frame(gui => _node = gui.TextEditor(state, Options, 600, 400, "editor").Node, deltaTime);

    void Frames(TextEditorState state, int count, double deltaTime = 0.016)
    {
        for (var i = 0; i < count; i++)
        {
            Frame(state, deltaTime);
        }
    }

    /// <summary>The caret rectangle of an offset from the frame's own layout, plus the row height and gutter width.</summary>
    (Rect Caret, float Row, float Gutter, float Left) Measure(TextEditorState state, int offset)
    {
        var result = (default(Rect), 0f, 0f, 0f);
        _harness.Frame(gui =>
        {
            var node = gui.TextEditor(state, Options, 600, 400, "editor").Node;
            _node = node;
            if (gui.Pass == Pass.Pass2Render)
            {
                using (node.Enter())
                {
                    var view = new TextEditorView(gui, state, Options, node);
                    view.Measure();
                    result = (view.CaretRect(offset)!.Value, view.LineHeight, view.GutterWidth, node.InnerRect.X);
                }
            }
        });
        return result;
    }

    Vector2 PointOf(TextEditorState state, int offset)
    {
        var rect = Measure(state, offset).Caret;
        return new Vector2(rect.X + 1f, rect.Y + rect.H * 0.5f);
    }

    void Click(TextEditorState state, Vector2 at)
    {
        _harness.Input.MoveTo(at);
        _harness.Input.PressButton();
        Frame(state);
        _harness.Input.ReleaseButton();
        Frame(state);
    }

    void Press(TextEditorState state, KeyboardKey key, params KeyboardKey[] modifiers)
    {
        foreach (var modifier in modifiers)
        {
            _harness.Input.PressKey(modifier);
        }

        _harness.Input.PressKey(key);
        Frame(state);
        _harness.Input.ReleaseKey(key);
        foreach (var modifier in modifiers)
        {
            _harness.Input.ReleaseKey(modifier);
        }

        Frame(state);
    }

    void Focus(TextEditorState state)
    {
        Frame(state);
        Click(state, PointOf(state, state.Document.Primary.Caret));
    }

    SKColor Pixel(float x, float y)
    {
        using var image = _harness.Snapshot();
        using var pixmap = image.PeekPixels();
        return pixmap.GetPixelColor((int)x, (int)y);
    }

    static bool Near(SKColor color, byte r, byte g, byte b, int tolerance = 40) =>
        Math.Abs(color.Red - r) <= tolerance && Math.Abs(color.Green - g) <= tolerance
        && Math.Abs(color.Blue - b) <= tolerance;

    /// <summary>How many pixels of the frame are close to a color.</summary>
    int CountNear(byte r, byte g, byte b, int tolerance = 12)
    {
        using var image = _harness.Snapshot();
        using var pixmap = image.PeekPixels();
        var count = 0;
        foreach (var pixel in pixmap.GetPixelSpan().ToArray().Chunk(4))
        {
            count += Math.Abs(pixel[2] - r) <= tolerance && Math.Abs(pixel[1] - g) <= tolerance
                && Math.Abs(pixel[0] - b) <= tolerance ? 1 : 0;
        }

        return count;
    }

    static LayoutNode? FindNode(LayoutNode root, string idSuffix)
    {
        foreach (var child in root.Children)
        {
            if (child.Id.EndsWith(idSuffix, StringComparison.Ordinal))
            {
                return child;
            }

            if (FindNode(child, idSuffix) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>Ctrl+click asks the host for the definition at the pointer and leaves the caret alone.</summary>
    [Fact]
    public void CtrlClickRequestsTheDefinitionWithoutMovingTheCaret()
    {
        var state = Editor("alpha beta|");
        var requests = new List<NavigationRequest>();
        state.NavigationRequested += requests.Add;
        Focus(state);

        Frame(state, 1.0);
        _harness.Input.PressKey(KeyboardKey.LeftControl);
        Click(state, PointOf(state, 2));
        _harness.Input.ReleaseKey(KeyboardKey.LeftControl);

        Assert.Equal(new NavigationRequest(NavigationKind.Definition, 2), requests.Single());
        Assert.Equal(10, state.Document.Primary.Caret);
    }

    /// <summary>Without a listener Ctrl+click is an ordinary click.</summary>
    [Fact]
    public void CtrlClickWithoutAListenerPlacesTheCaret()
    {
        var state = Editor("alpha beta|");
        Focus(state);

        Frame(state, 1.0);
        _harness.Input.PressKey(KeyboardKey.LeftControl);
        Click(state, PointOf(state, 2));
        _harness.Input.ReleaseKey(KeyboardKey.LeftControl);

        Assert.Equal(2, state.Document.Primary.Caret);
    }

    /// <summary>Holding Ctrl over a word underlines it as a link, and letting go removes it.</summary>
    [Fact]
    public void CtrlHoverMarksTheWordUnderThePointerAsALink()
    {
        var state = Editor("alpha beta|");
        state.NavigationRequested += static _ => { };
        Frame(state);
        _harness.Input.MoveTo(PointOf(state, 7));

        _harness.Input.PressKey(KeyboardKey.LeftControl);
        Frames(state, 2);
        Assert.Equal((6, 10), state.View.Link);
        _harness.Input.ReleaseKey(KeyboardKey.LeftControl);
        Frames(state, 2);

        Assert.Null(state.View.Link);
    }

    /// <summary>F12 and its variants run their commands from the keyboard.</summary>
    [Fact]
    public void FunctionKeysRequestNavigation()
    {
        var state = Editor("alpha|");
        var requests = new List<NavigationRequest>();
        state.NavigationRequested += requests.Add;
        Focus(state);

        Press(state, KeyboardKey.F12);
        Press(state, KeyboardKey.F12, KeyboardKey.LeftControl);
        Press(state, KeyboardKey.F12, KeyboardKey.LeftShift);

        Assert.Equal([NavigationKind.Definition, NavigationKind.Implementation, NavigationKind.References],
            requests.Select(static request => request.Kind));
    }

    /// <summary>F2 opens the rename box over the word, typing replaces the name and Enter raises the request.</summary>
    [Fact]
    public void RenameBoxTakesTheNewNameAndEnterConfirms()
    {
        var state = Editor("alpha| beta");
        var requests = new List<RenameRequest>();
        state.RenameRequested += requests.Add;
        Focus(state);

        Press(state, KeyboardKey.F2);
        Assert.NotNull(state.Rename);
        Frames(state, 3);
        Assert.NotNull(FindNode(_node!, $"/rename/{state.Rename!.Id}"));
        _harness.Input.TypeText("gamma");
        Frames(state, 2);
        Press(state, KeyboardKey.Enter);

        Assert.Equal(new RenameRequest(0, "gamma"), requests.Single());
        Assert.Null(state.Rename);
    }

    /// <summary>Escape closes the rename box without a request and returns focus to the editor.</summary>
    [Fact]
    public void EscapeCancelsTheRename()
    {
        var state = Editor("alpha| beta");
        var requests = new List<RenameRequest>();
        state.RenameRequested += requests.Add;
        Focus(state);
        Press(state, KeyboardKey.F2);
        Frames(state, 3);

        Press(state, KeyboardKey.Escape);
        Frames(state, 2);

        Assert.Null(state.Rename);
        Assert.Empty(requests);
        Assert.True(state.IsFocused);
    }

    /// <summary>The signature popup shows beside the caret, Down cycles the candidates and Escape closes it.</summary>
    [Fact]
    public void SignatureHelpPopupCyclesAndCloses()
    {
        var provider = new FakeSignatureProvider();
        var state = Editor("add|", new LanguageServices { SignatureHelp = provider });
        Focus(state);
        state.Type("(");
        provider.Calls.Complete(0, FakeSignatureProvider.Help(2));
        Frames(state, 3);


        Assert.NotNull(state.SignatureHelp);
        var popup = FindNode(_node!, "/signature");
        Assert.NotNull(popup);
        Assert.True(popup.Rect.W >= 160f);
        Assert.True(popup.Rect.Y >= PointOf(state, 4).Y);

        Press(state, KeyboardKey.Down);
        Assert.Equal(1, state.SignatureHelp!.ActiveSignature);
        Press(state, KeyboardKey.Escape);
        Frames(state, 2);

        Assert.Null(state.SignatureHelp);
        Assert.Null(FindNode(_node!, "/signature"));
    }

    /// <summary>The popup sits above the caret when there is room.</summary>
    [Fact]
    public void SignatureHelpPopupSitsAboveALowCaret()
    {
        var provider = new FakeSignatureProvider();
        var state = Editor("\n\n\n\n\n\nadd|", new LanguageServices { SignatureHelp = provider });
        Focus(state);
        state.Type("(");
        provider.Calls.Complete(0, FakeSignatureProvider.Help());
        Frames(state, 3);

        var popup = FindNode(_node!, "/signature");

        Assert.NotNull(popup);
        Assert.True(popup.Rect.Y + popup.Rect.H <= PointOf(state, state.Document.Primary.Caret).Y + 1f);
    }

    /// <summary>Without any language provider no language popup is built.</summary>
    [Fact]
    public void NoProviderBuildsNoPopups()
    {
        var state = Editor("add|", new LanguageServices());
        Focus(state);
        Frames(state, 3);

        Assert.Null(FindNode(_node!, "/signature"));
        Assert.Null(FindNode(_node!, "/actions"));
        Assert.Null(state.View.Signature.Session);
        Assert.Null(state.View.Actions);
        Assert.Null(state.View.Rename);
        Assert.False(state.IsWaitingForProviders);
    }

    static LanguageServices ActionServices(FakeLanguage language) =>
        new() { CodeActions = language };

    /// <summary>The lightbulb appears on the caret line once actions are known, and clicking it opens the list.</summary>
    [Fact]
    public void TheLightbulbOpensTheActionListAndAnItemCanBeChosen()
    {
        var language = new FakeLanguage();
        var state = Editor("abc|\nsecond", ActionServices(language));
        var chosen = new List<CodeActionItem>();
        state.CodeActionChosen += chosen.Add;
        Focus(state);
        Frames(state, 3, 0.2);
        Assert.Equal(1, language.Actions.Count);
        var (caret, row, _, left) = Measure(state, 0);
        var bulb = new Vector2(left + row * 0.5f, caret.Y + row * 0.5f);
        Assert.False(Near(Pixel(bulb.X, bulb.Y), 255, 204, 0));

        language.Actions.Complete(0, [new CodeActionItem("Fix it"), new CodeActionItem("Other")]);
        Frames(state, 2);
        Assert.True(Near(Pixel(bulb.X, bulb.Y - 1), 255, 204, 0), Pixel(bulb.X, bulb.Y - 1).ToString());

        Click(state, bulb);
        Frames(state, 2);
        Assert.True(state.IsCodeActionMenuOpen);
        Assert.NotNull(FindNode(_node!, "/actions"));
        Press(state, KeyboardKey.Down);
        Press(state, KeyboardKey.Enter);

        Assert.Equal("Other", chosen.Single().Title);
        Assert.False(state.IsCodeActionMenuOpen);
    }

    /// <summary>Clicking an item of the list chooses it, and the keyboard opens the list with Ctrl+Period.</summary>
    [Fact]
    public void ClickingAnActionChoosesIt()
    {
        var language = new FakeLanguage();
        var state = Editor("abc|", ActionServices(language));
        var chosen = new List<CodeActionItem>();
        state.CodeActionChosen += chosen.Add;
        Focus(state);

        Press(state, KeyboardKey.Period, KeyboardKey.LeftControl);
        language.Actions.Complete(0, [new CodeActionItem("Only")]);
        Frames(state, 3);
        Assert.True(state.IsCodeActionMenuOpen);
        var popup = FindNode(_node!, "/actions");
        Assert.NotNull(popup);
        Click(state, FrameHarness.Center(popup));

        Assert.Equal("Only", chosen.Single().Title);
    }

    /// <summary>Resting on a diagnostic shows its message under the pointer, wherever the editor is in the window.</summary>
    [Fact]
    public void HoveringADiagnosticShowsItsMessageUnderThePointer()
    {
        var state = Editor("|good bad", LanguageServices.PlainText with
        {
            Diagnostics = new FixedDiagnostics(new TextDiagnostic(5, 3, DiagnosticSeverity.Warning, "wrong")),
        });
        LayoutNode? editor = null;
        void Draw(double deltaTime = 0.3) => _harness.Frame(gui =>
        {
            using (gui.Node(600, 400).Padding(150f, 100f).Enter())
            {
                editor = gui.TextEditor(state, Options, id: "editor").Node;
            }
        }, deltaTime);
        Draw();
        var inner = editor!.InnerRect;
        var pointer = new Vector2(inner.X + 120f, inner.Y + 8f);
        _harness.Input.MoveTo(pointer);
        for (var i = 0; i < 6; i++)
        {
            Draw();
        }

        Assert.Contains("wrong", state.View.HoverText, StringComparison.Ordinal);
        var popup = FindNode(editor, "/hover")!;
        Assert.InRange(popup.Rect.Y, pointer.Y, pointer.Y + 40f);
        Assert.True(popup.Rect.X >= inner.X);
    }

    /// <summary>A right click on a diagnostic moves the caret there and lists its fixes; elsewhere it does nothing.</summary>
    [Fact]
    public void ARightClickOnADiagnosticListsItsFixes()
    {
        var language = new FakeLanguage();
        var state = Editor("|good bad", ActionServices(language) with
        {
            Diagnostics = new FixedDiagnostics(new TextDiagnostic(5, 3, DiagnosticSeverity.Warning, "wrong")),
        });
        var missing = 0;
        state.NoCodeActions += () => missing++;
        Focus(state);

        RightClick(PointOf(state, 2));
        Assert.Equal(0, state.Document.Primary.Caret);

        RightClick(PointOf(state, 6));
        Assert.Equal(6, state.Document.Primary.Caret);
        language.Actions.Complete(language.Actions.Count - 1, [new CodeActionItem("Fix it")]);
        Frames(state, 2);
        Assert.True(state.IsCodeActionMenuOpen);
        Assert.Equal(0, missing);

        RightClick(PointOf(state, 7));
        language.Actions.Complete(language.Actions.Count - 1, []);
        Frames(state, 2);
        Assert.False(state.IsCodeActionMenuOpen);
        Assert.Equal(1, missing);

        void RightClick(Vector2 at)
        {
            _harness.Input.MoveTo(at);
            _harness.Input.PressButton(MouseButton.Right);
            Frame(state);
            _harness.Input.ReleaseButton(MouseButton.Right);
            Frame(state);
        }
    }

    /// <summary>Every built-in decoration kind draws its glyph in its own color, and the execution line tints its row.</summary>
    [Fact]
    public void DecorationsDrawTheirGlyphsAndTheExecutionLine()
    {
        var state = Editor("|l0\nl1\nl2\nl3\nl4\nl5\nl6\nl7");
        string[] kinds =
        [
            LineDecorationKinds.Breakpoint, LineDecorationKinds.BreakpointUnverified,
            LineDecorationKinds.BreakpointConditional, LineDecorationKinds.BreakpointDisabled,
            LineDecorationKinds.Execution, LineDecorationKinds.Error, LineDecorationKinds.Warning,
        ];
        for (var i = 0; i < kinds.Length; i++)
        {
            state.Decorations.Set(i + 1, kinds[i]);
        }

        Frames(state, 2);
        var (_, row, _, left) = Measure(state, 0);
        var cx = left + row * 0.5f;
        var radius = row * 0.28f;
        float CenterY(int line) => Measure(state, state.Document.Buffer.LineStart(line)).Caret.Y + row * 0.5f;

        Assert.True(Near(Pixel(cx, CenterY(1)), 229, 20, 0), "breakpoint");
        Assert.True(Near(Pixel(cx + radius * 0.8f, CenterY(2)), 150, 150, 150), "unverified");
        Assert.True(Near(Pixel(cx + radius * 0.75f, CenterY(3)), 255, 160, 0), "conditional");
        Assert.True(Near(Pixel(cx, CenterY(4)), 110, 118, 129), "disabled");
        Assert.True(Near(Pixel(cx, CenterY(5)), 255, 204, 0), "execution");
        Assert.True(Near(Pixel(cx, CenterY(6)), 241, 76, 76), "error");
        Assert.True(Near(Pixel(cx, CenterY(7)), 205, 173, 0), "warning");
        var tinted = Pixel(500, CenterY(5));
        Assert.True(tinted.Red > 60 && tinted.Blue < 40, tinted.ToString());
        Assert.False(Pixel(500, CenterY(2)).Red > 60);
    }

    /// <summary>A decoration of a kind the editor does not know still tints its line with its own background.</summary>
    [Fact]
    public void ABackgroundDecorationTintsItsLine()
    {
        var state = Editor("|a\nb\nc");
        state.Decorations.Set(2, "custom", Color.FromArgb(255, 0, 200, 0));
        Frames(state, 2);

        var (caret, row, _, _) = Measure(state, state.Document.Buffer.LineStart(2));

        Assert.True(Near(Pixel(500, caret.Y + row * 0.5f), 0, 200, 0));
    }

    /// <summary>Inlay hints shift what follows them without touching carets, columns, hit tests or the copied text.</summary>
    [Fact]
    public void InlayHintsShiftXPositionsOnly()
    {
        var plain = Editor("f(a, b)|\nxxxxxxxx");
        var language = new FakeLanguage();
        var hinted = Editor("f(a, b)|\nxxxxxxxx", new LanguageServices { InlayHints = language });
        Frames(hinted, 3, 0.2);
        language.Hints.Complete(0, [new InlayHint(2, "name:", InlayHintKind.Parameter, PaddingRight: true)]);
        Frames(hinted, 2);
        Assert.Single(hinted.InlayHints);
        Frames(plain, 2);

        var before = Measure(hinted, 1).Caret.X - Measure(plain, 1).Caret.X;
        var at = Measure(hinted, 2).Caret.X - Measure(plain, 2).Caret.X;
        var after = Measure(hinted, 5).Caret.X - Measure(plain, 5).Caret.X;
        Assert.Equal(0f, before, 0.01f);
        Assert.True(at > 20f, at.ToString());
        Assert.Equal(at, after, 0.5f);

        var labelMiddle = new Vector2(Measure(plain, 2).Caret.X + 8f + 1f, Measure(hinted, 2).Caret.Y + 3f);
        Click(hinted, labelMiddle);
        Assert.Equal(2, hinted.Document.Primary.Caret);
        Click(hinted, PointOf(hinted, 4));
        Assert.Equal(4, hinted.Document.Primary.Caret);

        hinted.Execute("selectAll");
        hinted.Execute("copy");
        Assert.Equal("f(a, b)\nxxxxxxxx", hinted.Clipboard!.GetClipboardText());
        Assert.Equal("f(a, b)\nxxxxxxxx", hinted.Text);
    }

    /// <summary>Vertical moves and column math use text columns, so a hint on the line does not change them.</summary>
    [Fact]
    public void InlayHintsDoNotChangeColumnMovement()
    {
        var language = new FakeLanguage();
        var state = Editor("f(a, b)\nxxxxxxxx|", new LanguageServices { InlayHints = language });
        Frames(state, 3, 0.2);
        language.Hints.Complete(0, [new InlayHint(2, "name:")]);
        Frames(state, 2);

        state.Execute("cursorUp");

        Assert.Equal(7, state.Document.Primary.Caret);
        state.Execute("cursorLeft");
        Assert.Equal(6, state.Document.Primary.Caret);
    }

    /// <summary>A semantic token without a rule takes the color of its closest syntax kind.</summary>
    [Fact]
    public void SemanticTokensColorTheirRangeWithTheClosestSyntaxKind()
    {
        var language = new FakeLanguage();
        var state = Editor("zzzz yy|", new LanguageServices { SemanticTokens = language });
        Frames(state, 3, 0.2);
        var plain = CountNear(78, 201, 176);

        language.Tokens.Complete(0, [new SemanticToken(0, 4, "class")]);
        Frames(state, 2);

        Assert.True(CountNear(78, 201, 176) > plain + 10);
    }

    /// <summary>A sheet rule for a type, or for its modifier, wins over the fallback.</summary>
    [Fact]
    public void SemanticRulesOfTheSheetsWin()
    {
        _harness.Gui.StyleSheets.Add(StyleSheet.Parse("""
            semantic-class { color = #ff00ff; }
            semantic-class-static { color = #00ff00; }
            """));
        var language = new FakeLanguage();
        var state = Editor("zzzz yyyy|", new LanguageServices { SemanticTokens = language });
        Frames(state, 3, 0.2);

        language.Tokens.Complete(0, [new SemanticToken(0, 4, "class"), new SemanticToken(5, 4, "class", ["static"])]);
        Frames(state, 2);

        Assert.True(CountNear(255, 0, 255) > 10);
        Assert.True(CountNear(0, 255, 0) > 10);
        Assert.Equal(0, CountNear(78, 201, 176));
    }

    /// <summary>Highlighted occurrences are boxed in the color of their kind.</summary>
    [Fact]
    public void DocumentHighlightsDrawBoxesBehindTheText()
    {
        var language = new FakeLanguage();
        var state = Editor("name name|", language.Services);
        Frames(state, 3, 0.2);

        language.Highlights.Complete(0, [new DocumentHighlight(0, 4, DocumentHighlightKind.Write)]);
        Frames(state, 2);

        var rect = Measure(state, 0).Caret;
        var box = Pixel(rect.X + 1f, rect.Y + 1f);
        Assert.True(box.Red > 70 && box.Blue < 40, box.ToString());
        var elsewhere = Pixel(Measure(state, 7).Caret.X + 1f, rect.Y + 1f);
        Assert.True(elsewhere.Red < 60, elsewhere.ToString());
    }

    /// <summary>The documentation of the selected completion shows in a box beside the list.</summary>
    [Fact]
    public void CompletionDocumentationShowsBesideTheList()
    {
        var provider = new FakeCompletion(new CompletionList(0, [new CompletionItem("alpha"), new CompletionItem("alpine")]));
        var state = Editor("al|", new LanguageServices { Completion = provider });
        Focus(state);
        state.TriggerCompletion();
        Frames(state, 3);
        provider.Resolves.Complete(0, new CompletionItem("alpha") { Documentation = "the **first** letter" });

        Frames(state, 3);

        Assert.NotNull(FindNode(_node!, "/completion-docs"));
        var docs = FindNode(_node!, "/completion-docs")!;
        Assert.True(docs.Rect.W > 100f);
    }

    /// <summary>Revealing an offset that is off screen scrolls it to the middle of the view.</summary>
    [Fact]
    public void RevealOffsetCentersAnOffscreenLine()
    {
        var state = Editor("|" + string.Join("\n", Enumerable.Range(0, 500).Select(static i => $"line {i}")));
        Frame(state);
        var row = Measure(state, state.Document.Buffer.LineStart(1)).Caret.Y - Measure(state, 0).Caret.Y;

        state.RevealOffset(state.Document.Buffer.LineStart(300));
        Frames(state, 2);

        var top = 300 * row - state.ScrollY;
        Assert.InRange(top, (400 - row) * 0.5f - row * 2f, (400 - row) * 0.5f + row * 2f);
        state.RevealOffset(state.Document.Buffer.LineStart(302));
        Frames(state, 2);
        Assert.InRange(302 * row - state.ScrollY, 0f, 400f);
    }
}
