namespace Guinevere;

/// <summary>
/// The screen corner a toast notification is pinned to.
/// </summary>
public enum ToastCorner
{
    /// <summary>Top-left corner, stacking downward.</summary>
    TopLeft,

    /// <summary>Top-right corner, stacking downward.</summary>
    TopRight,

    /// <summary>Bottom-left corner, stacking upward.</summary>
    BottomLeft,

    /// <summary>Bottom-right corner, stacking upward.</summary>
    BottomRight,
}

/// <summary>
/// Options that control how a toast notification is displayed.
/// </summary>
public sealed record ToastOptions
{
    /// <summary>How long the toast stays on screen, in seconds.</summary>
    public float Duration { get; init; } = 3f;

    /// <summary>The corner the toast is pinned to.</summary>
    public ToastCorner Corner { get; init; } = ToastCorner.BottomRight;

    /// <summary>Distance from the screen edge in pixels.</summary>
    public float Margin { get; init; } = 16f;

    /// <summary>Inner padding around the text in pixels.</summary>
    public float Padding { get; init; } = 12f;

    /// <summary>Maximum toast width in pixels; longer text wraps.</summary>
    public float MaxWidth { get; init; } = 320f;

    /// <summary>Text size in pixels.</summary>
    public float FontSize { get; init; } = 13f;

    /// <summary>Stylesheet classes for the toast panel.</summary>
    public IReadOnlyList<string>? Classes { get; init; }

    /// <summary>Fade-in duration in seconds while the toast appears.</summary>
    public float FadeInSeconds { get; init; } = 0.15f;

    /// <summary>Fade-out duration in seconds while the toast expires.</summary>
    public float FadeOutSeconds { get; init; } = 0.35f;

    /// <summary>Clicking a toast dismisses it immediately.</summary>
    public bool DismissOnClick { get; init; } = true;

}

public static partial class ControlsExtensions
{
    sealed class ToastState
    {
        /// <summary>The queue and timing, whose visible set is captured during Pass1 for both passes.</summary>
        public ToastQueue<ToastContent> Queue { get; } = new();
    }

    sealed record ToastContent(string Text, ToastOptions Options);

    const string ToastStateId = "Guinevere.Toast";
    const float ToastSpacing = 8f;

    /// <summary>Above menu bars and scroll bars, below the drag ghost.</summary>
    const int ToastZIndex = 9000;

    /// <summary>
    /// Queues a toast notification to be shown by the next <see cref="Toasts"/> call. Every call adds
    /// an entry, so repeated calls stack the same message in its corner with its own lifetime. This
    /// method only records the message; enqueue and render at different call sites so both passes of
    /// a frame agree on the visible set.
    /// </summary>
    public static void Toast(this Gui gui, string text, ToastOptions? options = null)
    {
        var state = gui.ControlState(ToastStateId, static () => new ToastState());
        var opts = options ?? new ToastOptions();
        state.Queue.Enqueue(gui, new ToastContent(text, opts), opts.Duration);
    }

    /// <summary>
    /// Renders the toast notifications queued via <see cref="Toast"/>. Call once per frame like any
    /// other widget. Expired toasts are pruned automatically.
    /// </summary>
    public static void Toasts(this Gui gui)
    {
        ExcaliburStyles.Ensure(gui);
        var state = gui.ControlState(ToastStateId, static () => new ToastState());
        state.Queue.Update(gui);
        RenderToasts(gui, state, gui.Clock.Elapsed);
    }

    /// <summary>
    /// Removes all active and pending toast notifications.
    /// </summary>
    public static void ClearToasts(this Gui gui)
    {
        gui.ControlState(ToastStateId, static () => new ToastState()).Queue.Clear();
    }

    static void RenderToasts(Gui gui, ToastState state, float now)
    {
        if (state.Queue.Visible.Count == 0)
        {
            return;
        }

        var usedHeight = new Dictionary<ToastCorner, float>();
        var screen = gui.LayoutBounds;

        foreach (var entry in state.Queue.Visible)
        {
            var opts = entry.Payload.Options;
            var text = entry.Payload.Text;
            var wrapWidth = Math.Max(1f, opts.MaxWidth - opts.Padding * 2);
            var layout = gui.LayoutPlainText(text, wrapWidth, opts.FontSize);

            var width = Math.Min(layout.Width + opts.Padding * 2, opts.MaxWidth);
            var height = layout.Height + opts.Padding * 2;
            var cornerOffset = usedHeight.GetValueOrDefault(opts.Corner);
            var position = ToastPosition(screen, opts, width, height, cornerOffset);
            usedHeight[opts.Corner] = cornerOffset + height + ToastSpacing;

            var alpha = ToastAlpha(now, entry, opts);
            entry.RequestFrames(gui, now, opts.FadeInSeconds, opts.FadeOutSeconds);

            using (gui.StyledNode("toast", opts.Classes).Width(width).Height(height)
                       .AbsoluteScreen(position.X, position.Y).AlignContentX(0.5f).AlignContentY(0.5f).Enter())
            {
                gui.SetZIndex(ToastZIndex);
                gui.SetOpacity(alpha / 255f * gui.CurrentNode.Scope.Get<LayoutNodeScopeOpacity>().Value);
                gui.DrawStyledBox(gui.ResolvePart("accent"), new Rect(position.X, position.Y, 4, height));

                if (alpha > 0 && ClickedToDismiss(gui, opts))
                {
                    state.Queue.Dismiss(entry);
                }

                // Built in both passes so the text node is measured during Pass1 layout; creating it
                // only in Pass2 leaves its rect (0,0,0,0) and the glyphs draw at the canvas origin.
                gui.DrawText(text, opts.FontSize, wrapWidth: wrapWidth, centerInRect: false);
            }
        }
    }

    /// <summary>Whether a dismissable toast was pressed this frame, where it is drawn.</summary>
    static bool ClickedToDismiss(Gui gui, ToastOptions opts) =>
        gui.Pass == Pass.Pass2Render && opts.DismissOnClick && gui.Input.IsMouseButtonPressed(MouseButton.Left)
        && gui.IsPointerIn(gui.CurrentNode.Rect);

    static Vector2 ToastPosition(Rect screen, ToastOptions opts, float width, float height, float above)
    {
        var x = opts.Corner switch
        {
            ToastCorner.TopLeft or ToastCorner.BottomLeft => opts.Margin,
            _ => screen.W - opts.Margin - width,
        };

        var y = opts.Corner switch
        {
            ToastCorner.TopLeft or ToastCorner.TopRight => opts.Margin + above,
            _ => screen.H - opts.Margin - height - above,
        };

        return new Vector2(x, y);
    }

    static int ToastAlpha(float now, ToastEntry<ToastContent> entry, ToastOptions opts) =>
        (int)(entry.Opacity(now, opts.FadeInSeconds, opts.FadeOutSeconds) * 255f);
}
