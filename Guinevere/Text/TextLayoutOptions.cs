namespace Guinevere;

/// <summary>How text is broken when a width is supplied.</summary>
public enum TextWrapMode
{
    /// <summary>
    /// Only mandatory Unicode line separators break lines. A line wider than the width is shortened unless
    /// <see cref="TextLayoutOptions.Overflow"/> is set.
    /// </summary>
    None,
    /// <summary>Break at Unicode line-break opportunities. Unbreakable text can exceed the width.</summary>
    Word,
    /// <summary>Break at Unicode text-element boundaries.</summary>
    Character,
    /// <summary>Use Unicode line breaks and split over-wide text at grapheme boundaries.</summary>
    WordThenCharacter
}

/// <summary>Letter case text is drawn in, leaving the source string unchanged.</summary>
public enum TextCase
{
    /// <summary>As written.</summary>
    None,
    /// <summary>Every letter uppercase.</summary>
    Upper,
    /// <summary>Every letter lowercase.</summary>
    Lower,
    /// <summary>The first letter of each word uppercase.</summary>
    Capitalize
}

/// <summary>The base direction used to resolve a paragraph.</summary>
public enum TextDirection
{
    /// <summary>Use the first strong character, defaulting to left to right.</summary>
    Auto,
    /// <summary>Resolve the paragraph from left to right.</summary>
    LeftToRight,
    /// <summary>Resolve the paragraph from right to left.</summary>
    RightToLeft,
}

/// <summary>Display layout options shared by measurement and drawing.</summary>
/// <remarks>
/// Alignment uses the physical start and end edges. Direction and source text both participate in cache identity.
/// </remarks>
public sealed record TextLayoutOptions
{
    /// <summary>Wrap width that wraps text to the width layout gives its node, reflowing in the same frame.</summary>
    public const float FillWidth = -1f;

    /// <summary>Wrapping behavior when a positive width is supplied.</summary>
    public TextWrapMode WrapMode { get; init; } = TextWrapMode.WordThenCharacter;
    /// <summary>
    /// Whether a line that does not wrap may run past the width it is given. By default it is shortened and ends in
    /// <see cref="Ellipsis"/>; text whose width nothing limits always keeps its natural size.
    /// </summary>
    public bool Overflow { get; init; }
    /// <summary>Base direction of each paragraph.</summary>
    public TextDirection Direction { get; init; }
    /// <summary>Line box height as a multiple of font size.</summary>
    public float LineHeight { get; init; } = 1.2f;
    /// <summary>Maximum number of visible lines; zero means unlimited.</summary>
    public int MaxLines { get; init; }
    /// <summary>Marker shown where <see cref="MaxLines"/> or a limited width removes text.</summary>
    public string Ellipsis { get; init; } = "…";
    /// <summary>Extra space after every character, in ems of its font size; spans may override it.</summary>
    public float LetterSpacing { get; init; }
    /// <summary>Extra space added to every space character, in ems of its font size; spans may override it.</summary>
    public float WordSpacing { get; init; }
    /// <summary>Distance between fixed tab stops, in widths of a space of the inherited font.</summary>
    public float TabSize { get; init; } = 4f;
    /// <summary>Explicit tab stops in logical pixels from the block's start edge, used before the fixed ones.</summary>
    public IReadOnlyList<float> TabStops { get; init; } = [];
    /// <summary>Logical pixels the first line of each paragraph is indented.</summary>
    public float FirstLineIndent { get; init; }
    /// <summary>Logical pixels every line after the first of each paragraph is indented.</summary>
    public float HangingIndent { get; init; }
    /// <summary>Line placement, or null to let the drawing call decide.</summary>
    public TextAlignment? Alignment { get; init; }
    /// <summary>Placement of a justified paragraph's last line.</summary>
    public TextAlignment LastLineAlignment { get; init; } = TextAlignment.Start;
    /// <summary>Letter case drawn without changing the source; spans may override it.</summary>
    public TextCase Case { get; init; }
    /// <summary>Whether font pair kerning applies; spans may override it.</summary>
    public bool Kerning { get; init; } = true;
    /// <summary>Drawn instead of characters no font can render, or null for the font's own missing-glyph box.</summary>
    public string? MissingGlyph { get; init; }

    /// <inheritdoc />
    public bool Equals(TextLayoutOptions? other) => other is not null && (ReferenceEquals(this, other)
        || (Scalars().Equals(other.Scalars()) && TabStops.SequenceEqual(other.TabStops)));

    /// <inheritdoc />
    public override int GetHashCode()
    {
        // Hashing the scalar tuple would box its nested rest tuple on every cache lookup.
        var hash = new HashCode();
        hash.Add(WrapMode);
        hash.Add(Overflow);
        hash.Add(Direction);
        hash.Add(LineHeight);
        hash.Add(MaxLines);
        hash.Add(Ellipsis);
        hash.Add(LetterSpacing);
        hash.Add(WordSpacing);
        hash.Add(TabSize);
        hash.Add(FirstLineIndent);
        hash.Add(HangingIndent);
        hash.Add(Alignment);
        hash.Add(LastLineAlignment);
        hash.Add(Case);
        hash.Add(Kerning);
        hash.Add(MissingGlyph);
        hash.Add(TabStops.Count);
        return hash.ToHashCode();
    }

    /// <summary>Every option except the tab stop list, which compares by its elements.</summary>
    (TextWrapMode, TextDirection, float, int, string, float, float, float, float, float, TextAlignment?, TextAlignment,
        TextCase, bool, string?, bool) Scalars() => (WrapMode, Direction, LineHeight, MaxLines, Ellipsis, LetterSpacing,
        WordSpacing, TabSize, FirstLineIndent, HangingIndent, Alignment, LastLineAlignment, Case, Kerning, MissingGlyph,
        Overflow);
}
