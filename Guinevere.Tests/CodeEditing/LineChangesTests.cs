using Guinevere.Tests.Mocks;
using static Guinevere.Tests.CodeEditing.EditorTestText;

namespace Guinevere.Tests.CodeEditing;

/// <summary>The marks of changed lines, how they follow edits, and the lines of a comparison.</summary>
public sealed class LineChangesTests : IDisposable
{
    static readonly TextEditorOptions Plain = new() { FontSize = 14, HighlightCurrentLine = false };

    readonly FrameHarness _harness = new(600, 400);

    public void Dispose() => _harness.Dispose();

    static string Lines(int count) => string.Join("\n", Enumerable.Range(0, count).Select(static i => $"line {i}"));

    /// <summary>Draws a frame and reads the pixel at a distance from the left edge and a row position.</summary>
    SKColor Pixel(TextEditorState state, TextEditorOptions options, float x, float row)
    {
        var at = default(Vector2);
        _harness.Frame(gui =>
        {
            var node = gui.TextEditor(state, options, 600, 400).Node;
            if (gui.Pass == Pass.Pass2Render)
            {
                using (node.Enter())
                {
                    var view = new TextEditorView(gui, state, options, node);
                    view.Measure();
                    at = new Vector2(node.InnerRect.X + x, node.InnerRect.Y + row * view.LineHeight);
                }
            }
        });
        using var image = _harness.Snapshot();
        using var pixmap = image.PeekPixels();
        return pixmap.GetPixelColor((int)at.X, (int)at.Y);
    }

    static bool IsGreen(SKColor color) => color.Green > color.Red + 10 && color.Green > color.Blue + 10;

    static bool IsRed(SKColor color) => color.Red > color.Green + 10 && color.Red > color.Blue + 10;

    [Fact]
    public void SettingKeepsOnlyRealRunsSortedByLine()
    {
        var changes = new LineChanges();

        changes.Set([
            new LineChange(7, 0, LineChangeKind.Removed), new LineChange(1, 2, LineChangeKind.Added),
            new LineChange(3, 1, LineChangeKind.None), new LineChange(-1, 1, LineChangeKind.Added),
        ]);

        Assert.Equal([new LineChange(1, 2, LineChangeKind.Added), new LineChange(7, 0, LineChangeKind.Removed)],
            changes.All);
    }

    [Fact]
    public void RunsFollowInsertedAndRemovedLines()
    {
        var state = Editor("line 0|\n" + Lines(9));
        state.Changes.Set([
            new LineChange(0, 1, LineChangeKind.Modified), new LineChange(4, 2, LineChangeKind.Added),
            new LineChange(8, 0, LineChangeKind.Removed),
        ]);

        state.Type("\n");

        Assert.Equal([
            new LineChange(0, 2, LineChangeKind.Modified), new LineChange(5, 2, LineChangeKind.Added),
            new LineChange(9, 0, LineChangeKind.Removed),
        ], state.Changes.All);
    }

    [Fact]
    public void ARunWhoseLinesAreDeletedDisappears()
    {
        var state = Editor("a«\nb\nc\nd»\ne\nf");
        state.Changes.Set([new LineChange(2, 1, LineChangeKind.Added), new LineChange(4, 1, LineChangeKind.Added)]);

        Assert.True(state.Execute("deleteLeft"));

        Assert.Equal([new LineChange(1, 1, LineChangeKind.Added)], state.Changes.All);
    }

    [Fact]
    public void ReplacingTheTextClearsTheRuns()
    {
        var state = Editor(Lines(4));
        state.Changes.Set([new LineChange(2, 1, LineChangeKind.Added)]);

        state.Text = "fresh";

        Assert.Empty(state.Changes.All);
    }

    [Fact]
    public void AChangedRunDrawsABarAndRemovedLinesAWedge()
    {
        var state = Editor("|" + Lines(10));
        state.Changes.Set([new LineChange(1, 2, LineChangeKind.Added), new LineChange(6, 0, LineChangeKind.Removed)]);

        Assert.True(IsGreen(Pixel(state, Plain, 1f, 1.5f)));
        Assert.True(IsGreen(Pixel(state, Plain, 1f, 2.5f)));
        Assert.False(IsGreen(Pixel(state, Plain, 1f, 3.5f)));
        Assert.True(IsRed(Pixel(state, Plain, 1f, 6f)));
    }

    [Fact]
    public void ARemovalAfterTheLastLineIsMarkedBelowIt()
    {
        var state = Editor("|" + Lines(3));
        state.Changes.Set([new LineChange(3, 0, LineChangeKind.Removed)]);

        Assert.True(IsRed(Pixel(state, Plain, 1f, 3f)));
    }

    [Fact]
    public void ABarCoversTheFoldHidingItsLines()
    {
        var state = Editor("|" + Lines(10), new LanguageServices());
        state.Fold([new FoldingRange(2, 5)]);
        state.Changes.Set([new LineChange(4, 1, LineChangeKind.Added)]);

        Assert.True(state.IsFolded(2));
        Assert.True(IsGreen(Pixel(state, Plain, 1f, 2.5f)));
        Assert.False(IsGreen(Pixel(state, Plain, 1f, 4.5f)));
    }

    [Fact]
    public void AComparisonTintsItsLinesAndWordsAndHatchesTheGap()
    {
        var state = Editor("|same\nadded word\nsame");
        state.Gaps = [new LineGap(2, 2)];
        var options = Plain with
        {
            LineAppearance = static line => line == 1
                ? new LineAppearance(9, LineChangeKind.Added, Words: [(0, 5)]) : new LineAppearance(line),
        };

        var line = Pixel(state, options, 400f, 1.5f);
        var word = Pixel(state, options, 60f, 1.05f);
        var plain = Pixel(state, options, 400f, 4.5f);
        var filler = Enumerable.Range(0, 9).Select(i => Pixel(state, options, 400f + i, 3f)).ToList();

        Assert.True(IsGreen(line), line.ToString());
        Assert.False(IsGreen(plain), plain.ToString());
        Assert.Contains(filler, color => color != plain);
        Assert.Contains(plain, filler);
        Assert.True(word.Green > line.Green, $"{word} {line}");
    }

    [Fact]
    public void FoldingChosenRegionsReplacesTheOnesBefore()
    {
        var state = Editor(Lines(20));
        state.Fold([new FoldingRange(1, 4)]);

        state.Fold([new FoldingRange(8, 12)]);

        Assert.False(state.IsFolded(1));
        Assert.True(state.IsFolded(8));
        Assert.True(state.ToggleFold(8));
        Assert.False(state.IsFolded(8));
        Assert.Equal([new FoldingRange(8, 12)], state.FoldingRanges);
    }
}
