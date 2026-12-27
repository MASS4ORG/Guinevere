using System.Collections.Immutable;
using System.Numerics;
using JetBrains.Annotations;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Draws track headers and handles track hierarchy gestures.</summary>
public sealed partial class TimelineCanvas
{
    const float ToggleSize = 18;
    readonly List<TrackRow> _expandedRows = [];
    Guid? _dropTrack;

    /// <summary>Gets or sets the host's accent color of a track; children without one inherit their parent's.</summary>
    [PublicAPI]
    public Func<TimelineTrack, Color?>? TrackColor { get; set; }

    void FlattenRows(IEnumerable<TimelineTrack> tracks, TrackRow? parent = null)
    {
        if (parent is null) { _expandedRows.Clear(); }
        foreach (var track in tracks)
        {
            var row = InheritingRow(track, parent);
            _expandedRows.Add(row);
            if (!CollapsedTracks.Contains(track.Id)) { FlattenRows(track.Children, row); }
        }
    }

    TrackRow InheritingRow(TimelineTrack track, TrackRow? parent) => new(track,
        parent is { } above ? above.Depth + 1 : 0,
        track.IsLocked || parent is { Locked: true }, track.IsMuted || parent is { Muted: true },
        AccentOf(track, parent));

    Color? AccentOf(TimelineTrack track, TrackRow? parent) => TrackColor?.Invoke(track) ?? parent?.Accent;

    void DrawTrackHeaders(Gui gui, LayoutNode canvas)
    {
        foreach (var (track, depth, row) in _rows)
        {
            using var key = gui.ItemKey(track.Id);
            DrawTrackRow(gui, row);
            var header = gui.StyledNode("timeline-header", modifiers: HeaderModifiers(track, row))
                .Width(HeaderWidth).Height(TrackHeight - 2).Absolute(0, (float)(row * TrackHeight - _frameOffset + 1))
                .Cursor(History is not null ? PointerCursor.Move : PointerCursor.Default);
            AttachTrackDrag(gui, canvas, header, track);
            using var headerScope = header.Enter();
            if (gui.Pass == Pass.Pass2Render)
            {
                DrawAccent(gui, row, new Rect(header.Rect.X, header.Rect.Y, 4, header.Rect.H));
            }
            var indent = Math.Min(HeaderWidth / 2, depth * 12) + 4;
            if (!track.Children.IsEmpty)
            {
                DrawExpander(gui, track, indent);
            }

            var toggles = History is null ? 0 : 2 * (ToggleSize + 2) + 4;
            using (gui.Node(HeaderWidth - indent - 20 - toggles, TrackHeight - 2).Absolute(indent + 20, 0)
                .AlignContentY(0.5f).HitTestVisible(false).Enter())
            {
                gui.SetClipped(true);
                gui.DrawText(track.Name).HitTestVisible(false);
            }
            if (History is not null) { DrawTrackToggles(gui, track); }
        }
    }

    void DrawAccent(Gui gui, int row, Rect stripe)
    {
        var color = _expandedRows[row].Accent ??
            gui.ResolvePart("timeline-track-accent").GetColor("background-color") ?? Color.Transparent;
        gui.DrawRect(stripe, color);
    }

    void DrawTrackToggles(Gui gui, TimelineTrack track)
    {
        using (gui.ItemKey("mute"))
        {
            var mute = TrackToggle(gui, HeaderWidth - 2 * (ToggleSize + 2) - 2, track.IsMuted,
                () => ToggleTrack(track.Id, static item => item with { IsMuted = !item.IsMuted }));
            using var scope = mute.Enter();
            gui.DrawText("M", 11).HitTestVisible(false);
        }
        using (gui.ItemKey("lock"))
        {
            var toggle = TrackToggle(gui, HeaderWidth - ToggleSize - 4, track.IsLocked,
                () => ToggleTrack(track.Id, static item => item with { IsLocked = !item.IsLocked }));
            using var scope = toggle.Enter();
            if (gui.Pass != Pass.Pass2Render) { return; }
            var color = gui.ResolvePart("timeline-track-toggle", modifiers: track.IsLocked ? ["on"] : [])
                .GetColor("color") ?? Color.White;
            var center = new Vector2(toggle.Rect.X + ToggleSize / 2, toggle.Rect.Y + ToggleSize / 2);
            TimelineGlyphs.Padlock(gui, center, track.IsLocked, color);
        }
    }

    LayoutNode TrackToggle(Gui gui, float x, bool on, Action toggle)
    {
        var node = gui.StyledNode("timeline-track-toggle", modifiers: on ? ["on"] : [])
            .Width(ToggleSize).Height(ToggleSize).Absolute(x, (TrackHeight - 2 - ToggleSize) / 2)
            .AlignContent(0.5f).Cursor(PointerCursor.Hand);
        node.On<PointerDownEvent>(static e => e.StopPropagation());
        node.On<DragStartEvent>(static e => e.StopPropagation());
        node.On<ClickEvent>(e =>
        {
            if (e.Button != MouseButton.Left) { return; }
            toggle();
            e.StopPropagation();
            gui.RequestFrame();
        });
        return node;
    }

    void ToggleTrack(Guid id, Func<TimelineTrack, TimelineTrack> change) =>
        TryEdit(document => document with { Tracks = ChangeTrack(document.Tracks, id, change) });

    static ImmutableArray<TimelineTrack> ChangeTrack(ImmutableArray<TimelineTrack> tracks, Guid id,
        Func<TimelineTrack, TimelineTrack> change) => Replace(tracks, track =>
    {
        if (track.Id == id) { return change(track); }
        var children = ChangeTrack(track.Children, id, change);
        return children == track.Children ? track : track with { Children = children };
    });

    List<string> HeaderModifiers(TimelineTrack track, int row)
    {
        var modifiers = new List<string>();
        if (row == HoverRow) { modifiers.Add("hot"); }
        if (track.Clips.Any(clip => Selection.Contains(clip.Id))) { modifiers.Add("selected"); }
        if (_dropTrack == track.Id || IsClipDropRow(row)) { modifiers.Add("drop"); }
        if (_expandedRows[row].Locked) { modifiers.Add("locked"); }
        return modifiers;
    }

    bool IsClipDropRow(int row) => _dragClip is not null && _dragRowDelta != 0 && !_dragInvalid &&
        _dragRows.Any(item => item.Row + _dragRowDelta == row);

    void DrawTrackRow(Gui gui, int row)
    {
        var modifiers = new List<string>();
        if (AlternateTrackRows && row % 2 != 0) { modifiers.Add("alternate"); }
        if (ShowTrackBorders) { modifiers.Add("bordered"); }
        if (row == HoverRow) { modifiers.Add("hot"); }
        using var background = gui.StyledNode("timeline-track-row", modifiers: modifiers).Width(_size.X)
            .Height(TrackHeight - 2).Absolute(0, (float)(row * TrackHeight - _frameOffset + 1)).HitTestVisible(false)
            .Enter();
    }

    void DrawExpander(Gui gui, TimelineTrack track, float x)
    {
        var expander = gui.StyledNode("timeline-expander").Width(18).Height(TrackHeight).Absolute(x, 0)
            .Cursor(PointerCursor.Hand);
        expander.On<ClickEvent>(e =>
        {
            if (e.Button != MouseButton.Left) { return; }
            if (!CollapsedTracks.Remove(track.Id)) { CollapsedTracks.Add(track.Id); }
            e.StopPropagation();
            gui.RequestFrame();
        });
        using var scope = expander.Enter();
        if (gui.Pass != Pass.Pass2Render) { return; }
        var color = gui.ResolvePart("timeline-expander").GetColor("color") ?? Color.White;
        var center = new Vector2(expander.Rect.X + 9, expander.Rect.Y + TrackHeight / 2);
        TimelineGlyphs.Expander(gui, center, CollapsedTracks.Contains(track.Id), color);
    }

    void AttachTrackDrag(Gui gui, LayoutNode canvas, LayoutNode header, TimelineTrack track)
    {
        header.On<DragStartEvent>(e =>
        {
            if (e.Button != MouseButton.Left || History is null) { return; }
            _dragTrack = track;
            UpdateTrackDrop(gui, canvas, e.Position);
            e.StopPropagation();
        });
        header.On<DragMoveEvent>(e =>
        {
            if (e.Button != MouseButton.Left || _dragTrack is null) { return; }
            UpdateTrackDrop(gui, canvas, e.Position);
            e.StopPropagation();
        });
        header.On<DragEndEvent>(e => FinishTrackDrag(gui, canvas, e));
    }

    void UpdateTrackDrop(Gui gui, LayoutNode canvas, Vector2 position)
    {
        _dropTrack = TrackAt(canvas, position)?.Id;
        if (_dropTrack == _dragTrack?.Id) { _dropTrack = null; }
        gui.RequestCursor(PointerCursor.Move);
        gui.RequestFrame();
    }

    TimelineTrack? TrackAt(LayoutNode canvas, Vector2 position)
    {
        var local = canvas.ScreenToLocal(position) - canvas.Rect.Position;
        if (local.X < 0 || local.X >= HeaderWidth || local.Y < RulerHeight || local.Y >= RulerHeight + BodyHeight)
        {
            return null;
        }

        var row = (int)((local.Y + _frameOffset - RulerHeight) / TrackHeight);
        return row < _expandedRows.Count ? _expandedRows[row].Track : null;
    }

    void FinishTrackDrag(Gui gui, LayoutNode canvas, DragEvent e)
    {
        if (e.Button != MouseButton.Left || _dragTrack is not { } source) { return; }
        var target = TrackAt(canvas, e.Position);
        if (target is not null && target.Id != source.Id)
        {
            var originalIndex = target.Children.IndexOf(source);
            if (originalIndex < 0 || originalIndex < target.Children.Length - 1)
            {
                var destinationIndex = target.Children.Length - (originalIndex < 0 ? 0 : 1);
                TryEdit(document => TimelineEdits.ReparentTrack(document, source.Id, target.Id, destinationIndex));
            }
        }
        else if (target is null && History is { } history && !history.Document.Tracks.Contains(source))
        {
            var local = canvas.ScreenToLocal(e.Position) - canvas.Rect.Position;
            if (local.X >= 0 && local.X < HeaderWidth && local.Y >= RulerHeight && local.Y < RulerHeight + BodyHeight)
            {
                TryEdit(document => TimelineEdits.ReparentTrack(document, source.Id, null, document.Tracks.Length));
            }
        }
        _dragTrack = null;
        _dropTrack = null;
        gui.RequestFrame();
        e.StopPropagation();
    }

    /// <summary>A visible track row with the state it inherits from its ancestors.</summary>
    readonly record struct TrackRow(TimelineTrack Track, int Depth, bool Locked, bool Muted, Color? Accent);
}
