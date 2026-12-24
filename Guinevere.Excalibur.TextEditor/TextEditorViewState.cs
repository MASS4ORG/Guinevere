namespace Guinevere;

/// <summary>What the editor control remembers between frames that is not part of the editing state.</summary>
sealed class TextEditorViewState
{
    TextEditorColors _colors;
    long _colorsFrame = -1;

    /// <summary>Bounded long-line metrics retained independently of the shared text-layout cache.</summary>
    internal EditorLineCache Lines { get; } = new();

    /// <summary>The rows of the visible lines, kept while the text and the wrap width stay the same.</summary>
    internal EditorRows Rows { get; } = new();

    /// <summary>Height of a row as last drawn.</summary>
    internal float LineHeight;

    /// <summary>
    /// Moves an offset by rows while lines wrap, aiming for a column or the offset's own when negative; null while
    /// every line has one row.
    /// </summary>
    internal Func<int, int, int, (int Offset, int Column)>? MoveByRows;

    /// <summary>The semantic token styles resolved this frame.</summary>
    internal SemanticStyles Semantic { get; } = new();

    /// <summary>How many times the colors were read from the sheets, so tests can check it is once per frame.</summary>
    internal int ColorReads { get; private set; }

    /// <summary>
    /// The editor's colors, read from the sheets for the current node on the first call of a frame and reused by the
    /// build and render passes and every line, glyph and overlay drawn in between.
    /// </summary>
    internal TextEditorColors ColorsFor(Gui gui)
    {
        if (_colorsFrame != gui.FrameNumber)
        {
            _colors = TextEditorColors.Read(gui);
            _colorsFrame = gui.FrameNumber;
            Semantic.Clear();
            ColorReads++;
        }

        return _colors;
    }

    /// <summary>The resolved gutter columns, drawn and hit-tested by the same geometry.</summary>
    internal ColumnBand Gutter { get; } = new();

    /// <summary>What each gutter column shows, in band order.</summary>
    internal GutterColumn[] GutterKinds { get; } = new GutterColumn[3];

    /// <summary>The column specs the band is resolved from, reused so a re-resolve allocates nothing.</summary>
    internal ColumnSpec[] GutterSpecs { get; } = new ColumnSpec[3];

    /// <summary>The inputs the gutter band was last resolved for: enabled columns, digit count and metrics.</summary>
    internal (int Mask, int Digits, float DigitWidth, float LineHeight) GutterKey = (-1, 0, 0f, 0f);

    /// <summary>Seconds since the caret last changed visibility.</summary>
    internal double BlinkTimer;

    /// <summary>Whether the caret is in its visible half of the blink.</summary>
    internal bool CaretVisible = true;

    /// <summary>Whether the pointer is dragging out a selection.</summary>
    internal bool Selecting;

    /// <summary>Document line, rendered x and document version fixed when a rectangular drag starts.</summary>
    internal (int Line, float X, int Version)? BoxAnchor;

    /// <summary>Whether the pointer is dragging the scrollbar thumb, and where on the thumb it grabbed.</summary>
    internal float? ThumbGrab;

    /// <summary>Where on the horizontal scrollbar's thumb the pointer grabbed it, or null.</summary>
    internal float? ThumbGrabX;

    /// <summary>The primary caret's rectangle relative to the editor node, for popups.</summary>
    internal Rect CaretRect;

    /// <summary>Where the pointer last moved, and when, for hover delays.</summary>
    internal Rect Inner;
    internal Vector2 PointerAt = new(float.NaN);

    /// <summary>Clock time of the last pointer move.</summary>
    internal double PointerMovedAt;

    /// <summary>The widest line drawn, so horizontal scrolling has an extent.</summary>
    internal float WidestLine;

    /// <summary>Whether the completion list is drawn this frame; fixed in the build pass so both passes agree.</summary>
    internal bool ShowCompletion;

    /// <summary>The completion items drawn this frame.</summary>
    internal IReadOnlyList<CompletionItem> CompletionItems = [];

    /// <summary>The highlighted completion drawn this frame.</summary>
    internal int CompletionSelected;

    /// <summary>The documentation drawn beside the completion list this frame, or null; fixed in the build pass.</summary>
    internal string? CompletionDoc;

    /// <summary>The signature help drawn this frame, and the signature and parameter shown; fixed in the build pass.</summary>
    internal (SignatureHelpSession? Session, int Signature, int Parameter) Signature;

    /// <summary>The code actions listed this frame, or null when the list is closed; fixed in the build pass.</summary>
    internal IReadOnlyList<CodeActionItem>? Actions;

    /// <summary>The highlighted code action drawn this frame.</summary>
    internal int ActionSelected;

    /// <summary>The rename box drawn this frame, or null; fixed in the build pass.</summary>
    internal RenameSession? Rename;

    /// <summary>The id of the rename box whose field was last given focus, so each box takes focus once.</summary>
    internal int RenameFocusedFor;

    /// <summary>Whether the rename field has held focus, so losing it later cancels the rename.</summary>
    internal bool RenameHadFocus;

    /// <summary>The word under the pointer while Ctrl is held and a host listens for navigation, drawn as a link.</summary>
    internal (int Start, int End)? Link;

    /// <summary>Whether the hover box is drawn this frame; fixed in the build pass.</summary>
    internal string? HoverText;

    /// <summary>Where the hover box is drawn, relative to the editor node.</summary>
    internal Vector2 HoverAt;

    /// <summary>Whether the find bar is drawn this frame; fixed in the build pass.</summary>
    internal bool ShowFind;

    /// <summary>Whether the find bar shows its replace field this frame.</summary>
    internal bool ShowReplace;

    /// <summary>Set when the find bar opens, so its query field takes focus.</summary>
    internal bool FocusFind;

    /// <summary>The bracket pair at the primary caret, cached per version and caret.</summary>
    internal (int Version, int Caret, (int Open, int Close)? Pair) Brackets = (-1, -1, null);
}
