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
    const float HeaderWidth = 160;
    const float RowHeight = 32;
    readonly List<(TimelineCurveChannel Channel, int Row,
        TimelineKeyframe<double> Key, bool IncomingCubic)> _visible = [];
    Vector2 _size;
    TimelineKeyId? _drag;
    double _dragTime;
    double _dragValue;
    TimelineTime _dragDelta;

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

    /// <summary>Fits all channel keys to the view.</summary>
    public void Frame()
    {
        var keys = History.Channels.SelectMany(static c => c.Curve.Keys).ToArray();
        FitKeys(keys);
    }

    /// <summary>Fits selected keys in time and value, or all keys if the selection is empty.</summary>
    public void FrameSelection()
    {
        var keys = History.Channels.SelectMany(channel => channel.Curve.Keys.Where(key =>
            Selection.Count == 0 || Selection.Contains(new(channel.Id, key.Time)))).ToArray();
        FitKeys(keys);
    }

    void FitKeys(TimelineKeyframe<double>[] keys)
    {
        if (keys.Length == 0)
        {
            return;
        }

        var min = keys.Min(static k => k.Time.TotalSeconds);
        var max = keys.Max(static k => k.Time.TotalSeconds);
        Viewport.Fit(min - 0.1, max + 0.1, Math.Max(1, _size.X - HeaderWidth));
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
            DrawFrameGrid(gui, canvas);
            if (!DopeSheet)
            {
                DrawCurves(gui, canvas);
            }
        }
        if (DopeSheet)
        {
            DrawHeaders(gui);
        }

        foreach (var (channel, row, key, incomingCubic) in _visible)
        {
            DrawKey(gui, canvas, channel, row, key, incomingCubic);
        }

        DrawMarquee(gui, canvas);

        return canvas;
    }

    void Prepare()
    {
        _visible.Clear();
        var start = Viewport.Start;
        var end = Viewport.ToTime(Math.Max(0, _size.X - HeaderWidth));
        for (var row = 0; row < History.Channels.Length; row++)
        {
            if (DopeSheet && (row * RowHeight - VerticalOffset >= _size.Y ||
                (row + 1) * RowHeight - VerticalOffset <= 0))
            {
                continue;
            }

            var channel = History.Channels[row];
            var keys = channel.Curve.Keys;
            var low = FirstVisibleKey(channel, start);
            for (var i = low; i < keys.Length && keys[i].Time.TotalSeconds <= end; i++)
            {
                _visible.Add((channel, row, keys[i],
                    i > 0 && keys[i - 1].Interpolation == TimelineInterpolation.CubicHermite));
            }
        }
    }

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

    void DrawHeaders(Gui gui)
    {
        for (var row = 0; row < History.Channels.Length; row++)
        {
            var y = row * RowHeight - VerticalOffset;
            if (y >= _size.Y || y + RowHeight <= 0)
            {
                continue;
            }

            using var key = gui.ItemKey(History.Channels[row].Id);
            using var node = gui.StyledNode("timeline-header").Width(HeaderWidth).Height(RowHeight)
                .Absolute(0, (float)y).Enter();
            gui.DrawText(History.Channels[row].Name).HitTestVisible(false);
        }
    }

    float KeyY(int row, double value) => DopeSheet
        ? (float)(row * RowHeight - VerticalOffset + RowHeight / 2)
        : (float)(_size.Y / 2 - (value - ValueCenter) * Math.Max(0.000001, PixelsPerValue));

    void DrawKey(Gui gui, LayoutNode canvas, TimelineCurveChannel channel, int row,
        TimelineKeyframe<double> key, bool incomingCubic)
    {
        var identity = new TimelineKeyId(channel.Id, key.Time);
        var displayKey = PreviewKey(identity, key);
        var x = HeaderWidth + Viewport.ToPixel(displayKey.Time.TotalSeconds);
        var y = KeyY(row, displayKey.Value);
        using var keyScope = gui.ItemKey(identity);
        var node = gui.StyledNode("timeline-clip", modifiers: Selection.Contains(identity) ? ["selected"] : [])
            .Width(10).Height(10).Absolute((float)x - 5, y - 5).Cursor(PointerCursor.Move);
        AttachKeyInput(gui, canvas, node, identity);
        if (!DopeSheet && Selection.Contains(identity))
        {
            if (key.Interpolation == TimelineInterpolation.CubicHermite)
            {
                DrawTangent(gui, canvas, identity, displayKey, x, y, false);
            }
            if (incomingCubic)
            {
                DrawTangent(gui, canvas, identity, displayKey, x, y, true);
            }
        }
        if (!DopeSheet && Selection.Contains(identity))
        {
            using var label = gui.Node(100, 20).Absolute((float)x + 8, y - 20).HitTestVisible(false).Enter();
            gui.DrawText(FormatValue(displayKey.Value)).HitTestVisible(false);
        }
    }

    void AttachKeyInput(Gui gui, LayoutNode canvas, LayoutNode node, TimelineKeyId identity)
    {
        node.On<PointerDownEvent>(e =>
        {
            if (e.Button != MouseButton.Left)
            {
                return;
            }

            var ctrl = gui.Input.IsKeyDown(KeyboardKey.LeftControl) || gui.Input.IsKeyDown(KeyboardKey.RightControl);
            var shift = gui.Input.IsKeyDown(KeyboardKey.LeftShift) || gui.Input.IsKeyDown(KeyboardKey.RightShift);
            if (shift && _selectionAnchor is { } anchor)
            {
                SelectRange(anchor, identity, ctrl);
            }
            else if (ctrl)
            {
                if (!Selection.Remove(identity))
                {
                    Selection.Add(identity);
                }
            }
            else if (!Selection.Contains(identity))
            {
                Selection.Select(identity);
            }
            _selectionAnchor = identity;

            gui.Focus.RequestFocus(canvas.Id, FocusReason.Mouse);
            e.StopPropagation();
        });
        node.On<DragStartEvent>(e =>
        {
            if (e.Button == MouseButton.Left && Selection.Contains(identity))
            {
                _drag = identity;
                _dragDelta = TimelineTime.Zero;
                _dragTime = 0;
                _dragValue = 0;
                History.ClearPreview(this);
                UpdateDrag(canvas, e);
                gui.RequestCursor(DopeSheet ? PointerCursor.ResizeHorizontal : PointerCursor.Move);
                gui.RequestFrame();
                e.StopPropagation();
            }
        });
        node.On<DragMoveEvent>(e =>
        {
            if (_drag is not null && e.Button == MouseButton.Left)
            {
                UpdateDrag(canvas, e);
                gui.RequestCursor(PointerCursor.Move);
                gui.RequestFrame();
                e.StopPropagation();
            }
        });
        node.On<DragEndEvent>(e =>
        {
            if (_drag is null || e.Button != MouseButton.Left)
            {
                return;
            }

            UpdateDrag(canvas, e);
            if (Math.Abs(_dragTime) > 1e-9 || Math.Abs(_dragValue) > 1e-9)
            {
                TryEdit(() => History.Transform(Selection, TimelineTime.Zero, 1, _dragDelta, _dragValue,
                    Viewport.Place));
            }

            _drag = null; _dragTime = 0; _dragValue = 0;
            _dragDelta = TimelineTime.Zero;
            History.ClearPreview(this);
            e.StopPropagation();
        });
    }

    void UpdateDrag(LayoutNode canvas, DragEvent e)
    {
        var delta = canvas.ScreenToLocal(e.Position) - canvas.ScreenToLocal(e.Origin);
        if (_drag is not { } anchor)
        {
            return;
        }
        var requested = anchor.Time + TimelineTime.FromSeconds(delta.X / Viewport.PixelsPerSecond);
        var offset = Viewport.Place(requested) - anchor.Time;
        if (Selection.Count > 0)
        {
            offset = Viewport.PlacementDelta(Selection.Min(static key => key.Time), offset);
        }
        var value = DopeSheet ? 0 : -delta.Y / Math.Max(0.000001, PixelsPerValue);
        UpdatePreview(offset, value);
    }

    void TryEdit(Action edit)
    {
        try { edit(); }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or OverflowException)
        { EditRejected?.Invoke(error.Message); }
    }
}
