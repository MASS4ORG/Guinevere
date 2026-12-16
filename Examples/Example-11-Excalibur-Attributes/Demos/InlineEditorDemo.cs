using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

// [InlineEditor] shapes how a nested object expands: a box, a foldout, or no heading at all.
/// <summary>Demonstrates the frames a nested object can take.</summary>
public sealed class InlineEditorDemo
{
    /// <summary>Settings shown with the inline editor.</summary>
    public sealed class Settings
    {
        /// <summary>First nested value.</summary>
        public int Speed { get; set; } = 3;

        /// <summary>Second nested value.</summary>
        public string Mode { get; set; } = "Fast";

        /// <summary>Third nested value.</summary>
        public bool Enabled { get; set; } = true;
    }

    /// <summary>A type whose every field draws without a heading, under its type name.</summary>
    [InlineEditor(ObjectFieldMode = InlineEditorObjectFieldModes.Hidden, DrawHeader = true)]
    public sealed class Always
    {
        /// <summary>Nested value.</summary>
        public int Level { get; set; } = 1;
    }

    /// <summary>In a box that stays open.</summary>
    [InlineEditor]
    public Settings Boxed { get; set; } = new();

    /// <summary>Under a foldout that starts closed.</summary>
    [InlineEditor(ObjectFieldMode = InlineEditorObjectFieldModes.Foldout, Expanded = false)]
    public Settings Folded { get; set; } = new();

    /// <summary>Without a heading, under the type name.</summary>
    [InlineEditor(ObjectFieldMode = InlineEditorObjectFieldModes.Hidden, DrawHeader = true)]
    public Settings Hidden { get; set; } = new();

    /// <summary>With no heading at all.</summary>
    [InlineEditor(ObjectFieldMode = InlineEditorObjectFieldModes.CompletelyHidden)]
    public Settings Bare { get; set; } = new();

    /// <summary>A foldout whose body scrolls past 50 pixels.</summary>
    [InlineEditor(ObjectFieldMode = InlineEditorObjectFieldModes.Foldout, MaxHeight = 50)]
    public Settings Scrolled { get; set; } = new();

    /// <summary>Picks up the class-level attribute.</summary>
    public Always ByType { get; set; } = new();
}
