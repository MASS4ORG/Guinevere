using System.Numerics;
using System.Runtime.CompilerServices;
using JetBrains.Annotations;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>A virtualized, styled timeline surface with a shared time viewport.</summary>
public sealed partial class TimelineCanvas
{
    internal const float HeaderWidth = 200;
    const float RulerHeight = 40;
    const float LabelBandHeight = 22;
    const float TrackHeight = 32;
    readonly List<(TimelineTrack Track, int Depth, int Row)> _rows = [];
    readonly List<(TimelineClip Clip, int Row)> _clips = [];
    readonly ConditionalWeakTable<TimelineTrack, TimelineClipIndex> _indexes = new();
    Vector2 _size;
    float _frameWidth;
    double _frameStart;
    double _frameScale;
    double _frameOffset;
    double _contentStart;
    double _contentEnd = 10;
    int _totalRows;
    TimelineTime _scrubTime;
    TimelineTime _playhead;
    Vector2? _marqueeStart;
    Vector2 _marqueeEnd;
    TimelineDocument? _selectionDocument;
    TimelineClip? _dragClip;
    TimelineTrack? _dragTrack;

    /// <summary>Gets the time and track viewport.</summary>
    public TimelineViewport Viewport { get; } = new();
    /// <summary>Gets the selected clip identities.</summary>
    public ISet<Guid> Selection { get; } = new HashSet<Guid>();
    /// <summary>Gets or sets whether alternating track row accents are drawn.</summary>
    [PublicAPI]
    public bool AlternateTrackRows { get; set; }
    /// <summary>Gets or sets whether clip borders are drawn.</summary>
    [PublicAPI]
    public bool ShowTrackBorders { get; set; }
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
        }
        DrawPinnedRuler(gui, canvas);
        DrawRegions(gui, canvas, document);
        DrawTimecode(gui);
        using (gui.Node(_size.X, BodyHeight).Absolute(0, RulerHeight).Enter())
        {
            gui.SetClipped(true);
            DrawTrackHeaders(gui, canvas);
            DrawGrid(gui, canvas);
            DrawClips(gui, canvas, document);
        }
        DrawOverlayLayer(gui, canvas);
        DrawScrollbars(gui, canvas);
        if (gui.Pass == Pass.Pass2Render)
        {
            PublishAccessibility(gui, canvas);
            ApplyGestureCursor(gui);
            TrackPointer(gui, canvas);
        }

        return canvas;
    }

    void Prepare(TimelineDocument document)
    {
        SynchronizeSelection(document);
        _rows.Clear();
        _clips.Clear();
        _frameStart = Viewport.Start;
        _frameScale = Viewport.PixelsPerSecond;
        _frameWidth = _size.X;
        FollowPlayback();
        FlattenRows(document.Tracks);
        _totalRows = _expandedRows.Count;
        ScrollTracksTo(Viewport.VerticalOffset);
        _frameOffset = Viewport.VerticalOffset;
        var first = Math.Min(_totalRows, (int)(_frameOffset / TrackHeight));
        var last = Math.Min(_totalRows, (int)Math.Ceiling((_frameOffset + BodyHeight) / TrackHeight));
        for (var row = first; row < last; row++)
        {
            AddTrack(row);
        }
        UpdateContentBounds(document);
        RaiseDraggedClips();
    }

    void FollowPlayback()
    {
        if (!FollowPlayhead || IsScrubbing || _size.X <= HeaderWidth) { return; }
        var width = TimeWidth / _frameScale;
        var position = Playhead - _frameStart;
        var limit = width * (1 - Math.Clamp(FollowLookahead, 0, 0.95));
        if (position >= 0 && position <= limit) { return; }
        Viewport.SetView(Playhead - limit, _frameScale);
        _frameStart = Viewport.Start;
    }

    void UpdateContentBounds(TimelineDocument document)
    {
        var content = ContentRange(document);
        _contentStart = content is null || !Viewport.AllowNegativeTime
            ? Viewport.MinimumTime
            : content.Value.Start.TotalSeconds;
        _contentEnd = content is null ? _contentStart + 10 :
            Math.Max(_contentStart + 1e-6, content.Value.End.TotalSeconds);
    }

    void AddTrack(int row)
    {
        var (track, depth, _, _, _) = _expandedRows[row];
        _rows.Add((track, depth, row));
        var width = TimeWidth;
        var index = _indexes.GetValue(track, static item => new TimelineClipIndex(item.Clips));
        var visible = new TimelineRange(TimelineTime.FromSeconds(_frameStart),
            TimelineTime.FromSeconds(width / _frameScale));
        foreach (var clip in index.Query(visible))
        {
            _clips.Add((clip, row));
        }
    }

}
