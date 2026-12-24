using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Controls;

/// <summary>
/// Covers the text field's selection: extending it with the keyboard, replacing it by typing, and the
/// clipboard acting on it rather than on the whole value.
/// </summary>
public class TextInputSelectionTests
{
    /// <summary>A non-default typeface on purpose: caret maths measured with the wrong one drifts.</summary>
    static readonly Font TestFont = Font.FromFamilyName("serif");

    sealed class Field
    {
        readonly SKSurface _surface = SKSurface.Create(new SKImageInfo(300, 60));
        readonly IInputHandler _input = Substitute.For<IInputHandler>();
        readonly TestableGui _gui;
        readonly string _id = $"field/{Guid.NewGuid():N}";
        readonly bool _multiline;

        public Field(string initial, bool multiline = false)
        {
            _multiline = multiline;
            _gui = new TestableGui { Input = _input };
            _gui.SetScreenRect(300, 60);
            Text = initial;

            _input.MousePosition.Returns(new Vector2(-100, -100));
            _input.PrevMousePosition.Returns(new Vector2(-100, -100));
            _input.GetTypedCharacters().Returns(string.Empty);

            // Focus comes from a click on the field.
            Frame(mouse: new Vector2(150, 15), pressed: true);
        }

        public string Text { get; private set; }

        public Gui Gui => _gui;

        /// <summary>Whether the GUI retains text editing state for this field.</summary>
        public bool HasEditorState => _gui.TryGetControlState<TextEditState>(_id) is not null;

        /// <summary>Replaces the value the caller passes in, as a host rebinding the field would.</summary>
        public void SetExternal(string value) => Text = value;

        public string Clipboard { get; private set; } = string.Empty;

        public void Frame(Vector2? mouse = null, bool pressed = false, KeyboardKey? press = null,
            bool shift = false, bool control = false, string typed = "")
        {
            _input.MousePosition.Returns(mouse ?? new Vector2(-100, -100));
            _input.PrevMousePosition.Returns(mouse ?? new Vector2(-100, -100));
            _input.IsMouseButtonPressed(MouseButton.Left).Returns(pressed);
            _input.IsMouseButtonDown(MouseButton.Left).Returns(pressed);
            _input.GetTypedCharacters().Returns(typed);
            _input.GetClipboardText().Returns(_ => Clipboard);
            _input.When(i => i.SetClipboardText(Arg.Any<string>()))
                .Do(call => Clipboard = call.Arg<string>());

            _input.IsKeyPressed(Arg.Any<KeyboardKey>())
                .Returns(call => press is not null && call.Arg<KeyboardKey>() == press);
            _input.IsKeyDown(Arg.Any<KeyboardKey>()).Returns(call => call.Arg<KeyboardKey>() switch
            {
                KeyboardKey.LeftShift => shift,
                KeyboardKey.LeftControl => control,
                _ => false
            });

            var text = Text;

            void Draw()
            {
                if (_multiline)
                {
                    _gui.TextArea(ref text, id: _id).Width(280).Height(55);
                }
                else
                {
                    _gui.TextInput(ref text, id: _id).Width(280).Height(24);
                }
            }

            _gui.Time.Update(0.016);
            _gui.SetStage(Pass.Pass1Build);
            _gui.BeginFrame(_surface.Canvas, TestFont);
            Draw();
            _gui.CalculateLayout();
            _gui.SetStage(Pass.Pass2Render);
            Draw();
            _gui.Render();
            _gui.EndFrame();

            Text = text;
        }

        public void Press(KeyboardKey key, bool shift = false, bool control = false) =>
            Frame(press: key, shift: shift, control: control);

        public void Type(string text) => Frame(typed: text);
    }

    [Fact]
    public void ShiftArrowsExtendTheSelectionAndTypingReplacesIt()
    {
        var field = new Field("hello world");
        field.Press(KeyboardKey.Home);

        for (var i = 0; i < 5; i++)
        {
            field.Press(KeyboardKey.Right, shift: true);
        }

        field.Type("HELLO");

        Assert.Equal("HELLO world", field.Text);
    }

    [Fact]
    public void FocusedFieldRequestsAFrameForTheNextCaretBlink()
    {
        var field = new Field("hello");
        for (var i = 0; i < 30; i++)
        {
            field.Frame();
        }

        Assert.InRange(field.Gui.FrameWaitSeconds, 0.001, 0.5);
    }

    /// <summary>Clearing input states removes the cached editor state for a text field.</summary>
    [Fact]
    public void ClearInputStatesRemovesTheTextEditorState()
    {
        var field = new Field("hello");
        field.Frame(new Vector2(10, 10), pressed: true);

        Assert.True(field.HasEditorState);

        field.Gui.ClearInputStates();

        Assert.False(field.HasEditorState);
    }

    [Fact]
    public void SingleLineFieldDropsControlCharactersAndNewlines()
    {
        var field = new Field("");
        field.Type("a\u0001\n\rb\u007f");

        Assert.Equal("ab", field.Text);
    }

    [Fact]
    public void SelectAllThenTypingReplacesEverything()
    {
        var field = new Field("hello world");

        field.Press(KeyboardKey.A, control: true);
        field.Type("x");

        Assert.Equal("x", field.Text);
    }

    [Fact]
    public void BackspaceRemovesTheSelectionRatherThanOneCharacter()
    {
        var field = new Field("hello world");
        field.Press(KeyboardKey.Home);
        for (var i = 0; i < 6; i++)
        {
            field.Press(KeyboardKey.Right, shift: true);
        }

        field.Press(KeyboardKey.Backspace);

        Assert.Equal("world", field.Text);
    }

    [Fact]
    public void CutTakesTheSelectionAndPasteBringsItBack()
    {
        var field = new Field("hello world");
        field.Press(KeyboardKey.Home);
        for (var i = 0; i < 5; i++)
        {
            field.Press(KeyboardKey.Right, shift: true);
        }

        field.Press(KeyboardKey.X, control: true);
        Assert.Equal("hello", field.Clipboard);
        Assert.Equal(" world", field.Text);

        field.Press(KeyboardKey.End);
        field.Press(KeyboardKey.V, control: true);

        Assert.Equal(" worldhello", field.Text);
    }

    [Fact]
    public void CopyTakesOnlyTheSelection()
    {
        var field = new Field("hello world");
        field.Press(KeyboardKey.End);
        for (var i = 0; i < 5; i++)
        {
            field.Press(KeyboardKey.Left, shift: true);
        }

        field.Press(KeyboardKey.C, control: true);

        Assert.Equal("world", field.Clipboard);
        Assert.Equal("hello world", field.Text);
    }

    [Fact]
    public void APlainArrowCollapsesTheSelectionInsteadOfMoving()
    {
        var field = new Field("hello world");
        field.Press(KeyboardKey.Home);
        for (var i = 0; i < 5; i++)
        {
            field.Press(KeyboardKey.Right, shift: true);
        }

        // Collapse to the left edge, then delete forward: the 'h' goes, nothing else.
        field.Press(KeyboardKey.Left);
        field.Press(KeyboardKey.Delete);

        Assert.Equal("ello world", field.Text);
    }

    [Fact]
    public void ControlArrowsMoveByWord()
    {
        var field = new Field("hello brave world");
        field.Press(KeyboardKey.Home);

        field.Press(KeyboardKey.Right, control: true);
        field.Press(KeyboardKey.Backspace, control: true);

        Assert.Equal("brave world", field.Text);
    }

    [Fact]
    public void ControlShiftArrowSelectsAWord()
    {
        var field = new Field("hello world");
        field.Press(KeyboardKey.Home);

        field.Press(KeyboardKey.Right, shift: true, control: true);
        field.Type("bye ");

        Assert.Equal("bye world", field.Text);
    }

    [Fact]
    public void ControlShiftArrowSelectsAJapaneseDictionaryWord()
    {
        var field = new Field("今日は晴れです");
        field.Press(KeyboardKey.Home);

        field.Press(KeyboardKey.Right, shift: true, control: true);
        field.Type("明日");

        Assert.Equal("明日は晴れです", field.Text);
    }

    [Fact]
    public void BackspaceRemovesAnEntireDecomposedHangulSyllable()
    {
        var field = new Field("\u1112\u1161\u11AB\u1100\u1173\u11AF");
        field.Press(KeyboardKey.End);
        field.Press(KeyboardKey.Backspace);

        Assert.Equal("\u1112\u1161\u11AB", field.Text);
    }

    [Fact]
    public void ShiftLeftSelectsTheFirstHebrewCharacterFromTheVisualRightEdge()
    {
        var field = new Field("אבג");
        field.Press(KeyboardKey.Home);
        field.Press(KeyboardKey.Left, shift: true);
        field.Type("ד");

        Assert.Equal("דבג", field.Text);
    }

    [Fact]
    public void RightArrowCrossesTheMixedDirectionBoundary()
    {
        var field = new Field("abc אבג def");
        field.Press(KeyboardKey.Home);
        for (var i = 0; i < 5; i++)
        {
            field.Press(KeyboardKey.Right);
        }

        field.Type("X");

        Assert.Equal("abc אבXג def", field.Text);
    }

    [Fact]
    public void LeftArrowReturnsAcrossTheMixedDirectionBoundary()
    {
        var field = new Field("abc אבג def");
        field.Press(KeyboardKey.Home);
        for (var i = 0; i < 5; i++)
        {
            field.Press(KeyboardKey.Right);
        }

        field.Press(KeyboardKey.Left);
        field.Type("X");

        Assert.Equal("abc Xאבג def", field.Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShiftArrowSelectsTheVisualCharacterAtADirectionBoundary(bool multiline)
    {
        var suffix = multiline ? "\nlast" : "";
        var field = new Field("abc אבג def" + suffix, multiline);
        field.Press(KeyboardKey.Home);
        for (var i = 0; i < 4; i++)
        {
            field.Press(KeyboardKey.Right);
        }

        field.Press(KeyboardKey.Right, shift: true);
        field.Type("X");

        Assert.Equal("abc אבX def" + suffix, field.Text);
    }

    [Fact]
    public void ControlArrowMovesAcrossTheNextVisualWord()
    {
        var field = new Field("abc אבג def");
        field.Press(KeyboardKey.Home);
        field.Press(KeyboardKey.Right, control: true);
        field.Press(KeyboardKey.Right, control: true);
        field.Press(KeyboardKey.Left);
        field.Type("X");

        Assert.Equal("abc אXבג def", field.Text);
    }

    [Fact]
    public void ControlShiftArrowSelectsTheNextVisualWord()
    {
        var field = new Field("abc אבג def");
        field.Press(KeyboardKey.Home);
        field.Press(KeyboardKey.Right, control: true);
        field.Press(KeyboardKey.Right, shift: true, control: true);
        field.Type("X");

        Assert.Equal("abc X def", field.Text);
    }

    [Fact]
    public void UpAndDownKeepTheVisualColumnInAnRtlTextArea()
    {
        var field = new Field("אב\nאב", multiline: true);
        field.Press(KeyboardKey.Home, control: true);
        field.Press(KeyboardKey.Left);
        field.Press(KeyboardKey.Down);
        field.Type("ג");
        field.Press(KeyboardKey.Up);
        field.Type("ד");

        Assert.Equal("אדב\nאגב", field.Text);
    }

    [Fact]
    public void ThePassedValueWinsWhenItChangesUnderneathTheField()
    {
        // The inspector moving to another node must not leave the previous node's name on screen.
        var field = new Field("first");
        Assert.Equal("first", field.Text);

        field.SetExternal("second");
        field.Frame();

        Assert.Equal("second", field.Text);
    }

    [Fact]
    public void ConsecutiveEditsKeepTheCaretInTheMiddle()
    {
        var field = new Field("hello");
        field.Press(KeyboardKey.Home);
        field.Press(KeyboardKey.Right);
        field.Press(KeyboardKey.Right);

        field.Type("X");
        field.Type("Y");

        Assert.Equal("heXYllo", field.Text);
    }

    [Fact]
    public void DoubleClickSelectsAWordAndThirdClickSelectsAll()
    {
        var field = new Field("hello world");

        // The constructor's focus click is the first click in this run.
        field.Frame(mouse: new Vector2(20, 15));
        field.Frame(mouse: new Vector2(20, 15), pressed: true);
        field.Type("bye");
        Assert.Equal("bye world", field.Text);

        field.Frame(mouse: new Vector2(20, 15), pressed: true);
        field.Type("all");
        Assert.Equal("all", field.Text);
    }

    [Fact]
    public void DisabledFieldNeverGainsFocusAndIgnoresTyping()
    {
        using var surface = SKSurface.Create(new SKImageInfo(300, 60));
        var input = Substitute.For<IInputHandler>();
        var gui = new TestableGui { Input = input };
        gui.SetScreenRect(300, 60);
        var text = "locked";
        var id = $"field/{Guid.NewGuid():N}";

        void Frame(Vector2 mouse, bool pressed = false, string typed = "")
        {
            input.MousePosition.Returns(mouse);
            input.PrevMousePosition.Returns(mouse);
            input.IsMouseButtonPressed(MouseButton.Left).Returns(pressed);
            input.IsMouseButtonDown(MouseButton.Left).Returns(pressed);
            input.GetTypedCharacters().Returns(typed);
            input.GetClipboardText().Returns(string.Empty);
            input.IsKeyPressed(Arg.Any<KeyboardKey>()).Returns(false);
            input.IsKeyDown(Arg.Any<KeyboardKey>()).Returns(false);

            void Draw() => gui.TextInput(ref text, enabled: false, id: id).Width(280).Height(24);

            gui.Time.Update(0.016);
            gui.SetStage(Pass.Pass1Build);
            gui.BeginFrame(surface.Canvas, TestFont);
            Draw();
            gui.CalculateLayout();
            gui.SetStage(Pass.Pass2Render);
            Draw();
            gui.Render();
            gui.EndFrame();
        }

        Frame(new Vector2(150, 15), pressed: true);
        Frame(new Vector2(150, 15), typed: "XYZ");

        Assert.Equal("locked", text);
    }

    /// <summary>Ctrl+Z takes back a word at a time, and Ctrl+Shift+Z or Ctrl+Y bring it back.</summary>
    [Fact]
    public void ControlZUndoesTypedWordsAndRedoBringsThemBack()
    {
        var field = new Field("");
        foreach (var letter in "fix it")
        {
            field.Frame(typed: letter.ToString());
        }

        field.Frame(press: KeyboardKey.Z, control: true);
        Assert.Equal("fix ", field.Text);
        field.Frame(press: KeyboardKey.Z, control: true);
        Assert.Equal("", field.Text);
        field.Frame(press: KeyboardKey.Z, control: true);
        Assert.Equal("", field.Text);

        field.Frame(press: KeyboardKey.Z, control: true, shift: true);
        field.Frame(press: KeyboardKey.Y, control: true);
        Assert.Equal("fix it", field.Text);
    }

    /// <summary>Replacing the selection is one step that also brings the selection back; a new edit ends redo.</summary>
    [Fact]
    public void UndoRestoresAReplacedSelection()
    {
        var field = new Field("whole message");
        field.Frame(press: KeyboardKey.A, control: true);
        field.Frame(typed: "x");
        Assert.Equal("x", field.Text);

        field.Frame(press: KeyboardKey.Z, control: true);
        Assert.Equal("whole message", field.Text);
        field.Frame(typed: "y");
        Assert.Equal("y", field.Text);
        field.Frame(press: KeyboardKey.Y, control: true);
        Assert.Equal("y", field.Text);
    }

    /// <summary>A value the caller replaced is not undone into the field.</summary>
    [Fact]
    public void AnExternalValueForgetsTheUndoSteps()
    {
        var field = new Field("");
        field.Frame(typed: "a");
        field.SetExternal("other");
        field.Frame();
        field.Frame(press: KeyboardKey.Z, control: true);
        Assert.Equal("other", field.Text);
    }
}
