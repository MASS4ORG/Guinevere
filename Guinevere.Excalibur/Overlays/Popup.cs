using System.Runtime.CompilerServices;

namespace Guinevere;

public static partial class ControlsExtensions
{
    const int PopupZIndex = 9_000;
    const int TooltipZIndex = 11_000;

    class TooltipState
    {
        public bool WasHovering { get; set; }
        public float EnteredAt { get; set; }

        /// <summary>The anchor's rect from the previous frame. Rects handed to the widget mid-pass1
        /// are not laid out yet, so hover tests and the tooltip position use last frame's rect.</summary>
        public Rect AnchorRect { get; set; }

        /// <summary>The previous frame's anchor where it was drawn, for the hover test.</summary>
        public Rect AnchorScreenRect { get; set; }
    }

    /// <summary>
    /// A popup placed at <paramref name="position"/> that opens and closes through <paramref name="isOpen"/>. It is
    /// one and a half fields wide and fits its content unless a sheet or the returned node says otherwise; the title,
    /// when given, is a bar above the content.
    /// </summary>
    /// <param name="gui">The GUI for this frame.</param>
    /// <param name="isOpen">Whether the popup is shown; written back when it closes itself.</param>
    /// <param name="content">Builds the body. Invoked only while the popup is open.</param>
    /// <param name="title">What the title bar shows: text, an icon, a localized string or other widgets; none for no bar.</param>
    /// <param name="position">Screen position of the popup's top-left corner.</param>
    /// <param name="modal">Whether a dimming overlay blocks everything behind the popup.</param>
    /// <param name="closeOnClickOutside">Whether a press outside the popup closes it.</param>
    /// <param name="closeOnEscape">Whether Escape closes it.</param>
    /// <param name="classes">Stylesheet classes for the popup.</param>
    /// <param name="id">Optional id for <c>popup#id</c> rules and a stable identity; the call site is the default.</param>
    /// <param name="filePath">Compiler-supplied; do not pass.</param>
    /// <param name="lineNumber">Compiler-supplied; do not pass.</param>
    /// <returns>The popup's node, which is laid out even while closed.</returns>
    public static LayoutNode Popup(this Gui gui, ref bool isOpen, Action content,
        Content title = default,
        Vector2? position = null,
        bool modal = false,
        bool closeOnClickOutside = true,
        bool closeOnEscape = true,
        IReadOnlyList<string>? classes = null,
        string? id = null,
        [CallerFilePath] string filePath = "",
        [CallerLineNumber] int lineNumber = 0) =>
        PopupCore(gui, ref isOpen, content, title, position, centered: false, modal, closeOnClickOutside,
            closeOnEscape, classes, id ?? gui.AutomaticId(filePath, lineNumber));

    /// <summary>
    /// The popup behind <see cref="Popup"/> and <see cref="ModalPopup"/>; <paramref name="centered"/> places it in the
    /// middle of the screen from its last laid-out size when no position is given.
    /// </summary>
    static LayoutNode PopupCore(Gui gui, ref bool isOpen, Action content, Content title, Vector2? position,
        bool centered, bool modal, bool closeOnClickOutside, bool closeOnEscape,
        IReadOnlyList<string>? classes, string id)
    {
        ExcaliburStyles.Ensure(gui);
        var state = GetOrCreatePopupState(gui, id, position, closeOnClickOutside, closeOnEscape);
        if (centered && position is null)
        {
            position = CenteredPopupPosition(gui, state);
        }

        // Sync external state with internal state
        state.Sync(isOpen, position);

        // Always create popup structure for consistency
        state.HandleCancel(gui);
        if (modal)
        {
            RenderOverlay(gui, state.IsOpen, PopupZIndex - 1, id + "/overlay");
        }

        var popupNode = RenderPopup(gui, state, content, title, classes, id);

        isOpen = state.IsOpen;
        return popupNode;
    }

    /// <summary>
    /// A modal popup (blocks interaction with the background), centered on screen unless given a position. Its
    /// parameters are those of <see cref="Popup"/> with the overlay and click-outside dismissal on.
    /// </summary>
    /// <param name="gui">The GUI for this frame.</param>
    /// <param name="isOpen">Whether the popup is shown; written back when it closes itself.</param>
    /// <param name="content">Builds the body. Invoked only while the popup is open.</param>
    /// <param name="title">What the title bar shows; none for no bar.</param>
    /// <param name="position">Screen position of the top-left corner; centered on the screen when null.</param>
    /// <param name="classes">Stylesheet classes for the popup.</param>
    /// <param name="id">Optional id for <c>popup#id</c> rules and a stable identity; the call site is the default.</param>
    /// <param name="filePath">Compiler-supplied; do not pass.</param>
    /// <param name="lineNumber">Compiler-supplied; do not pass.</param>
    /// <returns>The popup's node.</returns>
    public static LayoutNode ModalPopup(this Gui gui, ref bool isOpen, Action content,
        Content title = default,
        Vector2? position = null,
        IReadOnlyList<string>? classes = null,
        string? id = null,
        [CallerFilePath] string filePath = "",
        [CallerLineNumber] int lineNumber = 0) =>
        PopupCore(gui, ref isOpen, content, title, position, centered: true, modal: true, closeOnClickOutside: true,
            closeOnEscape: true, classes, id ?? gui.AutomaticId(filePath, lineNumber));

    /// <summary>A popup's default width, one and a half fields.</summary>
    static float PopupWidth(Gui gui) => gui.ControlStyle.FieldWidth * 1.5f;

    /// <summary>A popup's title bar height, a little under a field.</summary>
    static float PopupTitleHeight(Gui gui) => gui.ControlStyle.FieldHeight - 2f;

    static readonly string[] ClosedModifier = ["closed"];

    /// <summary>
    /// A <c>tooltip</c> that follows the pointer, fitting its content plus the scope's control spacing, at most
    /// <paramref name="maxWidth"/> wide. The text takes the compact control font size unless the sheet sets one.
    /// </summary>
    /// <param name="gui">The GUI context.</param>
    /// <param name="content">What the tooltip shows: text, an icon, a localized string or other widgets.</param>
    /// <param name="show">When false the tooltip matches <c>:closed</c> (hidden by the default sheets).</param>
    /// <param name="offset">Offset from the pointer.</param>
    /// <param name="maxWidth">Widest the tooltip may grow.</param>
    /// <param name="classes">Extra classes for the sheet.</param>
    /// <param name="id">Optional id for <c>tooltip#id</c> rules and a stable identity; the call site is the default.</param>
    /// <param name="filePath">Compiler-supplied; do not pass.</param>
    /// <param name="lineNumber">Compiler-supplied; do not pass.</param>
    /// <returns>The tooltip's node; a tooltip reports no events.</returns>
    public static LayoutNode Tooltip(this Gui gui, Content content, bool show = true,
        Vector2? offset = null,
        float maxWidth = 200,
        IReadOnlyList<string>? classes = null,
        string? id = null,
        [CallerFilePath] string filePath = "",
        [CallerLineNumber] int lineNumber = 0)
    {
        ExcaliburStyles.Ensure(gui);
        var fontSize = gui.ControlStyle.CompactFontSize;
        var padding = gui.ControlStyle.Spacing;

        // The box fits its content through layout; this text estimate only keeps it on screen in the build pass.
        var wrapWidth = Math.Max(1f, maxWidth - padding * 2);
        var text = content.Label is { } label ? gui.LayoutPlainText(label, wrapWidth, fontSize) : null;
        var width = Math.Min((text?.Width ?? 0f) + padding * 2, maxWidth);
        var height = (text?.Height ?? fontSize * gui.FontScale) + padding * 2;
        var position = ConstrainToScreen(gui, gui.LocalMousePosition + (offset ?? new Vector2(10, -25)), width, height);

        var node = gui.StyledNode("tooltip", classes, id,
            modifiers: show && !content.IsEmpty ? NoModifiers : ClosedModifier,
            filePath: filePath, lineNumber: lineNumber);
        if (!node.Scope.HasLocal<LayoutNodeScopeTextSize>())
        {
            gui.SetTextSize(fontSize, node.Scope);
        }

        FitUnlessStyled(node);
        node.Padding(padding).MaxWidth(maxWidth).AbsoluteScreen(position.X, position.Y)
            .Direction(Axis.Horizontal).AlignContent(0.5f);
        using (node.Enter())
        {
            gui.SetZIndex(TooltipZIndex);
            gui.SetEscapesAncestorClips();
            if (content is { Kind: ContentKind.Text or ContentKind.LazyText, Label: { } plain })
            {
                gui.DrawText(plain, wrapWidth: wrapWidth, centerInRect: false);
            }
            else
            {
                gui.Content(content);
            }
        }

        LetPointerThrough(node);
        return node;
    }

    // A tooltip never takes the pointer or a drop from what lies under it; hidden ones have a place too.
    static void LetPointerThrough(LayoutNode node)
    {
        node.HitTestVisible(false);
        foreach (var child in node.Children)
        {
            LetPointerThrough(child);
        }
    }

    /// <summary>
    /// A tooltip that appears after the pointer has hovered <paramref name="node"/> for <paramref name="delay"/>
    /// seconds, and hides as soon as the pointer leaves it. Positioned just below the node rather than glued to the
    /// cursor.
    /// </summary>
    /// <param name="gui">The GUI context.</param>
    /// <param name="node">The node the tooltip describes, such as a button the caller just built.</param>
    /// <param name="content">What the tooltip shows.</param>
    /// <param name="delay">Seconds of hovering before it shows.</param>
    /// <param name="offset">Offset from the node's top-left; defaults to just below it.</param>
    /// <param name="maxWidth">Widest the tooltip may grow.</param>
    /// <param name="classes">Extra classes for the sheet.</param>
    /// <param name="id">Optional id for the hover state and <c>tooltip#id</c> rules; the call site is the default.</param>
    /// <param name="filePath">Compiler-supplied; do not pass.</param>
    /// <param name="lineNumber">Compiler-supplied; do not pass.</param>
    /// <returns>The tooltip's node.</returns>
    public static LayoutNode Tooltip(this Gui gui, LayoutNode node, Content content, float delay = 0.45f,
        Vector2? offset = null,
        float maxWidth = 200,
        IReadOnlyList<string>? classes = null,
        string? id = null,
        [CallerFilePath] string filePath = "",
        [CallerLineNumber] int lineNumber = 0)
    {
        id ??= gui.AutomaticId(filePath, lineNumber);
        ExcaliburStyles.Ensure(gui);
        var state = gui.ControlState(id, static () => new TooltipState());
        var anchorRect = state.AnchorRect;
        var show = TooltipIsVisible(gui, state, state.AnchorScreenRect, delay);

        if (gui.Pass == Pass.Pass2Render)
        {
            state.AnchorRect = node.Rect;
            state.AnchorScreenRect = node.LocalToScreen(node.Rect);
        }

        return gui.Tooltip(content, show, offset ?? new Vector2(0, anchorRect.H), maxWidth, classes, id, filePath,
            lineNumber);
    }

    static bool TooltipIsVisible(Gui gui, TooltipState state, Rect anchorRect, float delay)
    {
        var now = gui.Clock.Elapsed;
        var hovering = anchorRect.W > 0 && IsMouseInRect(gui.Input.MousePosition, anchorRect);
        if (hovering && !state.WasHovering)
        {
            state.EnteredAt = now;
        }

        state.WasHovering = hovering;
        var waited = now - state.EnteredAt;
        if (hovering && waited < delay)
        {
            gui.RequestFrameIn(delay - waited);
        }

        return hovering && waited >= delay;
    }

    // Core implementation helpers
    static PopupBehavior GetOrCreatePopupState(Gui gui, string id, Vector2? position,
        bool closeOnClickOutside, bool closeOnEscape) =>
        gui.ControlState(id, () => new PopupBehavior
        {
            Position = position ?? Vector2.Zero,
            CloseOnOutsidePress = closeOnClickOutside,
            CloseOnCancel = closeOnEscape
        });

    /// <summary>The top-left corner that centers the popup from its last laid-out size, kept on screen.</summary>
    static Vector2 CenteredPopupPosition(Gui gui, PopupBehavior state) =>
        state.CenteredPosition(gui.LayoutBounds, new Vector2(PopupWidth(gui), 0f));

    static LayoutNode RenderPopup(Gui gui, PopupBehavior state, Action content, Content title,
        IReadOnlyList<string>? classes, string id)
    {
        var popupNode = gui.StyledNode("popup", classes, id, modifiers: state.IsOpen ? [] : ["closed"]);
        SizeUnlessStyled(popupNode, PopupWidth(gui), Size.FitContent());
        popupNode.Direction(Axis.Vertical).AbsoluteScreen(state.Position.X, state.Position.Y)
            .HitTestVisible(state.IsOpen);
        if (state.IsOpen)
        {
            popupNode.BlockInput();
        }

        using (popupNode.Enter())
        {
            gui.SetZIndex(PopupZIndex);
            gui.SetEscapesAncestorClips();

            // Always create title bar node for consistency
            if (!title.IsEmpty)
            {
                RenderPopupTitleBar(gui, title, PopupTitleHeight(gui), state.IsOpen);
            }

            // Always create content area node for consistency
            using (gui.StyledNode("popup-content").ExpandWidth().ExpandHeight().HitTestVisible(state.IsOpen)
                       .Padding(8)
                       .Enter())
            {
                // Only invoke content when popup is open
                if (state.IsOpen)
                {
                    using var focusScope = gui.EnterFocusNavigationScope($"{gui.CurrentNode.Id}/focus");
                    focusScope.SetActive();
                    content.Invoke();
                }
            }
        }

        if (gui.Pass == Pass.Pass2Render && popupNode.Rect.W > 0)
        {
            state.RecordSize(new Vector2(popupNode.Rect.W, popupNode.Rect.H));
        }

        state.DismissOutside(gui, popupNode);
        return popupNode;
    }

    static void RenderPopupTitleBar(Gui gui, Content title, float height, bool isOpen)
    {
        using (gui.StyledNode("popup-title").ExpandWidth().Height(height).Padding(8, 0).AlignContentY(0.5f)
                   .HitTestVisible(isOpen).Enter())
        {
            if (isOpen)
            {
                gui.Content(title);
            }
        }
    }

    static void RenderOverlay(Gui gui, bool isOpen, int zIndex, string id)
    {
        using var overlay = gui.StyledNode("overlay", id: id, modifiers: isOpen ? [] : ["closed"])
            .Width(gui.LayoutBounds.W).Height(gui.LayoutBounds.H)
            .AbsoluteScreen(gui.LayoutBounds.X, gui.LayoutBounds.Y)
            .BlockInput(isOpen).HitTestVisible(isOpen).Enter();
        gui.SetZIndex(zIndex);
        gui.SetEscapesAncestorClips();
    }

    static Vector2 ConstrainToScreen(Gui gui, Vector2 position, float width, float height) =>
        OverlayPlacement.Clamp(gui.LayoutBounds, position, new Vector2(width, height));

    /// <summary>
    /// Clears all popup states (useful for cleanup)
    /// </summary>
    public static void ClearPopupStates(this Gui gui)
    {
        gui.ClearControlStates<PopupBehavior>();
    }
}
