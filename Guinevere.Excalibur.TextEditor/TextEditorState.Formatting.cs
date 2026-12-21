namespace Guinevere;

public sealed partial class TextEditorState
{
    readonly ProviderRequest<IReadOnlyList<TextEdit>> _format = new();
    string _formatLabel = "Format Document";

    /// <summary>
    /// Asks the formatting provider to format the whole document and applies its edits as one undo step once they
    /// arrive, provided the text did not change meanwhile. Does nothing without a provider or in a read-only editor.
    /// </summary>
    public void FormatDocument() => StartFormat(0, Document.Buffer.Length, "Format Document");

    /// <summary>
    /// Like <see cref="FormatDocument"/> for the primary selection, or for the caret's line when nothing is selected.
    /// </summary>
    public void FormatSelection()
    {
        var buffer = Document.Buffer;
        var selection = Document.Primary;
        var start = selection.IsEmpty ? buffer.LineStart(buffer.LineOf(selection.Caret)) : selection.Start;
        var end = selection.IsEmpty ? start + buffer.LineLength(buffer.LineOf(selection.Caret)) : selection.End;
        StartFormat(start, end - start, "Format Selection");
    }

    void StartFormat(int start, int length, string label)
    {
        if (Language.Formatting is not { } provider || Settings.ReadOnly)
        {
            return;
        }

        var snapshot = new TextSnapshot(Document.Buffer, Document.Version);
        var options = new FormattingOptions(Settings.TabSize, Settings.InsertSpaces);
        _formatLabel = label;
        _format.Start(token => provider.FormatAsync(snapshot, start, length, options, token), snapshot.Version);
    }

    void TakeFormatResult()
    {
        if (!_format.TryTake(out var edits) || _format.Version != Document.Version)
        {
            return;
        }

        var length = Document.Buffer.Length;
        ApplyEdits([.. edits.Where(edit => edit.Start >= 0 && edit.Length >= 0 && edit.End <= length)], _formatLabel);
    }
}
