namespace Guinevere;

/// <summary>How a line differs from another version of the text.</summary>
public enum LineChangeKind
{
    /// <summary>The line is the same in both versions.</summary>
    None,

    /// <summary>The line exists only in the newer version.</summary>
    Added,

    /// <summary>The line exists in both versions with a different text.</summary>
    Modified,

    /// <summary>The line exists only in the older version.</summary>
    Removed,
}

/// <summary>A run of lines that differ from another version of the text.</summary>
/// <param name="Line">The zero-based first line. Removed lines sat above it.</param>
/// <param name="Count">How many lines the run covers, or zero for removed lines.</param>
/// <param name="Kind">How the lines differ.</param>
public readonly record struct LineChange(int Line, int Count, LineChangeKind Kind);

/// <summary>
/// The runs of changed lines, drawn as marks at the left edge of the gutter. They follow their text as lines are
/// inserted and removed.
/// </summary>
public sealed class LineChanges
{
    /// <summary>The runs sorted by line.</summary>
    public IReadOnlyList<LineChange> All { get; private set; } = [];

    /// <summary>Replaces every run.</summary>
    public void Set(IReadOnlyList<LineChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        All = [.. changes.Where(static change => change.Line >= 0 && change.Count >= 0
            && change.Kind != LineChangeKind.None).OrderBy(static change => change.Line)];
    }

    /// <summary>Moves the runs after lines were inserted or removed below <paramref name="firstLine"/>.</summary>
    internal void Shift(int firstLine, int lineDelta)
    {
        if (lineDelta == 0 || All.Count == 0)
        {
            return;
        }

        var moved = new List<LineChange>(All.Count);
        foreach (var change in All)
        {
            var start = Move(change.Line);
            var count = Move(change.Line + change.Count) - start;
            if (count > 0 || change.Count == 0)
            {
                moved.Add(change with { Line = start, Count = count });
            }
        }

        All = moved;
        return;

        int Move(int boundary) => MoveBoundary(boundary, firstLine, lineDelta);
    }

    /// <summary>Where a boundary between lines lands after lines were inserted or removed below a line.</summary>
    internal static int MoveBoundary(int boundary, int firstLine, int lineDelta) =>
        boundary <= firstLine ? boundary : Math.Max(firstLine + 1, boundary + lineDelta);
}

/// <summary>How the editor shows one line of a comparison.</summary>
/// <param name="Number">The number shown in the gutter, or null for none.</param>
/// <param name="Change">How the line differs, which tints it.</param>
/// <param name="Words">The parts of the line that differ, as columns, or null.</param>
public readonly record struct LineAppearance(
    int? Number,
    LineChangeKind Change = LineChangeKind.None,
    IReadOnlyList<(int Start, int Length)>? Words = null);
