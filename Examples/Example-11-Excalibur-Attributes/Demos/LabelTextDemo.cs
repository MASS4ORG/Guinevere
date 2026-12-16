using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

/// <summary>Demonstrates replacing a member's humanized name with explicit form text.</summary>
public sealed class LabelTextDemo
{
    /// <summary>A regular label generated from the member name.</summary>
    public string SceneName { get; set; } = "Workshop";

    /// <summary>A custom label for an editable property.</summary>
    [LabelText("Display title")]
    public string Title { get; set; } = "Untitled";

    /// <summary>A custom label for a public field.</summary>
    [LabelText("Autosave interval")]
    public float AutosaveSeconds = 30f;
}
