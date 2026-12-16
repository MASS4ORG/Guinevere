using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

/// <summary>Demonstrates foldout and box groups that collect fields by their shared name.</summary>
public sealed class GroupsDemo
{
    /// <summary>Fields in this foldout share one heading and fold state.</summary>
    [FoldoutGroup("Audio")]
    public float Volume { get; set; } = 0.8f;

    /// <summary>A foldout can start closed and use an owner member for its current title.</summary>
    [FoldoutGroup("$GroupTitle", expanded: false)]
    public int First { get; set; }

    /// <summary>Members with the same dynamic group token share one foldout.</summary>
    [FoldoutGroup("$GroupTitle", expanded: false)]
    public int Second { get; set; }

    /// <summary>The title displayed by the dynamic foldout.</summary>
    public string GroupTitle { get; set; } = "Collapsed group";

    /// <summary>Non-adjacent members with the same group name join the same group.</summary>
    public bool Subtitles { get; set; } = true;

    /// <summary>Controls grouped in a bordered panel.</summary>
    [BoxGroup("Controls")]
    public float Sensitivity { get; set; } = 1;

    /// <summary>More settings inside the controls panel.</summary>
    [BoxGroup("Controls")]
    public bool InvertY { get; set; }

    /// <summary>The first row member takes a quarter of the row.</summary>
    [HorizontalGroup("Split", 0.25f)]
    public int Narrow { get; set; }

    /// <summary>The second row member is 150 pixels wide.</summary>
    [HorizontalGroup("Split", 150)]
    public int Fixed { get; set; }

    /// <summary>The last row member shares the remaining space.</summary>
    [HorizontalGroup("Split")]
    public int Rest { get; set; }

    /// <summary>A column of a row, drawn without a frame.</summary>
    [HorizontalGroup("Columns", 0.5f), VerticalGroup("Columns/Left")]
    public int LeftTop { get; set; }

    /// <summary>The second member of the left column.</summary>
    [VerticalGroup("Columns/Left")]
    public int LeftBottom { get; set; }

    /// <summary>The right column takes the remaining width.</summary>
    [HorizontalGroup("Columns"), VerticalGroup("Columns/Right")]
    public int Right { get; set; }

    /// <summary>A title, subtitle and line without a frame; the members are indented.</summary>
    [TitleGroup("Details", "Shown under the title", indent: true)]
    public string Name { get; set; } = "Guinevere";

    /// <summary>The second member of the title group.</summary>
    [TitleGroup("Details")]
    public int Level { get; set; } = 3;
}
