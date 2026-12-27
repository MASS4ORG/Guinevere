using System.Collections.Immutable;
using System.Numerics;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Provides transient curve samples and selection gestures.</summary>
public sealed partial class TimelineCurveEditor
{
    TimelineKeyId? _selectionAnchor;
    TimelineKeyId? _tangentDrag;
    Vector2? _marqueeOrigin;
    Vector2 _marqueeEnd;
    TimelineKeyId[] _marqueeSelection = [];

    void UpdatePreview(TimelineTime delta, double value)
    {
        try
        {
            var previewKeys = new Dictionary<TimelineKeyId, TimelineKeyframe<double>>();
            var next = History.Channels.Select(channel =>
            {
                var touched = false;
                var keys = channel.Curve.Keys.Select(key =>
                {
                    var identity = new TimelineKeyId(channel.Id, key.Time);
                    if (!Selection.Contains(identity)) { return key; }
                    touched = true;
                    // A pure value move leaves off-frame keys where they are.
                    var time = delta == TimelineTime.Zero ? key.Time : Viewport.Place(key.Time + delta);
                    var preview = key with { Time = time, Value = key.Value + value };
                    previewKeys.Add(identity, preview);
                    return preview;
                }).ToArray();
                return touched ? channel with { Curve = new TimelineCurve<double>(keys, channel.Semantics) } : channel;
            }).ToImmutableArray();
            _dragValue = value;
            _dragMoved = Math.Abs(value) > 1e-9 || previewKeys.Any(static item => item.Key.Time != item.Value.Time);
            History.SetPreview(this, next, previewKeys);
        }
        catch (ArgumentException)
        {
            // Keep the last valid preview while a key would collide with another key.
        }
    }

    void UpdateTangentPreview(TimelineKeyId id, bool incoming, double value)
    {
        if (!double.IsFinite(value)) { return; }
        _tangentDrag = id;
        var original = History.Channels.Single(channel => channel.Id == id.ChannelId).Curve.Keys
            .Single(key => key.Time == id.Time);
        var key = incoming ? original with { InTangent = value } : original with { OutTangent = value };
        var channels = History.Channels.Select(channel => channel.Id == id.ChannelId ? channel with
        {
            Curve = new TimelineCurve<double>(channel.Curve.Keys.Select(item => item.Time == id.Time ? key : item),
                channel.Semantics)
        } : channel).ToImmutableArray();
        History.SetPreview(this, channels, new Dictionary<TimelineKeyId, TimelineKeyframe<double>> { [id] = key });
    }

    void SelectRange(TimelineKeyId from, TimelineKeyId to, bool additive)
    {
        var keys = ShownKeys().Select(static item => item.Id).ToArray();
        var first = Array.IndexOf(keys, from);
        var last = Array.IndexOf(keys, to);
        if (!additive) { Selection.Clear(); }
        if (first < 0 || last < 0) { Selection.Add(to); return; }
        for (var i = Math.Min(first, last); i <= Math.Max(first, last); i++) { Selection.Add(keys[i]); }
    }

    void AttachMarquee(Gui gui, LayoutNode canvas)
    {
        canvas.On<PointerDownEvent>(e =>
        {
            if (e.Button != MouseButton.Left || e.TargetId != canvas.Id) { return; }
            var point = canvas.ScreenToLocal(e.Position) - canvas.Rect.Position;
            if (point.X < HeaderWidth) { return; }
            var additive = gui.Input.IsKeyDown(KeyboardKey.LeftControl) ||
                gui.Input.IsKeyDown(KeyboardKey.RightControl) || gui.Input.IsKeyDown(KeyboardKey.LeftShift) ||
                gui.Input.IsKeyDown(KeyboardKey.RightShift);
            _marqueeSelection = additive ? [.. Selection] : [];
            if (!additive) { Selection.Clear(); }
            _marqueeOrigin = point;
            _marqueeEnd = point;
            gui.Focus.RequestFocus(canvas.Id, FocusReason.Mouse);
            e.StopPropagation();
        });
        // Without a drag start listener the pointer is never captured and no move events arrive.
        canvas.On<DragStartEvent>(Extend);
        canvas.On<DragMoveEvent>(Extend);
        canvas.On<PointerUpEvent>(e =>
        {
            if (_marqueeOrigin is null || e.Button != MouseButton.Left) { return; }
            UpdateMarquee(canvas, e.Position);
            _marqueeOrigin = null;
            e.StopPropagation();
        });

        void Extend(DragEvent e)
        {
            if (_marqueeOrigin is null || e.Button != MouseButton.Left) { return; }
            UpdateMarquee(canvas, e.Position);
            gui.RequestFrame();
            e.StopPropagation();
        }
    }

    void UpdateMarquee(LayoutNode canvas, Vector2 position)
    {
        _marqueeEnd = canvas.ScreenToLocal(position) - canvas.Rect.Position;
        var origin = _marqueeOrigin!.Value;
        var low = Vector2.Min(origin, _marqueeEnd);
        var high = Vector2.Max(origin, _marqueeEnd);
        Selection.Clear();
        Selection.UnionWith(_marqueeSelection);
        foreach (var (channel, row, key, _) in _visible)
        {
            var x = HeaderWidth + Viewport.ToPixel(key.Time.TotalSeconds);
            var y = DopeSheet ? LaneY(row) + RowHeight / 2 : KeyY(key.Value);
            if (x + 5 >= low.X && x - 5 <= high.X && y + 5 >= low.Y && y - 5 <= high.Y)
            {
                Selection.Add(new(channel.Id, key.Time));
            }
        }
    }

    void DrawMarquee(Gui gui, LayoutNode canvas)
    {
        if (gui.Pass != Pass.Pass2Render || _marqueeOrigin is not { } origin) { return; }
        var low = canvas.Rect.Position + Vector2.Min(origin, _marqueeEnd);
        var high = canvas.Rect.Position + Vector2.Max(origin, _marqueeEnd);
        var style = gui.ResolvePart("timeline-marquee");
        var rect = new Rect(low.X, low.Y, high.X - low.X, high.Y - low.Y);
        gui.DrawRectFilled(rect, style.GetColor("background-color") ?? Color.Transparent);
        gui.DrawRectBorder(rect, style.GetColor("border-color") ?? Color.Transparent,
            style.GetLength("border-width") ?? 1);
    }
}
