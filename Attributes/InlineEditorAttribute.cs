namespace MASS4.Attributes;

/// <summary>
/// Controls how a reference or struct value expands as a nested form under its field, and whether it expands at
/// all. On a type, it applies to every field of that type that has no attribute of its own.
/// </summary>
/// <remarks>
/// Odin's preview and Unity editor options (<c>InlineEditorModes</c>, preview size and alignment) have no
/// counterpart here and are not offered.
/// </remarks>
/// <param name="enabled">Whether inline editing is enabled; false keeps the value from expanding.</param>
[PublicAPI]
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Class
    | AttributeTargets.Struct, Inherited = true)]
public sealed class InlineEditorAttribute(bool enabled = true) : Attribute
{
    /// <summary>Whether the field should use the nested form editor.</summary>
    public bool Enabled { get; } = enabled;

    /// <summary>Whether a foldout starts open; a boxed or hidden form is always open.</summary>
    public bool Expanded { get; set; } = true;

    /// <summary>How the field row and the nested form are framed.</summary>
    public InlineEditorObjectFieldModes ObjectFieldMode { get; set; }

    /// <summary>Draws a line with the value's type name above the nested members.</summary>
    public bool DrawHeader { get; set; }

    /// <summary>The nested form's height in pixels before it scrolls; 0 or less grows without limit.</summary>
    public int MaxHeight { get; set; }
}

/// <summary>How an inline editor frames the field row and its nested form.</summary>
[PublicAPI]
public enum InlineEditorObjectFieldModes
{
    /// <summary>The nested form sits in a box under the field's heading, which has no foldout and stays open.</summary>
    Boxed,

    /// <summary>The nested form sits in a box under a foldout heading.</summary>
    Foldout,

    /// <summary>No field heading is drawn; the nested members show inline, under the type header when drawn.</summary>
    Hidden,

    /// <summary>The nested members show inline with no heading and no type header at all.</summary>
    CompletelyHidden
}
