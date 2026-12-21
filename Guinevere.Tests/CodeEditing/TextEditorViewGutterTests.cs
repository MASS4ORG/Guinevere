using Guinevere.Tests.Mocks;
using static Guinevere.Tests.CodeEditing.EditorTestText;

namespace Guinevere.Tests.CodeEditing;

/// <summary>The editor gutter as pinned columns: its width, breakpoints and which column a press lands in.</summary>
public sealed class TextEditorViewGutterTests : IDisposable
{
    readonly FrameHarness _harness = new(600, 400);

    static readonly TextEditorOptions Plain = new() { FontSize = 14 };
    static readonly TextEditorOptions WithBreakpoints = Plain with { Breakpoints = true };

    public void Dispose() => _harness.Dispose();

    void Frame(TextEditorState state, TextEditorOptions options) =>
        _harness.Frame(gui => gui.TextEditor(state, options, 600, 400));

    /// <summary>The gutter's width, the row height, the inner left edge and the top of a line, from a real frame.</summary>
    (float Gutter, float Row, float Left, float Top) Measure(TextEditorState state, TextEditorOptions options,
        int line = 0)
    {
        var result = (0f, 0f, 0f, 0f);
        _harness.Frame(gui =>
        {
            var node = gui.TextEditor(state, options, 600, 400).Node;
            if (gui.Pass == Pass.Pass2Render)
            {
                using (node.Enter())
                {
                    var view = new TextEditorView(gui, state, options, node);
                    view.Measure();
                    var top = view.CaretRect(state.Document.Buffer.LineStart(line))!.Value.Y;
                    result = (view.GutterWidth, view.LineHeight, node.InnerRect.X, top);
                }
            }
        });
        return result;
    }

    void Click(TextEditorState state, TextEditorOptions options, Vector2 at)
    {
        _harness.Input.MoveTo(at);
        _harness.Input.PressButton();
        Frame(state, options);
        _harness.Input.ReleaseButton();
        Frame(state, options);
    }

    static string Lines(int count) => string.Join("\n", Enumerable.Range(0, count).Select(static i => $"line {i}"));

    [Fact]
    public void TheDefaultGutterIsThreeDigitsAndAFoldColumnWide()
    {
        var state = Editor(Lines(5));
        Frame(state, Plain);
        var spacer = Measure(state, Plain with { LineNumbers = false, FoldMarkers = false }).Gutter;

        var (width, row, _, _) = Measure(state, Plain);

        Assert.Equal(spacer * 3f + row, width, 0.01f);
    }

    [Fact]
    public void BreakpointsAddAColumnOfOneRowHeight()
    {
        var state = Editor(Lines(5));
        Frame(state, Plain);
        var plain = Measure(state, Plain);

        var with = Measure(state, WithBreakpoints);

        Assert.Equal(plain.Gutter + plain.Row, with.Gutter, 0.01f);
    }

    [Fact]
    public void ThePlainGutterWidthFollowsTheDigitCount()
    {
        var small = Editor(Lines(5));
        var large = Editor(Lines(1500));
        Frame(small, Plain);
        Frame(large, Plain);

        var narrow = Measure(small, Plain).Gutter;
        var wide = Measure(large, Plain).Gutter;
        var digit = Measure(small, Plain with { LineNumbers = false, FoldMarkers = false }).Gutter;

        Assert.Equal(narrow + digit, wide, 0.01f);
    }

    [Fact]
    public void PressingTheBreakpointColumnTogglesTheLineWithoutMovingTheCaret()
    {
        var state = Editor("|" + Lines(5));
        Frame(state, WithBreakpoints);
        var (_, row, left, top) = Measure(state, WithBreakpoints, 2);
        var at = new Vector2(left + row * 0.5f, top + row * 0.5f);

        Click(state, WithBreakpoints, at);

        Assert.True(state.Breakpoints.Contains(2));
        Assert.Equal(1, state.Breakpoints.Count);
        Assert.Equal(0, state.Document.Primary.Caret);
        Assert.True(state.Document.Primary.IsEmpty);

        Click(state, WithBreakpoints, at);
        Assert.Equal(0, state.Breakpoints.Count);
    }

    [Fact]
    public void ASecondaryPressOnTheBreakpointColumnAsksForTheLinesMenuWithoutTogglingIt()
    {
        var state = Editor("|" + Lines(5));
        var requested = new List<int>();
        state.GutterMenuRequested += requested.Add;
        Frame(state, WithBreakpoints);
        var (_, row, left, top) = Measure(state, WithBreakpoints, 3);

        _harness.Click(gui => gui.TextEditor(state, WithBreakpoints, 600, 400), new Vector2(left + row * 0.5f, top + row * 0.5f),
            MouseButton.Right);

        Assert.Equal([3], requested);
        Assert.Equal(0, state.Breakpoints.Count);
    }

    [Fact]
    public void ASecondaryPressOnTheTextOrTheNumbersAsksForNoMenu()
    {
        var state = Editor("|" + Lines(5));
        var requested = new List<int>();
        state.GutterMenuRequested += requested.Add;
        Frame(state, WithBreakpoints);
        var (gutter, row, left, top) = Measure(state, WithBreakpoints, 1);

        _harness.Click(gui => gui.TextEditor(state, WithBreakpoints, 600, 400), new Vector2(left + row + 4f, top + row * 0.5f),
            MouseButton.Right);
        _harness.Click(gui => gui.TextEditor(state, WithBreakpoints, 600, 400), new Vector2(left + gutter + 20f, top + row * 0.5f),
            MouseButton.Right);

        Assert.Empty(requested);
    }

    [Fact]
    public void ALogpointDrawsADiamondInTheConditionalColor()
    {
        var state = Editor("|" + Lines(3));
        state.Decorations.Set(1, LineDecorationKinds.BreakpointLogpoint);
        Frame(state, WithBreakpoints);
        var (_, row, left, top) = Measure(state, WithBreakpoints, 1);

        using var image = _harness.Snapshot();
        using var pixmap = image.PeekPixels();
        var color = pixmap.GetPixelColor((int)(left + row * 0.5f), (int)(top + row * 0.5f));

        Assert.True(color.Red > 200 && color.Green is > 120 and < 200 && color.Blue < 60, color.ToString());
    }

    [Fact]
    public void PressingBelowTheLastRowDoesNotToggleABreakpoint()
    {
        var state = Editor("|" + Lines(2));
        Frame(state, WithBreakpoints);
        var (_, row, left, _) = Measure(state, WithBreakpoints);

        Click(state, WithBreakpoints, new Vector2(left + row * 0.5f, 300f));

        Assert.Equal(0, state.Breakpoints.Count);
    }

    [Fact]
    public void PressingTheNumberColumnSelectsTheLine()
    {
        var state = Editor("|" + Lines(5));
        Frame(state, WithBreakpoints);
        var (_, row, left, top) = Measure(state, WithBreakpoints, 1);

        Click(state, WithBreakpoints, new Vector2(left + row + 4f, top + row * 0.5f));

        Assert.Equal("line 0\n«line 1\n»line 2\nline 3\nline 4", Show(state));
        Assert.Equal(0, state.Breakpoints.Count);
    }

    [Fact]
    public void PressingTheFoldColumnFoldsTheRegionAndTheNumbersDoNot()
    {
        var state = Editor("{\n  a\n  b\n}\nend", LanguageServices.ForLanguage("csharp"));
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        while (state.FoldingRanges.Count == 0 && elapsed.Elapsed < TimeSpan.FromSeconds(10))
        {
            _harness.Frame(gui => gui.TextEditor(state, Plain, 600, 400), 0.25);
            Thread.Sleep(5);
        }

        var (gutter, row, left, top) = Measure(state, Plain);

        Click(state, Plain, new Vector2(left + 4f, top + row * 0.5f));
        Assert.False(state.IsFolded(0));

        Click(state, Plain, new Vector2(left + gutter - row * 0.5f, top + row * 0.5f));
        Assert.True(state.IsFolded(0));
    }

    [Fact]
    public void TypingANewlineAboveABreakpointMovesItDown()
    {
        var state = Editor("|" + Lines(4));
        var marker = state.Breakpoints.Add(2);

        state.Type("\n");

        Assert.False(state.Breakpoints.Contains(2));
        Assert.True(state.Breakpoints.TryGet(3, out var moved));
        Assert.Equal(marker.Id, moved.Id);
    }

    [Fact]
    public void ReplacingTheTextClearsTheBreakpoints()
    {
        var state = Editor(Lines(4));
        state.Breakpoints.Add(2);

        state.Text = "fresh";

        Assert.Equal(0, state.Breakpoints.Count);
    }

    [Fact]
    public void BreakpointsDrawInTheSheetsBreakpointColor()
    {
        var state = Editor("|" + Lines(3));
        state.Breakpoints.Add(0);
        Frame(state, WithBreakpoints);
        var (_, row, left, top) = Measure(state, WithBreakpoints);

        using var image = _harness.Snapshot();
        using var pixmap = image.PeekPixels();
        var color = pixmap.GetPixelColor((int)(left + row * 0.5f), (int)(top + row * 0.5f));

        Assert.True(color.Red > 200 && color.Green < 60 && color.Blue < 60, color.ToString());
    }
}
