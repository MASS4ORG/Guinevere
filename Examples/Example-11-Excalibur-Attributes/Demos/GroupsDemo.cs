using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

/// <summary>Demonstrates foldout and box groups that collect fields by their shared name.</summary>
public sealed class GroupsDemo
{
    /// <summary>Fields in this foldout share one heading and fold state.</summary>
    [FoldoutGroup("Audio")]
    public float Volume { get; set; } = 0.8f;

    /// <summary>Non-adjacent members with the same group name join the same group.</summary>
    public bool Subtitles { get; set; } = true;

    /// <summary>Controls grouped in a bordered panel.</summary>
    [BoxGroup("Controls")]
    public float Sensitivity { get; set; } = 1;

    /// <summary>More settings inside the controls panel.</summary>
    [BoxGroup("Controls")]
    public bool InvertY { get; set; }
}
