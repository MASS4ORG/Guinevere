using System.Numerics;

namespace Guinevere.Timeline;

/// <summary>Draws the header column: curve channel toggles, dope sheet lanes and their scrollbar.</summary>
public sealed partial class TimelineCurveEditor
{
    const float ChannelHeight = 24;
    const int PaletteSize = 6;
    double _channelOffset;
    Vector2? _hover;

    Color ChannelColor(Gui gui, TimelineCurveChannel channel, int index) => CurveStroke(gui, channel, index).Color;

    static (Color Color, float Width) CurveStroke(Gui gui, TimelineCurveChannel channel, int index)
    {
        var style = gui.ResolvePart("timeline-curve", modifiers: [$"c{index % PaletteSize}"]);
        return (channel.Color ?? style.GetColor("stroke") ?? Color.White, style.GetLength("stroke-width") ?? 1.5f);
    }

    void DrawChannelList(Gui gui, LayoutNode canvas)
    {
        var column = gui.Node(HeaderWidth, _size.Y).Absolute(0, 0);
        column.On<ScrollEvent>(e =>
        {
            ScrollChannels(e.Delta);
            gui.RequestFrame();
            e.PreventDefault();
            e.StopPropagation();
        });
        using var scope = column.Enter();
        gui.SetClipped(true);
        ScrollChannels(0);
        for (var row = 0; row < History.Channels.Length; row++)
        {
            var y = (float)(row * ChannelHeight - _channelOffset);
            if (y >= _size.Y || y + ChannelHeight <= 0) { continue; }
            DrawChannel(gui, canvas, History.Channels[row], row, y);
        }
    }

    void ScrollChannels(float wheel) => _channelOffset = Math.Clamp(_channelOffset - wheel * ChannelHeight, 0,
        Math.Max(0, History.Channels.Length * ChannelHeight - _size.Y));

    void DrawChannel(Gui gui, LayoutNode canvas, TimelineCurveChannel channel, int row, float y)
    {
        using var key = gui.ItemKey(channel.Id);
        var hidden = HiddenChannels.Contains(channel.Id);
        var node = gui.StyledNode("timeline-header", modifiers: hidden ? ["hidden"] : [])
            .Width(HeaderWidth).Height(ChannelHeight - 1).Absolute(0, y).Cursor(PointerCursor.Hand);
        node.On<PointerDownEvent>(e =>
        {
            if (e.Button != MouseButton.Left) { return; }
            var solo = IsControlDown(gui) || gui.Input.IsKeyDown(KeyboardKey.LeftAlt) ||
                gui.Input.IsKeyDown(KeyboardKey.RightAlt);
            ToggleChannel(channel.Id, solo);
            gui.Focus.RequestFocus(canvas.Id, FocusReason.Mouse);
            gui.RequestFrame();
            e.StopPropagation();
        });
        using var scope = node.Enter();
        var value = PlayheadTime is { } time
            ? FormatValue(History.PreviewChannels[row].Curve.Evaluate(time))
            : null;
        var valueWidth = value is null ? 0 : 60;
        DrawRowText(gui, channel.Name, 24, HeaderWidth - 32 - valueWidth, ChannelHeight - 1, 0);
        if (value is not null)
        {
            using var item = gui.ItemKey("value");
            DrawRowText(gui, value, HeaderWidth - valueWidth - 8, valueWidth, ChannelHeight - 1, 1);
        }
        if (gui.Pass != Pass.Pass2Render) { return; }
        var swatch = new Rect(node.Rect.X + 8, node.Rect.Y + (ChannelHeight - 1 - 10) / 2, 10, 10);
        var color = ChannelColor(gui, channel, row);
        if (hidden) { gui.DrawRectBorder(swatch, color, 1); }
        else { gui.DrawRect(swatch, color); }
    }

    static void DrawRowText(Gui gui, string text, float x, float width, float height, float align)
    {
        using var label = gui.Node(width, height).Absolute(x, 0).AlignContent(align, 0.5f).HitTestVisible(false)
            .Enter();
        gui.SetClipped(true);
        gui.DrawText(text).HitTestVisible(false);
    }

    // Solo hides every other channel, or shows all again when this one is already alone.
    void ToggleChannel(Guid id, bool solo)
    {
        if (solo)
        {
            var others = History.Channels.Select(static channel => channel.Id).Where(other => other != id).ToArray();
            var alone = HiddenChannels.SetEquals(others);
            HiddenChannels.Clear();
            if (!alone) { HiddenChannels.UnionWith(others); }
        }
        else if (!HiddenChannels.Remove(id))
        {
            HiddenChannels.Add(id);
        }

        // Invisible keys must not be left for Delete or a drag to change.
        Selection.RemoveWhere(key => HiddenChannels.Contains(key.ChannelId));
        FitValues([.. ShownKeys().Select(static item => item.Key)]);
    }

    void DrawLanes(Gui gui)
    {
        var hovered = _hover is { } point ? (int)Math.Floor((point.Y + VerticalOffset) / RowHeight) : -1;
        for (var row = 0; row < History.Channels.Length; row++)
        {
            if (!IsLaneInView(row)) { continue; }
            var channel = History.Channels[row];
            using var key = gui.ItemKey(channel.Id);
            DrawLaneRow(gui, row, row == hovered);
            var modifiers = new List<string>();
            if (row == hovered) { modifiers.Add("hot"); }
            if (channel.Curve.Keys.Any(item => Selection.Contains(new(channel.Id, item.Time))))
            {
                modifiers.Add("selected");
            }
            using var header = gui.StyledNode("timeline-header", modifiers: modifiers).Width(HeaderWidth)
                .Height(RowHeight - 2).Absolute(0, LaneY(row) + 1).Enter();
            DrawRowText(gui, channel.Name, 12, HeaderWidth - 20, RowHeight - 2, 0);
            if (gui.Pass != Pass.Pass2Render) { continue; }
            var rect = gui.CurrentNode.Rect;
            gui.DrawRect(new Rect(rect.X, rect.Y, 4, rect.H), ChannelColor(gui, channel, row));
        }
    }

    void DrawLaneRow(Gui gui, int row, bool hot)
    {
        using var background = gui.StyledNode("timeline-track-row", modifiers: hot ? ["hot"] : []).Width(_size.X)
            .Height(RowHeight - 2).Absolute(0, LaneY(row) + 1).HitTestVisible(false).Enter();
    }

    void DrawLaneScrollbar(Gui gui, LayoutNode canvas)
    {
        var range = LaneScrollRange;
        if (range <= 0) { return; }
        var thumb = TimelineCanvas.ThumbLength(_size.Y, (float)(range + _size.Y));
        TimelineCanvas.DrawScrollbar(gui, canvas, horizontal: false, _size.X - TimelineCanvas.ScrollbarSize, 0,
            _size.Y, thumb, 0, range, () => VerticalOffset, ScrollLanesTo);
    }

    void ScrollLanesTo(double offset) => VerticalOffset = Math.Clamp(offset, 0, LaneScrollRange);

    // Stored after drawing, so both passes of the next frame build from the same pointer position.
    void TrackPointer(Gui gui, LayoutNode canvas)
    {
        Vector2? pointer = canvas.GetInteractable().OnHover()
            ? canvas.ScreenToLocal(gui.Input.MousePosition) - canvas.Rect.Position
            : null;
        if (pointer == _hover) { return; }
        _hover = pointer;
        gui.RequestFrame();
    }
}
