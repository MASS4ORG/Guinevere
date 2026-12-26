using System.Numerics;
using System.Runtime.CompilerServices;
using JetBrains.Annotations;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>A virtualized, styled timeline surface with a shared time viewport.</summary>
public sealed partial class TimelineCanvas
{
    const float HeaderWidth = 160;
    const float RulerHeight = 28;
    const float TrackHeight = 32;
    readonly List<(TimelineTrack Track, int Depth, int Row)> _rows = [];
    readonly List<(TimelineClip Clip, int Row)> _clips = [];
    readonly ConditionalWeakTable<TimelineTrack, TimelineClipIndex> _indexes = new();
    Vector2 _size;
    float _frameWidth;
    double _frameStart;
    double _frameScale;
    double _frameOffset;
    TimelineTime _scrubTime;
    TimelineTime _playhead;
    TimelineDocument? _selectionDocument;
    TimelineClip? _dragClip;
    double _dragDelta;

    /// <summary>Gets the time and track viewport.</summary>
    public TimelineViewport Viewport { get; } = new();
    /// <summary>Gets the selected clip identities.</summary>
    public ISet<Guid> Selection { get; } = new HashSet<Guid>();
    /// <summary>Gets track identities whose descendants are hidden.</summary>
    public ISet<Guid> CollapsedTracks { get; } = new HashSet<Guid>();
    /// <summary>Gets or sets the displayed playhead time in seconds.</summary>
    public double Playhead
    {
        get => PlayheadTime.TotalSeconds;
        set
        {
            if (!IsScrubbing)
            {
                PlayheadTime = TimelineTime.FromSeconds(value);
            }
        }
    }
    /// <summary>Gets or sets the exact displayed time; active scrubbing retains control until capture ends.</summary>
    [PublicAPI]
    public TimelineTime PlayheadTime
    {
        get => IsScrubbing ? _scrubTime : _playhead;
        set
        {
            if (!IsScrubbing)
            {
                _playhead = value;
            }
        }
    }
    /// <summary>Gets whether a pointer gesture currently owns the displayed playhead.</summary>
    public bool IsScrubbing { get; private set; }
    /// <summary>Receives scrub requests; the host owns playback and decoding.</summary>
    public Action<double>? ScrubRequested { get; set; }
    /// <summary>Receives exact scrub and frame-step requests for hosts with rational clocks.</summary>
    [PublicAPI]
    public Action<TimelineTime>? ExactScrubRequested { get; set; }
    /// <summary>Gets or sets the history used for clip edits and keyboard commands.</summary>
    public TimelineHistory? History { get; set; }
    /// <summary>Draws host-provided media inside each visible clip in both passes.</summary>
    public Action<Gui, TimelineClip, double, double>? DrawMedia { get; set; }
    /// <summary>Gets the number of visible clip controls in the current frame.</summary>
    public int VisibleClipCount => _clips.Count;

    /// <summary>Builds a timeline from an immutable document in both GUI passes.</summary>
    public LayoutNode Draw(Gui gui, TimelineDocument document, string? id = null,
        [CallerFilePath] string filePath = "", [CallerLineNumber] int lineNumber = 0)
    {
        TimelineStyles.Ensure(gui);
        var canvas = gui.StyledNode("timeline-canvas", id: id, filePath: filePath, lineNumber: lineNumber)
            .Expand().BlockInput();
        using var scope = canvas.Enter();
        gui.SetClipped(true);
        AttachInput(gui, canvas);
        if (gui.Pass == Pass.Pass1Build)
        {
            Prepare(document);
        }
        else
        {
            gui.RegisterFocusable(claimsArrowKeys: true);
            if (_size != canvas.Rect.Size)
            {
                _size = canvas.Rect.Size;
                gui.RequestFrame();
            }
            DrawRuler(gui, canvas, document);
        }
        DrawRegions(gui, canvas, document);
        DrawTrackHeaders(gui);
        DrawClips(gui, canvas, document);
        DrawRulerLabels(gui);
        if (EditError is { } error)
        {
            using var message = gui.Node(Math.Max(1, _size.X - HeaderWidth), TrackHeight)
                .Absolute(HeaderWidth, RulerHeight).Enter();
            gui.DrawText(error).HitTestVisible(false);
        }
        if (gui.Pass == Pass.Pass2Render)
        {
            PublishAccessibility(gui, canvas);
        }

        return canvas;
    }

    void DrawTrackHeaders(Gui gui)
    {
        foreach (var (track, depth, row) in _rows)
        {
            using var key = gui.ItemKey(track.Id);
            using var header = gui.StyledNode("timeline-header").Width(HeaderWidth).Height(TrackHeight)
                .Absolute(0, (float)(RulerHeight + row * TrackHeight - _frameOffset)).Enter();
            using var label = gui.Node(Math.Max(1, HeaderWidth - depth * 12), TrackHeight)
                .Absolute(depth * 12, 0).Enter();
            gui.DrawText(track.Name).HitTestVisible(false);
        }
    }

    void DrawClips(Gui gui, LayoutNode canvas, TimelineDocument document)
    {
        foreach (var (clip, row) in _clips)
        {
            using var key = gui.ItemKey(clip.Id);
            var (start, end, rowOffset, mediaClip) = PreviewClip(clip);
            var left = Math.Max(HeaderWidth, HeaderWidth + (start - _frameStart) * _frameScale);
            var right = Math.Min(_size.X, HeaderWidth + (end - _frameStart) * _frameScale);
            var node = gui.StyledNode("timeline-clip", modifiers: Selection.Contains(clip.Id) ? ["selected"] : [])
                .Width((float)Math.Max(1, right - left)).Height(TrackHeight - 2)
                .Absolute((float)left, (float)(RulerHeight +
                    (row + rowOffset) * TrackHeight - _frameOffset + 1));
            AttachClipInput(gui, canvas, document, node, clip);
            using var clipScope = node.Enter();
            gui.SetClipped(true);
            gui.DrawText(clip.Name).HitTestVisible(false);
            DrawMedia?.Invoke(gui, mediaClip, Math.Max(start, _frameStart),
                Math.Min(end, _frameStart + Math.Max(0, _size.X - HeaderWidth) / _frameScale));
        }
    }

    (double Start, double End, int RowOffset, TimelineClip Clip) PreviewClip(TimelineClip clip)
    {
        var start = clip.Start.TotalSeconds;
        var end = start + clip.Duration.TotalSeconds;
        if (_dragClip is null || !Selection.Contains(clip.Id))
        {
            return (start, end, 0, clip);
        }
        if (_slipDrag)
        {
            return (start, end, 0, clip with { SourceOffset = clip.SourceOffset + _dragExactDelta });
        }
        if (_trimEdge == 0)
        {
            return (start + _dragDelta, end + _dragDelta, _dragRowDelta, clip);
        }
        if (_dragClip.Id != clip.Id)
        {
            return (start, end, 0, clip);
        }
        if (_trimEdge < 0)
        {
            start += _dragDelta;
        }
        else
        {
            end += _dragDelta;
        }

        return (start, end, 0, clip);
    }

    void AttachClipInput(Gui gui, LayoutNode canvas, TimelineDocument document, LayoutNode node, TimelineClip clip)
    {
        node.On<PointerDownEvent>(e =>
        {
            if (e.Button == MouseButton.Left)
            {
                _selectedMarker = null;
                _selectedRegion = null;
                SelectClip(gui, clip.Id, document);
                gui.Focus.RequestFocus(canvas.Id, FocusReason.Mouse);
                e.StopPropagation();
            }
        });
        node.On<DragStartEvent>(e =>
        {
            if (e.Button == MouseButton.Left && History is not null)
            {
                BeginClipDrag(gui, canvas, clip, e);
                e.StopPropagation();
            }
        });
        node.On<DragMoveEvent>(e =>
        {
            if (e.Button == MouseButton.Left && _dragClip is not null)
            {
                UpdateClipDrag(gui, canvas, document, e);
                e.StopPropagation();
            }
        });
        node.On<DragEndEvent>(e =>
        {
            if (e.Button == MouseButton.Left && _dragClip is not null)
            {
                UpdateClipDrag(gui, canvas, document, e);
                CommitClipDrag();
                e.StopPropagation();
            }
        });
    }

    void Prepare(TimelineDocument document)
    {
        SynchronizeSelection(document);
        _rows.Clear();
        _clips.Clear();
        _frameStart = Viewport.Start;
        _frameScale = Viewport.PixelsPerSecond;
        _frameWidth = _size.X;
        if (FollowPlayhead && !IsScrubbing && double.IsFinite(Playhead) && _size.X > HeaderWidth)
        {
            var width = (_size.X - HeaderWidth) / _frameScale;
            var position = Playhead - _frameStart;
            var limit = width * (1 - Math.Clamp(FollowLookahead, 0, 0.95));
            if (position < 0 || position > limit)
            {
                Viewport.SetView(Playhead - limit, _frameScale);
                _frameStart = Viewport.Start;
            }
        }
        _frameOffset = Math.Max(0, Viewport.VerticalOffset);
        var row = 0;
        foreach (var track in document.Tracks)
        {
            AddTrack(track, 0, ref row);
        }
    }

    void AddTrack(TimelineTrack track, int depth, ref int row)
    {
        var current = row++;
        var y = RulerHeight + current * TrackHeight - _frameOffset;
        if (y + TrackHeight > RulerHeight && y < _size.Y)
        {
            _rows.Add((track, depth, current));
            var end = _frameStart + Math.Max(0, _size.X - HeaderWidth) / _frameScale;
            var index = _indexes.GetValue(track, static item => new TimelineClipIndex(item.Clips));
            var visible = new TimelineRange(TimelineTime.FromSeconds(_frameStart),
                TimelineTime.FromSeconds(Math.Max(0, end - _frameStart)));
            foreach (var clip in index.Query(visible))
            {
                _clips.Add((clip, current));
            }
        }
        if (!CollapsedTracks.Contains(track.Id))
        {
            foreach (var child in track.Children)
            {
                AddTrack(child, depth + 1, ref row);
            }
        }
    }

    void AttachInput(Gui gui, LayoutNode canvas)
    {
        canvas.On<KeyDownEvent>(e =>
        {
            if (e.TargetId != canvas.Id)
            {
                return;
            }
            if (HandleCanvasKey(gui, e.Key))
            {
                e.PreventDefault();
                e.StopPropagation();
            }
        });
        canvas.On<ScrollEvent>(e =>
        {
            var x = canvas.ScreenToLocal(e.Position).X - canvas.Rect.Position.X - HeaderWidth;
            Viewport.ZoomAt(x, Math.Pow(1.15, Math.Clamp(e.Delta, -32, 32)));
            e.PreventDefault();
            e.StopPropagation();
        });
        canvas.On<DragStartEvent>(e => Drag(gui, canvas, e));
        canvas.On<DragMoveEvent>(e => Drag(gui, canvas, e));
        canvas.On<DragEndEvent>(e =>
        {
            if (e.Button == MouseButton.Left)
            {
                if (IsScrubbing)
                {
                    _playhead = _scrubTime;
                }

                IsScrubbing = false;
            }
        });
        canvas.On<PointerUpEvent>(e =>
        {
            if (e.Button == MouseButton.Left)
            {
                if (IsScrubbing)
                {
                    _playhead = _scrubTime;
                }

                IsScrubbing = false;
            }
        });
        canvas.On<PointerDownEvent>(e =>
        {
            var p = canvas.ScreenToLocal(e.Position) - canvas.Rect.Position;
            if (e.Button == MouseButton.Left && p.X >= HeaderWidth && p.Y < RulerHeight)
            {
                _selectedMarker = null;
                _selectedRegion = null;
                IsScrubbing = true;
                Scrub(p.X - HeaderWidth);
                AnnounceTime(gui, canvas);
            }
        });
    }

    void Drag(Gui gui, LayoutNode canvas, DragEvent e)
    {
        var current = canvas.ScreenToLocal(e.Position);
        if (e.Button == MouseButton.Middle)
        {
            var previous = canvas.ScreenToLocal(e.Position - e.FrameDelta);
            Viewport.Pan(current.X - previous.X);
            Viewport.VerticalOffset = Math.Max(0, Viewport.VerticalOffset - (current.Y - previous.Y));
            e.StopPropagation();
        }
        else if (e.Button == MouseButton.Left && IsScrubbing)
        {
            Scrub(current.X - canvas.Rect.Position.X - HeaderWidth);
            AnnounceTime(gui, canvas);
        }
    }

    void Scrub(double x)
    {
        _scrubTime = TimelineTime.FromSeconds(Viewport.ToTime(x));
        RequestScrub(_scrubTime);
    }

    void RequestScrub(TimelineTime time)
    {
        ExactScrubRequested?.Invoke(time);
        ScrubRequested?.Invoke(time.TotalSeconds);
    }

    void DrawRuler(Gui gui, LayoutNode canvas, TimelineDocument document)
    {
        var style = gui.ResolvePart("timeline-ruler");
        var color = style.GetColor("stroke") ?? Color.Transparent;
        var width = style.GetLength("stroke-width") ?? 1;
        DrawRulerTicks(gui, canvas, color, width);
        foreach (var marker in document.Markers)
        {
            DrawTimeLine(gui, canvas, marker.Time.TotalSeconds, color, width, RulerHeight);
        }
        if (_snapGuide is { } guide)
        {
            DrawTimeLine(gui, canvas, guide, color, width, _size.Y);
        }

        var playheadStyle = gui.ResolvePart("timeline-playhead");
        DrawTimeLine(gui, canvas, Playhead, playheadStyle.GetColor("stroke") ?? Color.Transparent,
            playheadStyle.GetLength("stroke-width") ?? 1, _size.Y);
    }

    void DrawRulerTicks(Gui gui, LayoutNode canvas, Color color, float width)
    {
        var step = RulerStep();
        var end = _frameStart + Math.Max(0, _size.X - HeaderWidth) / _frameScale;
        var first = Math.Ceiling(_frameStart / step) * step;
        var count = (int)Math.Clamp(Math.Ceiling(Math.Max(0, _size.X - HeaderWidth) / (step * _frameScale)) + 1,
            0, 10000);
        for (var i = 0; i < count; i++)
        {
            var time = first + i * step;
            if (time > end)
            {
                break;
            }
            var x = canvas.Rect.Position.X + HeaderWidth + (float)((time - _frameStart) * _frameScale);
            gui.DrawLine(new Vector2(x, canvas.Rect.Position.Y), new Vector2(x, canvas.Rect.Position.Y + RulerHeight),
                color, width);
        }
    }

    void DrawTimeLine(Gui gui, LayoutNode canvas, double time, Color color, float width, float height)
    {
        var x = HeaderWidth + (time - _frameStart) * _frameScale;
        if (x >= HeaderWidth && x <= _size.X)
        {
            gui.DrawLine(canvas.Rect.Position + new Vector2((float)x, 0),
                canvas.Rect.Position + new Vector2((float)x, height), color, width);
        }
    }
}
