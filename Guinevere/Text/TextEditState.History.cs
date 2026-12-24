namespace Guinevere;

/// <summary>The undo steps of the field.</summary>
public sealed partial class TextEditState
{
    // shortcut: a step holds the whole text, store edits instead when fields hold documents.
    const int UndoLimit = 200;

    readonly List<EditStep> _undo = [];
    readonly List<EditStep> _redo = [];
    (int Caret, int Direction)? _lastEdit;

    /// <summary>What the field held at one moment.</summary>
    internal readonly record struct EditStep(string Text, int Caret, int Anchor);

    /// <summary>Whether there is an edit to undo.</summary>
    [PublicAPI]
    public bool CanUndo => _undo.Count > 0;

    /// <summary>Whether there is an undone edit to redo.</summary>
    [PublicAPI]
    public bool CanRedo => _redo.Count > 0;

    /// <summary>Takes back the latest edit; a typed word counts as one.</summary>
    /// <returns>True when there was one.</returns>
    public bool Undo() => Step(_undo, _redo);

    /// <summary>Applies the edit that was undone last again.</summary>
    /// <returns>True when there was one.</returns>
    public bool Redo() => Step(_redo, _undo);

    internal EditStep CaptureEdit() => new(Text, CursorPosition, SelectionAnchor);

    /// <summary>Makes an undo step of what changed since a capture, or extends the latest one with it.</summary>
    internal void RecordEdit(EditStep before)
    {
        if (string.Equals(before.Text, Text, StringComparison.Ordinal))
        {
            return;
        }

        var direction = Text.Length - before.Text.Length;
        var single = Math.Abs(direction) == 1 && before.Caret == before.Anchor;
        var startsWord = direction == 1 && CursorPosition > 1 && !char.IsWhiteSpace(Text[CursorPosition - 1])
                         && char.IsWhiteSpace(Text[CursorPosition - 2]);
        if (!single || startsWord || _lastEdit != (before.Caret, direction))
        {
            _undo.Add(before);
            if (_undo.Count > UndoLimit)
            {
                _undo.RemoveAt(0);
            }
        }

        _redo.Clear();
        _lastEdit = single ? (CursorPosition, direction) : null;
    }

    void ClearHistory()
    {
        _undo.Clear();
        _redo.Clear();
        _lastEdit = null;
    }

    bool Step(List<EditStep> from, List<EditStep> to)
    {
        if (from.Count == 0)
        {
            return false;
        }

        to.Add(CaptureEdit());
        (Text, CursorPosition, SelectionAnchor) = from[^1];
        from.RemoveAt(from.Count - 1);
        _lastEdit = null;
        return true;
    }
}
