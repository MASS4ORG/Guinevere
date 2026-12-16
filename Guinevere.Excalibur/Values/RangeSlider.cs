using System.Runtime.CompilerServices;

namespace Guinevere;

public static partial class ControlsExtensions
{
    /// <summary>Distance below which two thumb positions count as the same value.</summary>
    const float RangeSliderTolerance = 1e-5f;

    static readonly string[] RangeSliderClass = ["range"];

    sealed class RangeSliderState
    {
        public bool Dragging;

        /// <summary>The thumb that pointer drags and arrow keys move: the high one when true.</summary>
        public bool High;
    }

    /// <summary>
    /// A slider with two thumbs selecting an interval. The caller owns both values (like <c>Slider</c>), the thumbs
    /// never cross, and a press moves the thumb nearest the pointer and keeps scrubbing it even when the pointer
    /// leaves the widget. While focused, the arrows move the last-used thumb by one <paramref name="step"/>, Home
    /// moves the low thumb to <paramref name="min"/> and End the high thumb to <paramref name="max"/>. It is styled as
    /// a <c>slider</c> with the <c>range</c> class, so the <c>track</c>, <c>fill</c> (between the thumbs) and
    /// <c>thumb</c> parts (<c>:focus</c> on the last-used thumb) follow the slider rules.
    /// </summary>
    /// <param name="gui">The GUI context.</param>
    /// <param name="low">The lower value; clamped into [<paramref name="min"/>, <paramref name="max"/>].</param>
    /// <param name="high">The upper value; never below <paramref name="low"/> and clamped to <paramref name="max"/>.</param>
    /// <param name="min">Lower bound.</param>
    /// <param name="max">Upper bound.</param>
    /// <param name="step">Snap interval, or 0 to move continuously.</param>
    /// <param name="showValue">Whether to draw both values to the right of the track.</param>
    /// <param name="enabled">Whether the slider responds to input.</param>
    /// <param name="classes">Extra classes for the sheet.</param>
    /// <param name="id">Optional id for stylesheet selectors and persistent control state; the call site is the default.</param>
    /// <param name="filePath">Compiler-supplied; do not pass.</param>
    /// <param name="lineNumber">Compiler-supplied; do not pass.</param>
    /// <returns>The slider's node, <see cref="LayoutNode.Changed"/> on a frame either value moved (as a <c>bool</c> too).</returns>
    [PublicAPI]
    public static ControlNode RangeSlider(this Gui gui, ref float low, ref float high, float min, float max,
        float step = 0f, bool showValue = false, bool enabled = true,
        IReadOnlyList<string>? classes = null, string? id = null,
        [CallerFilePath] string filePath = "", [CallerLineNumber] int lineNumber = 0)
    {
        ArgumentNullException.ThrowIfNull(gui);
        if (max < min)
        {
            (min, max) = (max, min);
        }

        if (high < low)
        {
            (low, high) = (high, low);
        }

        low = Math.Clamp(low, min, max);
        high = Math.Clamp(high, low, max);
        ExcaliburStyles.Ensure(gui);

        var node = gui.StyledControl("slider", classes is null ? RangeSliderClass : [.. classes, "range"], id,
            disabled: !enabled, filePath: filePath, lineNumber: lineNumber);
        SizeUnlessStyled(node, gui.ControlStyle.FieldWidth, gui.ControlStyle.CompactHeight);

        var (originalLow, originalHigh) = (low, high);
        var state = gui.ControlState(node.Id, static () => new RangeSliderState());
        using (node.Enter())
        {
            var viewport = gui.Node().Expand();
            using (viewport.Enter())
            {
            }
            RenderRangeSlider(gui, state, viewport.Rect, ref low, ref high, min, max, step, enabled);
            if (showValue)
            {
                gui.DrawText($"{FormatSliderValue(low, step)} – {FormatSliderValue(high, step)}",
                    gui.CurrentNodeScope.Get<LayoutNodeScopeTextSize>().Value, centerInRect: false);
            }
        }

        if (gui.Pass == Pass.Pass2Render && (!low.Equals(originalLow) || !high.Equals(originalHigh)))
        {
            node.Raise(NodeSignals.Changed);
        }

        return node;
    }

    static void RenderRangeSlider(Gui gui, RangeSliderState state, Rect rect, ref float low, ref float high,
        float min, float max, float step, bool enabled)
    {
        if (gui.Pass != Pass.Pass2Render)
        {
            return;
        }

        if (enabled)
        {
            gui.RegisterFocusable(claimsArrowKeys: true);
            HandleRangePointer(gui, state, rect, ref low, ref high, min, max, step);
            HandleRangeKeys(gui, state, ref low, ref high, min, max, step);
        }
        else
        {
            state.Dragging = false;
        }

        DrawRangeShape(gui, state, rect, low, high, min, max);
    }

    static void HandleRangePointer(Gui gui, RangeSliderState state, Rect rect, ref float low, ref float high,
        float min, float max, float step)
    {
        if (gui.GetInteractable().OnClick())
        {
            gui.RequestFocus(FocusReason.Mouse);
            state.Dragging = true;
            if (rect.W > 0)
            {
                state.High = PicksHighThumb(ValueFromPointerX(gui.LocalMousePosition.X, rect, min, max, 0f),
                    low, high, max);
            }
        }
        if (!gui.Input.IsMouseButtonDown(MouseButton.Left))
        {
            state.Dragging = false;
        }

        if (!state.Dragging || rect.W <= 0)
        {
            return;
        }

        var value = ValueFromPointerX(gui.LocalMousePosition.X, rect, min, max, step);
        if (state.High)
        {
            high = Math.Max(value, low);
        }
        else
        {
            low = Math.Min(value, high);
        }
    }

    /// <summary>
    /// Whether a press at <paramref name="value"/> grabs the high thumb: the nearer one, and for thumbs on the same
    /// spot the one on the pointer's side, so a pair parked at the maximum can still separate.
    /// </summary>
    static bool PicksHighThumb(float value, float low, float high, float max)
    {
        var toLow = MathF.Abs(value - low);
        var toHigh = MathF.Abs(value - high);
        if (MathF.Abs(toLow - toHigh) > RangeSliderTolerance)
        {
            return toHigh < toLow;
        }

        return value > high + RangeSliderTolerance
            || (value >= low - RangeSliderTolerance && high < max - RangeSliderTolerance);
    }

    static void HandleRangeKeys(Gui gui, RangeSliderState state, ref float low, ref float high, float min, float max,
        float step)
    {
        if (!gui.HasFocus())
        {
            return;
        }

        var delta = step > 0 ? step : 1f;
        if (gui.Input.IsKeyPressed(KeyboardKey.Home))
        {
            (state.High, low) = (false, min);
        }
        else if (gui.Input.IsKeyPressed(KeyboardKey.End))
        {
            (state.High, high) = (true, max);
        }
        else if (gui.Input.IsKeyPressed(KeyboardKey.Left))
        {
            Nudge(state, ref low, ref high, -delta);
        }
        else if (gui.Input.IsKeyPressed(KeyboardKey.Right))
        {
            Nudge(state, ref low, ref high, delta);
        }
    }

    static void Nudge(RangeSliderState state, ref float low, ref float high, float delta)
    {
        if (state.High)
        {
            high = Math.Max(high + delta, low);
        }
        else
        {
            low = Math.Min(low + delta, high);
        }
    }

    /// <summary>Draws the track, the fill between the thumbs and both thumbs, the last-used one on top.</summary>
    static void DrawRangeShape(Gui gui, RangeSliderState state, Rect rect, float low, float high, float min, float max)
    {
        var trackStyle = gui.ResolvePart("track");
        var trackHeight = Math.Clamp(PartLength(trackStyle, "height", rect.H), 0f, Math.Max(0f, rect.H));
        var trackY = rect.Y + (rect.H - trackHeight) / 2f;
        gui.DrawStyledBox(trackStyle, new Rect(rect.X, trackY, rect.W, trackHeight));
        var lowX = rect.W * RangeFraction(low, min, max);
        var highX = rect.W * RangeFraction(high, min, max);
        gui.DrawStyledBox(gui.ResolvePart("fill"), new Rect(rect.X + lowX, trackY, highX - lowX, trackHeight));

        DrawRangeThumb(gui, rect, state.High ? lowX : highX, false);
        DrawRangeThumb(gui, rect, state.High ? highX : lowX, gui.HasFocus());
    }

    static float RangeFraction(float value, float min, float max) => max > min ? (value - min) / (max - min) : 0f;

    static void DrawRangeThumb(Gui gui, Rect rect, float x, bool focused)
    {
        var style = gui.ResolvePart("thumb", focused ? StyleState.Focus : StyleState.None);
        var width = Math.Max(0f, Math.Min(PartLength(style, "width", rect.H),
            PartLength(style, "max-width", rect.H, float.PositiveInfinity)));
        var height = Math.Max(0f, Math.Min(PartLength(style, "height", rect.H),
            PartLength(style, "max-height", rect.H, float.PositiveInfinity)));
        gui.DrawStyledBox(style, new Rect(rect.X + x - width / 2f, rect.Y + (rect.H - height) / 2f, width, height));
    }
}
