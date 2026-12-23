using JetBrains.Annotations;

namespace Guinevere;

/// <summary>How a text editor lays out; its colors come from the sheets' <c>editor-*</c> and <c>syntax-*</c> rules.</summary>
public sealed record TextEditorOptions
{
    /// <summary>The defaults.</summary>
    public static TextEditorOptions Default { get; } = new();

    /// <summary>Logical font size, or zero for the scope's.</summary>
    public float FontSize { get; init; }

    /// <summary>The font, or null for the code font role and then the scope's font.</summary>
    [PublicAPI]
    public Font? Font { get; init; }

    /// <summary>Line height as a multiple of the font size.</summary>
    public float LineHeight { get; init; } = 1.45f;

    /// <summary>Whether the gutter shows line numbers.</summary>
    public bool LineNumbers { get; init; } = true;

    /// <summary>Whether the gutter shows fold markers.</summary>
    public bool FoldMarkers { get; init; } = true;

    /// <summary>Whether the gutter shows a breakpoint column that toggles <see cref="TextEditorState.Breakpoints"/>.</summary>
    public bool Breakpoints { get; init; }

    /// <summary>
    /// Whether the gutter shows a glyph column for <see cref="TextEditorState.Decorations"/> and the code action
    /// lightbulb without breakpoint toggling; <see cref="Breakpoints"/> shows the same glyphs in its column.
    /// </summary>
    public bool Glyphs { get; init; }

    /// <summary>Whether lines holding a caret are highlighted.</summary>
    public bool HighlightCurrentLine { get; init; } = true;

    /// <summary>Whether lines longer than the editor continue on the next row instead of scrolling sideways.</summary>
    public bool WordWrap { get; init; }

    /// <summary>
    /// Whether the host scrolls the text, for an editor that is one part of a longer page: the editor draws at
    /// <see cref="TextEditorState.ScrollY"/> as the host set it, shows no scrollbars and leaves the wheel alone. It
    /// still changes the offset to bring the caret into view; the host moves the page by the difference.
    /// </summary>
    public bool HostScrolls { get; init; }

    /// <summary>
    /// How each zero-based line is shown, for an editor that shows one side of a comparison, or null to number the
    /// lines in order.
    /// </summary>
    public Func<int, LineAppearance>? LineAppearance { get; init; }
}

/// <summary>What a text editor reports for the frame.</summary>
/// <param name="Node">The editor's node.</param>
/// <param name="Changed">Whether the text changed this frame.</param>
[PublicAPI]
public readonly record struct TextEditorResult(LayoutNode Node, bool Changed);
