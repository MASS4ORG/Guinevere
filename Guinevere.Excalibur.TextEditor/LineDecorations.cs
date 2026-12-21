namespace Guinevere;

/// <summary>The decoration kinds the editor draws itself, each colored by an <c>editor-*</c> rule of the sheets.</summary>
public static class LineDecorationKinds
{
    /// <summary>The line the debugger stopped on: an arrow in the gutter and a tinted line.</summary>
    public const string Execution = "execution";

    /// <summary>A verified breakpoint.</summary>
    public const string Breakpoint = "breakpoint";

    /// <summary>A breakpoint the debugger has not confirmed, drawn hollow.</summary>
    public const string BreakpointUnverified = "breakpoint-unverified";

    /// <summary>A breakpoint with a condition, drawn with a mark inside.</summary>
    public const string BreakpointConditional = "breakpoint-conditional";

    /// <summary>A breakpoint that logs a message instead of stopping, drawn as a diamond.</summary>
    public const string BreakpointLogpoint = "breakpoint-logpoint";

    /// <summary>A breakpoint that is turned off.</summary>
    public const string BreakpointDisabled = "breakpoint-disabled";

    /// <summary>A line with an error, drawn as a gutter mark.</summary>
    public const string Error = "error";

    /// <summary>A line with a warning, drawn as a gutter mark.</summary>
    public const string Warning = "warning";
}

/// <summary>A decoration on a text line.</summary>
/// <param name="Id">Identifies the decoration for its whole lifetime, while its line moves with edits.</param>
/// <param name="Line">The zero-based line the decoration sits on now.</param>
/// <param name="Kind">What it shows, normally one of <see cref="LineDecorationKinds"/>.</param>
/// <param name="Background">A tint drawn behind the whole line, or null for the kind's own.</param>
public readonly record struct LineDecoration(int Id, int Line, string Kind, Color? Background);

/// <summary>
/// A set of decorations, at most one per line, that follow their text as lines are inserted and removed. A kind
/// the editor does not know draws only its <see cref="LineDecoration.Background"/>.
/// </summary>
public sealed class LineDecorations
{
    readonly LineMarkers _lines = new();
    readonly Dictionary<int, (string Kind, Color? Background)> _data = [];
    LineDecoration[] _sorted = [];
    bool _dirty;
    bool _setting;

    /// <summary>Creates an empty set.</summary>
    public LineDecorations() => _lines.Changed += OnLinesChanged;

    /// <summary>Raised once per change to the set, and once per edit that moved or merged decorations.</summary>
    public event Action? Changed;

    /// <summary>How many lines carry a decoration.</summary>
    public int Count => _data.Count;

    /// <summary>The decorations sorted by line; the same list is returned until the set changes.</summary>
    public IReadOnlyList<LineDecoration> All
    {
        get
        {
            if (_dirty)
            {
                _sorted = [.. _lines.All.Select(marker => new LineDecoration(marker.Id, marker.Line,
                    _data[marker.Id].Kind, _data[marker.Id].Background))];
                _dirty = false;
            }

            return _sorted;
        }
    }

    /// <summary>Finds the decoration on a line.</summary>
    /// <param name="line">The line to look at.</param>
    /// <param name="decoration">The decoration found, or the default when none.</param>
    public bool TryGet(int line, out LineDecoration decoration)
    {
        if (_data.Count > 0 && _lines.TryGet(line, out var marker))
        {
            var (kind, background) = _data[marker.Id];
            decoration = new LineDecoration(marker.Id, line, kind, background);
            return true;
        }

        decoration = default;
        return false;
    }

    /// <summary>Decorates a line, replacing the decoration already there.</summary>
    public LineDecoration Set(int line, string kind, Color? background = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        _setting = true;
        var marker = _lines.Add(line);
        _setting = false;
        _data[marker.Id] = (kind, background);
        _dirty = true;
        Changed?.Invoke();
        return new LineDecoration(marker.Id, line, kind, background);
    }

    /// <summary>Removes the decoration on a line; returns whether there was one.</summary>
    public bool Remove(int line) => _lines.Remove(line);

    /// <summary>Removes every decoration of a kind, such as every execution mark; returns how many were removed.</summary>
    public int Clear(string kind)
    {
        var lines = All.Where(decoration => decoration.Kind == kind).Select(static decoration => decoration.Line).ToList();
        foreach (var line in lines)
        {
            _lines.Remove(line);
        }

        return lines.Count;
    }

    /// <summary>Removes every decoration.</summary>
    public void Clear() => _lines.Clear();

    /// <summary>Moves decorations after lines were inserted or removed below <paramref name="firstLine"/>.</summary>
    internal void Shift(int firstLine, int lineDelta) => _lines.Shift(firstLine, lineDelta);

    /// <summary>Forgets the data of markers the line set dropped and marks the sorted list stale.</summary>
    void OnLinesChanged()
    {
        if (_setting)
        {
            return;
        }

        if (_data.Count != _lines.Count)
        {
            var live = _lines.All.Select(static marker => marker.Id).ToHashSet();
            foreach (var id in _data.Keys.Where(id => !live.Contains(id)).ToList())
            {
                _data.Remove(id);
            }
        }

        _dirty = true;
        Changed?.Invoke();
    }
}
