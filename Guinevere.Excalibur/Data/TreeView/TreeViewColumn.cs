namespace Guinevere;

/// <summary>
/// A fixed-width cell drawn after a tree row's name, for qualifiers such as a status badge or actions such
/// as a visibility toggle. The tree builds one cell per visible row, so the column costs nothing off screen.
/// </summary>
public sealed class TreeViewColumn
{
    readonly float _width = 24f;

    /// <summary>Creates a column.</summary>
    /// <param name="id">The node id part of the column's cells, unique among a tree's columns.</param>
    /// <param name="render">Draws the cell content for one visible row.</param>
    public TreeViewColumn(string id, Action<Gui, TreeItem> render)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        ArgumentNullException.ThrowIfNull(render);
        Id = id;
        Render = render;
    }

    /// <summary>The node id part of the column's cells, which keeps them stable between frames.</summary>
    public string Id { get; }

    /// <summary>Draws the cell content for one visible row, inside the cell node.</summary>
    public Action<Gui, TreeItem> Render { get; }

    /// <summary>The cell width in pixels; it must be finite and greater than zero.</summary>
    public float Width
    {
        get => _width;
        init
        {
            if (!float.IsFinite(value) || value <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The width must be finite and positive.");
            }

            _width = value;
        }
    }

    /// <summary>Classes added to every cell of the column, such as <c>end</c> or <c>center</c>; stored, not copied.</summary>
    public IReadOnlyList<string>? Classes { get; init; }

    /// <summary>
    /// Whether the cell blocks the row's input, so a click on a button inside it neither selects, drags nor
    /// toggles the row.
    /// </summary>
    public bool Interactive { get; init; }
}
