using Guinevere.Tests.Mocks;
using static Guinevere.Tests.CodeEditing.EditorTestText;

namespace Guinevere.Tests.CodeEditing;

/// <summary>Wrapped lines, gaps between lines and sideways scrolling, all through one row geometry.</summary>
public sealed class EditorRowsTests : IDisposable
{
    static readonly TextEditorOptions Plain = new() { FontSize = 14 };
    static readonly TextEditorOptions Wrapped = Plain with { WordWrap = true };
    static readonly string LongLine = string.Join(' ', Enumerable.Repeat("word", 60));

    readonly FrameHarness _harness = new(600, 400);
    float _row;
    Rect _inner;

    public void Dispose() => _harness.Dispose();

    void Frame(TextEditorState state, TextEditorOptions options) => CaretAt(state, options, 0);

    /// <summary>Draws a frame and returns where an offset sits, in rows from the top of the editor.</summary>
    Vector2 CaretAt(TextEditorState state, TextEditorOptions options, int offset)
    {
        var at = new Vector2(float.NaN);
        _harness.Frame(gui =>
        {
            var node = gui.TextEditor(state, options, 600, 400).Node;
            if (gui.Pass != Pass.Pass2Render)
            {
                return;
            }

            using (node.Enter())
            {
                var view = new TextEditorView(gui, state, options, node);
                view.Measure();
                (_row, _inner) = (view.LineHeight, node.InnerRect);
                if (view.CaretRect(offset) is { } caret)
                {
                    at = new Vector2(caret.X, (caret.Y - _inner.Y + state.ScrollY) / _row);
                }
            }
        });
        return at;
    }

    void Drag(TextEditorState state, TextEditorOptions options, Vector2 from, Vector2 to)
    {
        _harness.Input.MoveTo(from);
        _harness.Input.PressButton();
        Frame(state, options);
        _harness.Input.MoveTo(to);
        Frame(state, options);
        _harness.Input.ReleaseButton();
        Frame(state, options);
    }

    [Theory]
    [InlineData("    short")]
    [InlineData("short   ")]
    [InlineData("    ")]
    public void WrappingKeepsTheSpacesAtBothEndsOfALine(string line)
    {
        var state = Editor("|" + line);
        for (var offset = 0; offset <= line.Length; offset++)
        {
            Assert.Equal(CaretAt(state, Plain, offset).X, CaretAt(state, Wrapped, offset).X, 0.01f);
        }

        var wide = Editor("|    " + LongLine);
        Assert.Equal(CaretAt(wide, Plain, 4).X, CaretAt(wide, Wrapped, 4).X, 0.01f);
        Assert.True(CaretAt(wide, Wrapped, LongLine.Length).Y > 0.5f);
    }

    [Fact]
    public void AGapMovesTheLinesBelowIt()
    {
        var state = Editor("|a\nb\nc");
        state.Gaps = [new LineGap(1, 3), new LineGap(3, 2)];

        Assert.Equal(0f, CaretAt(state, Plain, 0).Y, 0.01f);
        Assert.Equal(4f, CaretAt(state, Plain, 2).Y, 0.01f);
        Assert.Equal(5f, CaretAt(state, Plain, 4).Y, 0.01f);
        Assert.Equal(4 * _row, state.LineTop(1), 0.01f);
        Assert.Equal(8 * _row, state.LineTop(3), 0.01f);
    }

    [Fact]
    public void AGapFollowsEditsAndKeepsOnePerLine()
    {
        var state = Editor("a|\nb\nc");
        state.Gaps = [new LineGap(2, 1), new LineGap(1, 2), new LineGap(1, 5), new LineGap(0, 0)];
        Assert.Equal([new LineGap(1, 2), new LineGap(2, 1)], state.Gaps);

        state.Type("\n");

        Assert.Equal([new LineGap(2, 2), new LineGap(3, 1)], state.Gaps);
        state.Text = "x";
        Assert.Empty(state.Gaps);
    }

    [Fact]
    public void AGapOfAHiddenLineTakesNoRows()
    {
        var state = Editor("|a\nb\nc\nd");
        state.Fold([new FoldingRange(0, 2)]);
        state.Gaps = [new LineGap(1, 3)];

        Assert.Equal(1f, CaretAt(state, Plain, 6).Y, 0.01f);
    }

    [Fact]
    public void APressInAGapReachesTheLineBelowIt()
    {
        var state = Editor("|aaa\nbbb");
        state.Gaps = [new LineGap(1, 3)];
        var b = CaretAt(state, Plain, 5);

        Drag(state, Plain, new Vector2(b.X, _inner.Y + 2.5f * _row), new Vector2(b.X, _inner.Y + 2.5f * _row));

        Assert.Equal(1, state.Document.Buffer.LineOf(state.Document.Primary.Caret));
    }

    [Fact]
    public void ALongLineWrapsInsideTheEditor()
    {
        var state = Editor("|" + LongLine + "\nnext");

        var end = CaretAt(state, Wrapped, LongLine.Length);
        var next = CaretAt(state, Wrapped, LongLine.Length + 1);

        Assert.True(end.Y > 1.5f, end.ToString());
        Assert.InRange(end.X, _inner.X, _inner.X + _inner.W);
        Assert.Equal(end.Y + 1f, next.Y, 0.01f);
        Assert.Equal(1f, CaretAt(state, Plain, LongLine.Length + 1).Y, 0.01f);
    }

    [Fact]
    public void TheCaretMovesThroughWrappedRowsAndKeepsItsColumn()
    {
        var state = Editor("|" + new string('0', 300) + "\n000000000");
        Frame(state, Wrapped);
        for (var i = 0; i < 7; i++)
        {
            state.Execute("cursorRight");
        }

        var start = CaretAt(state, Wrapped, state.Document.Primary.Caret);
        state.Execute("cursorDown");
        var second = CaretAt(state, Wrapped, state.Document.Primary.Caret);
        Assert.Equal(start.Y + 1f, second.Y, 0.01f);
        Assert.Equal(start.X, second.X, 0.5f);

        while (state.Document.Buffer.LineOf(state.Document.Primary.Caret) == 0)
        {
            state.Execute("cursorDown");
        }

        Assert.Equal(start.X, CaretAt(state, Wrapped, state.Document.Primary.Caret).X, 4f);
        state.Execute("cursorDown");
        Assert.Equal(state.Text.Length, state.Document.Primary.Caret);
        for (var i = 0; i < 20; i++)
        {
            state.Execute("cursorUp");
        }

        Assert.Equal(0, state.Document.Primary.Caret);
    }

    [Fact]
    public void APressPastTheEndOfAWrappedRowStaysOnIt()
    {
        var state = Editor("|" + new string('x', 400));
        var end = CaretAt(state, Wrapped, 0);
        var at = new Vector2(_inner.X + _inner.W - 14f, _inner.Y + 0.5f * _row);

        Drag(state, Wrapped, at, at);

        var caret = CaretAt(state, Wrapped, state.Document.Primary.Caret);
        Assert.Equal(end.Y, caret.Y, 0.01f);
        Assert.True(caret.X > end.X);
    }

    [Fact]
    public void EditingMeasuresOnlyTheChangedLinesAgain()
    {
        var rows = new EditorRows();
        var font = Font.FromFamilyName("monospace");
        var state = Editor("one\ntw|o\nthree\nfour");
        var measured = new List<int>();
        state.Document.Changed += change => rows.Shift(change, state.Document.Buffer);
        Update();
        Assert.Equal([0, 1, 2, 3], measured);

        measured.Clear();
        state.Type("\n");
        Update();
        Assert.Equal([1, 2], measured);
        Assert.Equal(5, rows.Total);

        Assert.True(rows.Correct(1, 3));
        Assert.False(rows.Correct(1, 3));
        Update();
        Assert.Equal((7, 1, 4, 3), (rows.Total, rows.Top(1), rows.Top(2), rows.Height(1)));
        Assert.Equal([0, 1, 1, 1, 2, 3, 4], Enumerable.Range(0, 7).Select(rows.IndexAt));

        measured.Clear();
        Assert.True(state.Execute("undo"));
        Update();
        Assert.Equal([0, 1, 2, 3], measured);
        return;

        void Update() => rows.Update(state.Document.Buffer.LineCount, state.Folds, [], 100f, (font, 14f),
            line =>
            {
                measured.Add(line);
                return 1;
            });
    }

    [Fact]
    public void TheHorizontalThumbScrollsALongLine()
    {
        var state = Editor("|" + LongLine);
        Frame(state, Plain);
        Frame(state, Plain);
        var bottom = _inner.Y + _inner.H - 4f;

        Drag(state, Plain, new Vector2(_inner.X + 60f, bottom), new Vector2(_inner.X + 5_000f, bottom));

        Assert.True(state.ScrollX > 100f, state.ScrollX.ToString());
        var end = CaretAt(state, Plain, LongLine.Length);
        Assert.InRange(end.X, _inner.X, _inner.X + _inner.W);

        Frame(state, Wrapped);
        Assert.Equal(0f, state.ScrollX);
    }

    [Fact]
    public void AShortTextHasNoHorizontalThumb()
    {
        var state = Editor("short|");
        Frame(state, Plain);
        var at = new Vector2(_inner.X + 200f, _inner.Y + _inner.H - 4f);

        Drag(state, Plain, at, at + new Vector2(200f, 0f));

        Assert.Equal(0f, state.ScrollX);
    }

    [Fact]
    public void PressingAChangeMarkReportsItsRun()
    {
        var state = Editor("|a\nb\nc\nd");
        var changed = new LineChange(1, 2, LineChangeKind.Modified);
        state.Changes.Set([changed]);
        var pressed = new List<LineChange>();
        Frame(state, Plain);
        var bar = new Vector2(_inner.X + 1f, _inner.Y + 2.5f * _row);
        Drag(state, Plain, bar, bar);
        Assert.False(state.Document.Primary.IsEmpty);

        state.ChangePressed += pressed.Add;
        Drag(state, Plain, bar, bar);
        Drag(state, Plain, new Vector2(_inner.X + 1f, _inner.Y + 0.5f * _row), Vector2.Zero);

        Assert.Equal([changed], pressed);
    }

    [Fact]
    public void ExcerptsHideTheOtherLinesAndFollowEdits()
    {
        var state = Editor("a\nb\nc\nd\ne\nf\ng\nh\ni\nj|");
        state.Excerpts = [new LineExcerpt(6, 6), new LineExcerpt(2, 3), new LineExcerpt(4, 4)];
        Assert.Equal([new LineExcerpt(2, 4), new LineExcerpt(6, 6)], state.Excerpts);
        Frame(state, Plain);

        Assert.Equal(0f, state.LineTop(2));
        Assert.Equal(3 * _row, state.LineTop(6), 3);
        Assert.Equal(0f, state.LineTop(0));
        Assert.True(float.IsNaN(CaretAt(state, Plain, 0).Y));

        state.ApplyEdits([new TextEdit(0, 0, "new\n")]);
        Assert.Equal([new LineExcerpt(3, 5), new LineExcerpt(7, 7)], state.Excerpts);

        state.ApplyEdits([new TextEdit(state.Document.Buffer.LineStart(3), 0, "x\n")]);
        Assert.Equal([new LineExcerpt(3, 6), new LineExcerpt(8, 8)], state.Excerpts);

        state.GoTo(0, 0);
        Frame(state, Plain);
        Assert.Equal([new LineExcerpt(0, 6), new LineExcerpt(8, 8)], state.Excerpts);
        Assert.Equal(0f, CaretAt(state, Plain, 0).Y);

        state.Excerpts = [];
        Frame(state, Plain);
        Assert.Equal(8 * _row, state.LineTop(8), 3);
    }

    [Fact]
    public void AHostThatScrollsKeepsTheWheelAndTheOffset()
    {
        var options = Plain with { HostScrolls = true };
        var state = Editor("|" + string.Join('\n', Enumerable.Range(0, 100)));
        state.ScrollY = 5_000f;
        Frame(state, options);
        _harness.Input.MoveTo(new Vector2(_inner.X + 100f, _inner.Y + 20f));
        _harness.Input.Scroll(-5);
        Frame(state, options);
        Assert.Equal(5_000f, state.ScrollY);

        state.ScrollY = 0f;
        state.GoTo(50, 0);
        Frame(state, options);
        Assert.InRange(state.ScrollY, 50 * _row - _inner.H, 50 * _row);
    }

    [Fact]
    public void AGapCanShowRemovedLines()
    {
        var state = Editor("|a\nb");
        Frame(state, Plain);
        state.Gaps = [new LineGap(1, 2, ["old one", "old two"])];
        Frame(state, Plain);
        using var image = _harness.Snapshot();
        using var pixels = image.PeekPixels();

        var removed = pixels.GetPixelColor((int)_inner.X + 400, (int)(_inner.Y + 1.5f * _row));

        Assert.True(removed.Red > removed.Green + 10, removed.ToString());
    }
}
