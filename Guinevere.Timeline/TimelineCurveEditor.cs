using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using JetBrains.Annotations;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>A shared-viewport scalar curve and keyframe lane editor.</summary>
[PublicAPI]
public sealed partial class TimelineCurveEditor
{
    const float HeaderWidth = TimelineCanvas.HeaderWidth;
    const float RowHeight = 32;
    // Half the pointer target of a key.
    const float KeyReach = 7;
    readonly List<(TimelineCurveChannel Channel, int Row,
        TimelineKeyframe<double> Key, bool IncomingCubic)> _visible = [];
    Vector2 _size;
    TimelineKeyId? _drag;
    double _dragValue;
    bool _dragMoved;

    /// <summary>Creates an editor over shared history, viewport, and selection.</summary>
    public TimelineCurveEditor(TimelineCurveEditorHistory history, TimelineViewport? viewport = null,
        TimelineKeySelection? selection = null)
    {
        History = history;
        Viewport = viewport ?? new TimelineViewport();
        Selection = selection ?? new TimelineKeySelection();
    }

    /// <summary>Gets the shared curve history.</summary>
    public TimelineCurveEditorHistory History { get; }
    /// <summary>Gets the shared horizontal time viewport.</summary>
    public TimelineViewport Viewport { get; }
    /// <summary>Gets the shared key selection.</summary>
    public TimelineKeySelection Selection { get; }
    /// <summary>Gets or sets whether the editor shows keyframe lanes instead of curves.</summary>
    public bool DopeSheet { get; set; }
    /// <summary>Gets or sets the lane scroll offset independently of the shared time viewport.</summary>
    public double VerticalOffset { get; set; }
    /// <summary>Gets or sets the value at the center of the curve view.</summary>
    public double ValueCenter { get; set; }
    /// <summary>Gets or sets vertical pixels per value unit.</summary>
    public double PixelsPerValue { get; set; } = 50;
    /// <summary>Gets or sets the time of the displayed playhead, or null to hide it.</summary>
    public TimelineTime? PlayheadTime { get; set; }
    /// <summary>Gets or sets how times are written and how the frame grid is spaced; match the canvas.</summary>
    public TimelineTimeFormat TimeFormat { get; set; }
    /// <summary>Gets or sets the sample rate used when times are written as samples.</summary>
    public double SampleRate { get; set; } = 48000;
    /// <summary>Gets the channel identities not shown in curve mode.</summary>
    public ISet<Guid> HiddenChannels { get; } = new HashSet<Guid>();
    /// <summary>Formats displayed values.</summary>
    public Func<double, string> FormatValue { get; set; } = static value => value.ToString("0.###",
        CultureInfo.InvariantCulture);
    /// <summary>Receives rejected edit descriptions.</summary>
    public Action<string>? EditRejected { get; set; }
    /// <summary>Gets the number of visible key nodes in the most recent frame.</summary>
    public int VisibleKeyCount => _visible.Count;
    /// <summary>Gets transient curve values during a gesture, without adding an undo entry.</summary>
    public ImmutableArray<TimelineCurveChannel> PreviewChannels => History.PreviewChannels;
    /// <summary>Gets whether this view has a key or tangent gesture in progress.</summary>
    public bool IsEditing => _drag is not null || _tangentDrag is not null;

    float PlotWidth => Math.Max(0, _size.X - HeaderWidth -
        (LaneScrollRange > 0 ? TimelineCanvas.ScrollbarSize : 0));

    // An overflowing dope sheet scrolls one empty row past its last lane.
    double LaneScrollRange => DopeSheet && History.Channels.Length * RowHeight > _size.Y && _size.Y > 0
        ? (History.Channels.Length + 1) * RowHeight - _size.Y
        : 0;

    bool IsHidden(TimelineCurveChannel channel) => !DopeSheet && HiddenChannels.Contains(channel.Id);

    IEnumerable<(TimelineKeyId Id, TimelineKeyframe<double> Key)> ShownKeys() =>
        History.Channels.Where(channel => !IsHidden(channel)).SelectMany(static channel =>
            channel.Curve.Keys.Select(key => (new TimelineKeyId(channel.Id, key.Time), key)));

    /// <summary>Fits the keys of all visible channels to the view.</summary>
    public void Frame() => FitKeys([.. ShownKeys().Select(static item => item.Key)]);

    /// <summary>Fits selected keys in time and value, or all visible keys if the selection is empty.</summary>
    public void FrameSelection() => FitKeys([.. ShownKeys()
        .Where(item => Selection.Count == 0 || Selection.Contains(item.Id)).Select(static item => item.Key)]);

    void FitKeys(TimelineKeyframe<double>[] keys)
    {
        if (keys.Length == 0)
        {
            return;
        }

        var min = keys.Min(static k => k.Time.TotalSeconds);
        var max = keys.Max(static k => k.Time.TotalSeconds);
        Viewport.Fit(min - 0.1, max + 0.1, Math.Max(1, PlotWidth));
        FitValues(keys);
    }

    void FitValues(TimelineKeyframe<double>[] keys)
    {
        if (keys.Length == 0)
        {
            return;
        }

        var low = keys.Min(static k => k.Value);
        var high = keys.Max(static k => k.Value);
        ValueCenter = (low + high) / 2;
        PixelsPerValue = Math.Clamp(Math.Max(1, _size.Y - 40) / Math.Max(0.1, high - low), 0.000001, 1000000);
    }

    /// <summary>Draws the editor in both GUI passes.</summary>
    public LayoutNode Draw(Gui gui, string? id = null, [CallerFilePath] string filePath = "",
        [CallerLineNumber] int lineNumber = 0)
    {
        TimelineStyles.Ensure(gui);
        var canvas = gui.StyledNode("timeline-canvas", id: id, filePath: filePath, lineNumber: lineNumber)
            .Expand().BlockInput();
        using var scope = canvas.Enter();
        gui.SetClipped(true);
        AttachInput(gui, canvas);
        AttachMarquee(gui, canvas);
        if (gui.Pass == Pass.Pass1Build)
        {
            Prepare();
        }
        else
        {
            gui.RegisterFocusable(claimsArrowKeys: true);
            if (_size != canvas.Rect.Size) { _size = canvas.Rect.Size; gui.RequestFrame(); }
        }
        if (DopeSheet) { DrawLanes(gui); }
        DrawPlot(gui, canvas);
        DrawOverlay(gui, canvas);
        if (DopeSheet) { DrawLaneScrollbar(gui, canvas); }
        else { DrawChannelList(gui, canvas); }
        if (gui.Pass == Pass.Pass2Render)
        {
            ApplyDragCursor(gui);
            TrackPointer(gui, canvas);
        }

        return canvas;
    }

    // Everything timed lives in this clipped node, so nothing draws or takes the pointer over the header column.
    void DrawPlot(Gui gui, LayoutNode canvas)
    {
        using var plot = gui.Node(PlotWidth, _size.Y).Absolute(HeaderWidth, 0).HitTestVisible(false).Enter();
        gui.SetClipped(true);
        DrawBackdrop(gui, canvas);
        foreach (var (channel, row, key, incomingCubic) in _visible)
        {
            DrawKey(gui, canvas, channel, row, key, incomingCubic);
        }
    }

    void Prepare()
    {
        _visible.Clear();
        VerticalOffset = Math.Clamp(VerticalOffset, 0, _size.Y > 0 ? LaneScrollRange : double.MaxValue);
        var margin = KeyReach / Viewport.PixelsPerSecond;
        var start = Viewport.Start - margin;
        var end = Viewport.ToTime(PlotWidth) + margin;
        for (var row = 0; row < History.Channels.Length; row++)
        {
            var channel = History.Channels[row];
            if (IsHidden(channel) || DopeSheet && !IsLaneInView(row))
            {
                continue;
            }

            AddVisibleKeys(channel, row, start, end);
        }
    }

    void AddVisibleKeys(TimelineCurveChannel channel, int row, double start, double end)
    {
        var keys = channel.Curve.Keys;
        for (var i = FirstVisibleKey(channel, start); i < keys.Length && keys[i].Time.TotalSeconds <= end; i++)
        {
            _visible.Add((channel, row, keys[i],
                i > 0 && keys[i - 1].Interpolation == TimelineInterpolation.CubicHermite));
        }
    }

    bool IsLaneInView(int row) => row * RowHeight - VerticalOffset < _size.Y &&
        (row + 1) * RowHeight - VerticalOffset > 0;

    static int FirstVisibleKey(TimelineCurveChannel channel, double start)
    {
        var keys = channel.Curve.Keys;
        var low = 0;
        var high = keys.Length;
        while (low < high)
        {
            var mid = low + (high - low) / 2;
            if (keys[mid].Time.TotalSeconds < start)
            {
                low = mid + 1;
            }
            else
            {
                high = mid;
            }
        }
        return low;
    }

    float KeyY(double value) =>
        (float)(_size.Y / 2 - (value - ValueCenter) * Math.Max(0.000001, PixelsPerValue));

    float LaneY(int row) => (float)(row * RowHeight - VerticalOffset);

    void TryEdit(Action edit)
    {
        try { edit(); }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or OverflowException)
        { EditRejected?.Invoke(error.Message); }
    }
}
