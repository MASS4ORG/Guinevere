namespace Guinevere;

public static partial class EditorCommands
{
    static void RegisterLines()
    {
        Register("deleteLines", Editing(DeleteLines));
        Register("copyLinesDown", Editing(static state => CopyLines(state, down: true)));
        Register("copyLinesUp", Editing(static state => CopyLines(state, down: false)));
        Register("moveLinesUp", Editing(static state => MoveLines(state, up: true)));
        Register("moveLinesDown", Editing(static state => MoveLines(state, up: false)));
        Register("toggleLineComment", Editing(ToggleLineComment));
    }

    static void DeleteLines(TextEditorState state)
    {
        var buffer = state.Document.Buffer;
        var edits = new List<TextEdit>();
        foreach (var (first, last) in SelectedLineBlocks(state))
        {
            var start = buffer.LineStart(first);
            var end = LineEndWithBreak(buffer, last);
            if (end == buffer.Length && first > 0)
            {
                start--;
            }

            edits.Add(new TextEdit(start, end - start, ""));
        }

        ApplyMapped(state, edits);
    }

    /// <summary>
    /// Duplicates each block of selected lines below itself. Copying down moves the selections onto the copy;
    /// copying up leaves them on the original, which is now the upper of the two.
    /// </summary>
    static void CopyLines(TextEditorState state, bool down)
    {
        var document = state.Document;
        var buffer = document.Buffer;
        var edits = new List<TextEdit>();
        var after = new List<TextSelection>();
        var shift = 0;
        var selection = 0;
        foreach (var (first, last) in SelectedLineBlocks(state))
        {
            var start = buffer.LineStart(first);
            var end = buffer.LineStart(last) + buffer.LineLength(last);
            var copy = "\n" + buffer.GetText(start, end - start);
            edits.Add(new TextEdit(end, 0, copy));
            var move = shift + (down ? copy.Length : 0);
            for (; selection < document.Selections.Count && buffer.LineOf(document.Selections[selection].Start) <= last;
                 selection++)
            {
                var current = document.Selections[selection];
                after.Add(new TextSelection(current.Anchor + move, current.Caret + move));
            }

            shift += copy.Length;
        }

        document.Apply(edits, after, EditKind.Other, document.PrimaryIndex);
    }

    static int BlockLength(ITextBuffer buffer, (int First, int Last) block) =>
        buffer.LineStart(block.Last) + buffer.LineLength(block.Last) - buffer.LineStart(block.First);

    /// <summary>Adds the swap of one block with its neighbouring line, and where the block's text lands afterwards.</summary>
    static void PlanBlockMove(ITextBuffer buffer, bool up, (int First, int Last) block, List<TextEdit> edits,
        List<(int Start, int End, int Shift)> moves)
    {
        var (first, last) = block;
        var other = up ? first - 1 : last + 1;
        var blockStart = buffer.LineStart(first);
        var blockText = buffer.GetText(blockStart, BlockLength(buffer, (first, last)));
        var otherText = buffer.Line(other);
        var start = buffer.LineStart(Math.Min(first, other));
        var end = buffer.LineStart(Math.Max(last, other)) + buffer.LineLength(Math.Max(last, other));
        edits.Add(new TextEdit(start, end - start, up ? blockText + "\n" + otherText : otherText + "\n" + blockText));
        moves.Add((blockStart, blockStart + blockText.Length, up ? -(otherText.Length + 1) : otherText.Length + 1));
    }

    /// <summary>Swaps each block of selected lines with the line above or below it, carrying the selections.</summary>
    static void MoveLines(TextEditorState state, bool up)
    {
        var document = state.Document;
        var buffer = document.Buffer;
        var blocks = SelectedLineBlocks(state);
        if ((up && blocks[0].First == 0) || (!up && blocks[^1].Last == buffer.LineCount - 1))
        {
            return;
        }

        var edits = new List<TextEdit>();
        var moves = new List<(int Start, int End, int Shift)>();
        foreach (var block in blocks)
        {
            PlanBlockMove(buffer, up, block, edits, moves);
        }

        int MoveOffset(int offset)
        {
            foreach (var (start, end, shift) in moves)
            {
                if (offset >= start && offset <= end)
                {
                    return offset + shift;
                }
            }

            return offset;
        }

        var after = document.Selections.Select(selection =>
            new TextSelection(MoveOffset(selection.Anchor), MoveOffset(selection.Caret))).ToList();
        document.Apply(edits, after, EditKind.Other, document.PrimaryIndex);
    }

    /// <summary>
    /// Comments out the selected lines with the language's line comment, or removes it when every non-blank line
    /// already has it. Markers are aligned at the smallest indentation of the block.
    /// </summary>
    static void ToggleLineComment(TextEditorState state)
    {
        if (state.Language.LineComment is not { Length: > 0 } marker)
        {
            return;
        }

        var buffer = state.Document.Buffer;
        var edits = new List<TextEdit>();
        foreach (var (first, last) in SelectedLineBlocks(state))
        {
            var lines = Enumerable.Range(first, last - first + 1)
                .Select(line => (Line: line, Text: buffer.Line(line)))
                .Where(line => !string.IsNullOrWhiteSpace(line.Text) || first == last).ToList();
            var commented = lines.All(line => line.Text.TrimStart().StartsWith(marker, StringComparison.Ordinal));
            var column = BlockColumn(lines);
            foreach (var (line, text) in lines)
            {
                edits.Add(commented ? UncommentLine(buffer, line, text, marker) : CommentLine(buffer, line, text, marker, column));
            }
        }

        ApplyMapped(state, edits);
    }

    /// <summary>The smallest indentation among the block's lines, or zero for an empty block.</summary>
    static int BlockColumn(List<(int Line, string Text)> lines) =>
        lines.Count == 0 ? 0 : lines.Min(static line => TextNavigation.Indentation(line.Text).Length);

    static TextEdit UncommentLine(ITextBuffer buffer, int line, string text, string marker)
    {
        var at = text.IndexOf(marker, StringComparison.Ordinal);
        return new TextEdit(buffer.LineStart(line) + at, MarkerLength(text, at, marker), "");
    }

    // The marker takes one following space with it when there is one.
    static int MarkerLength(string text, int at, string marker) =>
        marker.Length + (at + marker.Length < text.Length && text[at + marker.Length] == ' ' ? 1 : 0);

    static TextEdit CommentLine(ITextBuffer buffer, int line, string text, string marker, int column) =>
        new(buffer.LineStart(line) + Math.Min(column, text.Length), 0, marker + " ");
}
