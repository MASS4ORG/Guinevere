using System.Numerics;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Draws keyframes and moves them with the pointer.</summary>
public sealed partial class TimelineCurveEditor
{
    const float KeyRadius = 5;
    const float LabelWidth = 100;

    void DrawKey(Gui gui, LayoutNode canvas, TimelineCurveChannel channel, int row,
        TimelineKeyframe<double> key, bool incomingCubic)
    {
        var identity = new TimelineKeyId(channel.Id, key.Time);
        var displayKey = History.PreviewKey(identity, key);
        var x = (float)Viewport.ToPixel(displayKey.Time.TotalSeconds);
        var y = DopeSheet ? LaneY(row) + RowHeight / 2 : KeyY(displayKey.Value);
        var selected = Selection.Contains(identity);
        var color = ChannelColor(gui, channel, row);
        using var keyScope = gui.ItemKey(identity);
        if (!DopeSheet && selected)
        {
            DrawTangents(gui, canvas, identity, displayKey, new(HeaderWidth + x, y), incomingCubic, color);
        }
        var node = gui.Node(KeyReach * 2, KeyReach * 2).Absolute(x - KeyReach, y - KeyReach)
            .Cursor(DopeSheet ? PointerCursor.ResizeHorizontal : PointerCursor.Move);
        AttachKeyInput(gui, canvas, node, identity);
        using (node.Enter())
        {
            DrawKeyGlyph(gui, node, identity, color, selected);
        }
        // Several labels would pile up over each other.
        if (!DopeSheet && selected && _drag is null && Selection.Count == 1)
        {
            DrawValueLabel(gui, displayKey.Value, x, y);
        }
    }

    void DrawTangents(Gui gui, LayoutNode canvas, TimelineKeyId identity, TimelineKeyframe<double> key,
        Vector2 point, bool incomingCubic, Color color)
    {
        if (key.Interpolation == TimelineInterpolation.CubicHermite)
        {
            DrawTangent(gui, canvas, identity, key, point.X, point.Y, false, color);
        }
        if (incomingCubic)
        {
            DrawTangent(gui, canvas, identity, key, point.X, point.Y, true, color);
        }
    }

    void DrawKeyGlyph(Gui gui, LayoutNode node, TimelineKeyId identity, Color color, bool selected)
    {
        if (gui.Pass != Pass.Pass2Render) { return; }
        var state = _drag == identity ? StyleState.Active :
            gui.GetInteractable(node).OnHover() ? StyleState.Hover : StyleState.None;
        var style = gui.ResolvePart("timeline-key", state, selected ? ["selected"] : []);
        var center = new Vector2(node.Rect.X + KeyReach, node.Rect.Y + KeyReach);
        if (style.GetColor("border-color") is { } border)
        {
            TimelineGlyphs.Diamond(gui, center, KeyRadius + (style.GetLength("border-width") ?? 1) + 0.5f, border);
        }
        if (style.GetColor("background-color") is { } tint)
        {
            color = Color.Lerp(color, Color.FromArgb(255, tint.R, tint.G, tint.B), tint.A / 255f);
        }
        TimelineGlyphs.Diamond(gui, center, KeyRadius, color);
    }

    // Sits right of the key, or left of it where the right edge would cut it.
    void DrawValueLabel(Gui gui, double value, float x, float y)
    {
        var flipped = x + 8 + LabelWidth > PlotWidth && x - 8 - LabelWidth >= 0;
        using var label = gui.Node(LabelWidth, 16)
            .Absolute(flipped ? x - 8 - LabelWidth : x + 8, y < 22 ? y + 4 : y - 20)
            .AlignContentX(flipped ? 1 : 0).HitTestVisible(false).Enter();
        gui.DrawText(FormatValue(value), 11).HitTestVisible(false);
    }

    void DrawDragReadout(Gui gui)
    {
        if (_drag is not { } anchor) { return; }
        var row = 0;
        while (row < History.Channels.Length && History.Channels[row].Id != anchor.ChannelId) { row++; }
        var original = row < History.Channels.Length
            ? History.Channels[row].Curve.Keys.FirstOrDefault(key => key.Time == anchor.Time)
            : null;
        if (original is null) { return; }
        var shown = History.PreviewKey(anchor, original);
        var text = TimelineCanvas.FormatTime(shown.Time.TotalSeconds, TimeFormat, Viewport.FrameRate, SampleRate);
        if (!DopeSheet) { text += "  " + FormatValue(shown.Value); }
        var x = HeaderWidth + (float)Viewport.ToPixel(shown.Time.TotalSeconds);
        var y = DopeSheet ? LaneY(row) + RowHeight / 2 : KeyY(shown.Value);
        const float width = 130;
        const float height = 18;
        var left = x + 12 + width > HeaderWidth + PlotWidth ? x - 12 - width : x + 12;
        using var readout = gui.StyledNode("timeline-readout").Width(width).Height(height)
            .Absolute(left, Math.Clamp(y - height - 6, 0, Math.Max(0, _size.Y - height))).AlignContent(0.5f)
            .HitTestVisible(false).Enter();
        gui.DrawText(text, 11).HitTestVisible(false);
    }

    void ApplyDragCursor(Gui gui)
    {
        if (_drag is not null) { gui.RequestCursor(DopeSheet ? PointerCursor.ResizeHorizontal : PointerCursor.Move); }
        else if (_tangentDrag is not null) { gui.RequestCursor(PointerCursor.Move); }
    }

    void AttachKeyInput(Gui gui, LayoutNode canvas, LayoutNode node, TimelineKeyId identity)
    {
        node.On<PointerDownEvent>(e =>
        {
            if (e.Button != MouseButton.Left) { return; }
            PressKey(gui, identity);
            gui.Focus.RequestFocus(canvas.Id, FocusReason.Mouse);
            e.StopPropagation();
        });
        node.On<DragStartEvent>(e =>
        {
            if (e.Button != MouseButton.Left || !Selection.Contains(identity)) { return; }
            _drag = identity;
            _dragMoved = false;
            History.ClearPreview(this);
            UpdateDrag(gui, canvas, e);
            e.StopPropagation();
        });
        node.On<DragMoveEvent>(e =>
        {
            if (_drag is null || e.Button != MouseButton.Left) { return; }
            UpdateDrag(gui, canvas, e);
            e.StopPropagation();
        });
        node.On<DragEndEvent>(e =>
        {
            if (_drag is null || e.Button != MouseButton.Left) { return; }
            UpdateDrag(gui, canvas, e);
            CommitDrag();
            e.StopPropagation();
        });
    }

    void PressKey(Gui gui, TimelineKeyId identity)
    {
        var ctrl = IsControlDown(gui);
        if (IsShiftDown(gui) && _selectionAnchor is { } anchor)
        {
            SelectRange(anchor, identity, ctrl);
        }
        else if (ctrl)
        {
            if (!Selection.Remove(identity)) { Selection.Add(identity); }
        }
        else if (!Selection.Contains(identity))
        {
            Selection.Select(identity);
        }
        _selectionAnchor = identity;
    }

    static bool IsControlDown(Gui gui) =>
        gui.Input.IsKeyDown(KeyboardKey.LeftControl) || gui.Input.IsKeyDown(KeyboardKey.RightControl);

    static bool IsShiftDown(Gui gui) =>
        gui.Input.IsKeyDown(KeyboardKey.LeftShift) || gui.Input.IsKeyDown(KeyboardKey.RightShift);

    void UpdateDrag(Gui gui, LayoutNode canvas, DragEvent e)
    {
        gui.RequestFrame();
        if (_drag is not { } anchor) { return; }
        var delta = canvas.ScreenToLocal(e.Position) - canvas.ScreenToLocal(e.Origin);
        // Shift keeps only the dominant axis of a curve move.
        var constrain = !DopeSheet && IsShiftDown(gui);
        var alongValue = constrain && Math.Abs(delta.Y) > Math.Abs(delta.X);
        var offset = alongValue ? TimelineTime.Zero : DragOffset(anchor, delta.X);
        var still = DopeSheet || constrain && !alongValue;
        UpdatePreview(offset, still ? 0 : -delta.Y / Math.Max(0.000001, PixelsPerValue));
    }

    // The anchor lands on a frame, and no selected key crosses the earliest allowed time.
    TimelineTime DragOffset(TimelineKeyId anchor, float pixels)
    {
        var requested = anchor.Time + TimelineTime.FromSeconds(pixels / Viewport.PixelsPerSecond);
        var offset = Viewport.Place(requested) - anchor.Time;
        var selected = ShownKeys().Where(item => Selection.Contains(item.Id)).ToArray();
        return selected.Length > 0
            ? Viewport.PlacementDelta(selected.Min(static item => item.Id.Time), offset)
            : offset;
    }

    // Commits exactly the previewed channels, so release never differs from what was shown.
    void CommitDrag()
    {
        var moved = Selection.Select(id => (Old: id, New: PreviewIdentity(id))).ToArray();
        if (_dragMoved)
        {
            TryEdit(() =>
            {
                History.CommitPreview(this);
                Selection.Clear();
                Selection.UnionWith(moved.Select(static item => item.New));
            });
        }
        _drag = null;
        _dragValue = 0;
        History.ClearPreview(this);
    }

    TimelineKeyId PreviewIdentity(TimelineKeyId id) =>
        new(id.ChannelId, History.PreviewKey(id, new(id.Time, 0, 0, 0)).Time);
}
