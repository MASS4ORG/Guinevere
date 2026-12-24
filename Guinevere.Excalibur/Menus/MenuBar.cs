using System.Runtime.CompilerServices;

namespace Guinevere;

public static partial class ControlsExtensions
{
    const int MenuBarZIndex = 5000;
    internal const int CascadeMenuZIndex = 9000;

    /// <summary>
    /// Keeps live input state separate from frame snapshots so build and render use the same menu tree.
    /// Branches and check marks are selected once during build.
    /// </summary>
    class MenuBarState
    {
        /// <summary>The headless menu tree driver: open menu, keyboard path, hover intent and dismissal.</summary>
        public MenuBehavior Menu { get; } = new();

        public Dictionary<string, bool> FrameChecks { get; } = [];
        public IReadOnlyList<string>? Classes { get; set; }
        public string? StyleId { get; set; }
        public string? PopupId { get; set; }
        public MenuAppearance Appearance { get; set; } = new(0f, 0f, 0f);

        /// <summary>Snapshots the live menu state for both passes.</summary>
        public void BeginFrame(Gui gui, string id)
        {
            Menu.BeginFrame(gui, id);
            FrameChecks.Clear();
        }

        /// <summary>
        /// Starts a popup menu's frame on the build pass and snapshots its state; a menu opened right after a key press
        /// or controller action focuses its first row.
        /// </summary>
        public void BeginPopupFrame(Gui gui, string id, bool isOpen)
        {
            Menu.BeginPopupFrame(gui, id, isOpen, gui.IsKeyboardDriven);
            FrameChecks.Clear();
        }
    }

    /// <summary>
    /// Creates a menu bar. Title clicks drop a menu below the title; submenus, separators, disabled
    /// items, shortcut labels and checkable items are supported. Clicking outside (or pressing Escape)
    /// dismisses the open menu. The bar is a field high and fills its parent's width unless a sheet or the returned
    /// node says otherwise; its text is the compact control size.
    /// </summary>
    /// <param name="gui">The GUI for this frame.</param>
    /// <param name="buildMenus">Adds the menus; called in both passes.</param>
    /// <param name="classes">Stylesheet classes for the bar.</param>
    /// <param name="id">Stable control and stylesheet identity; the call site is the default.</param>
    /// <param name="filePath">Compiler-supplied; do not pass.</param>
    /// <param name="lineNumber">Compiler-supplied; do not pass.</param>
    /// <returns>The bar's node, <see cref="LayoutNode.Clicked"/> (and as a <c>bool</c>) on a frame a menu item ran its action.</returns>
    public static ControlNode MenuBar(this Gui gui, Action<MenuBarBuilder> buildMenus,
        IReadOnlyList<string>? classes = null,
        string? id = null,
        [CallerFilePath] string filePath = "",
        [CallerLineNumber] int lineNumber = 0)
    {
        ArgumentNullException.ThrowIfNull(gui);
        ArgumentNullException.ThrowIfNull(buildMenus);
        var fontSize = gui.ControlStyle.CompactFontSize;
        var padding = gui.ControlStyle.ComfortableSpacing;

        id ??= gui.AutomaticId(filePath, lineNumber);
        ExcaliburStyles.Ensure(gui);
        var state = gui.ControlState(id, static () => new MenuBarState());
        state.Classes = classes;
        state.StyleId = id;
        state.PopupId = null;
        state.Appearance = DefaultMenuAppearance(gui);

        var builder = new MenuBarBuilder();
        buildMenus(builder);

        if (state.Menu.OpenIndex >= builder.Menus.Count)
        {
            state.Menu.OpenIndex = -1;
        }

        if (gui.Pass == Pass.Pass1Build)
        {
            state.BeginFrame(gui, id);
        }

        var bar = RenderMenuBar(gui, state, builder, fontSize, padding);
        RenderOpenMenuBar(gui, state, builder, id, fontSize, padding);
        state.Menu.DismissBarOutside(gui);
        if (gui.Pass == Pass.Pass2Render && state.Menu.Activated)
        {
            bar.Raise(NodeSignals.Clicked);
        }

        return bar;
    }

    static ControlNode RenderMenuBar(Gui gui, MenuBarState state, MenuBarBuilder builder, float fontSize,
        float padding)
    {
        var barNode = gui.StyledControl("menubar", state.Classes, state.StyleId);
        UseFontSize(gui, barNode, fontSize);
        SizeUnlessStyled(barNode, null, gui.ControlStyle.FieldHeight);
        barNode.Direction(Axis.Horizontal);
        if (builder.CollapsedLabel is not null)
        {
            barNode.Width(Size.Fit);
        }

        using (barNode.Enter())
        {
            if (gui.Pass == Pass.Pass2Render)
            {
                state.Menu.BarRect = gui.CurrentNode.Rect;
            }

            RenderMenuBarTitles(gui, state, builder, fontSize, padding);
        }

        return barNode;
    }

    static void RenderMenuBarTitles(Gui gui, MenuBarState state, MenuBarBuilder builder, float fontSize,
        float padding)
    {
        state.Menu.SyncTitles(builder.Menus.Count);
        if (builder.CollapsedLabel is not null && !state.Menu.FrameExpanded)
        {
            RenderCompactMenuBarToggle(gui, state, builder, builder.CollapsedLabel, fontSize);
        }
        else
        {
            RenderMenuBarTitleList(gui, state, builder, padding);
        }
    }

    /// <summary>Draws the collapsed menu's toggle; a click expands the bar and opens its first menu.</summary>
    static void RenderCompactMenuBarToggle(Gui gui, MenuBarState state, MenuBarBuilder builder, string label,
        float fontSize)
    {
        var side = state.Menu.BarRect.H > 0 ? state.Menu.BarRect.H : gui.ControlStyle.FieldHeight;
        if (RenderCompactMenuToggle(gui, label, side, fontSize) && builder.Menus.Count > 0)
        {
            state.Menu.Expanded = true;
            state.Menu.OpenTitle(0, gui.IsKeyboardDriven);
        }
    }

    /// <summary>Draws the title of every menu in order.</summary>
    static void RenderMenuBarTitleList(Gui gui, MenuBarState state, MenuBarBuilder builder, float padding)
    {
        for (var i = 0; i < builder.Menus.Count; i++)
        {
            RenderMenuBarTitle(gui, state, builder.Menus[i], i, padding);
        }
    }

    static bool RenderCompactMenuToggle(Gui gui, string label, float side, float fontSize)
    {
        using var scope = gui.StyledNode("menu-title").Width(side).ExpandHeight().Enter();
        var activated = ActivateCompactMenu(gui);
        var color = gui.CurrentNode.Scope.Get<LayoutNodeScopeTextColor>().Value;
        if (label == "☰")
        {
            DrawCompactMenuGlyph(gui, side, color);
        }
        else
        {
            gui.DrawText(label, fontSize, color);
        }

        return activated;
    }

    static bool ActivateCompactMenu(Gui gui)
    {
        if (gui.Pass != Pass.Pass2Render)
        {
            return false;
        }

        gui.RegisterFocusable(canReceiveFocus: true, isInteractable: true);
        var interaction = gui.GetInteractable();
        var activated = interaction.OnClick() || MenuKeyboardActivated(gui);
        if (activated)
        {
            gui.RequestFocus(FocusReason.Mouse);
        }

        return activated;
    }

    static void DrawCompactMenuGlyph(Gui gui, float height, Color color)
    {
        using var glyph = gui.Node(height, height).Absolute(0, 0).HitTestVisible(false).Enter();
        if (gui.Pass != Pass.Pass2Render)
        {
            return;
        }

        var rect = gui.CurrentNode.Rect;
        var x = rect.X + (rect.W - 12) * 0.5f;
        var y = rect.Y + rect.H * 0.5f;
        for (var offset = -4; offset <= 4; offset += 4)
        {
            gui.DrawLine(new Vector2(x, y + offset), new Vector2(x + 12, y + offset), color);
        }
    }

    static void RenderOpenMenuBar(Gui gui, MenuBarState state, MenuBarBuilder builder, string id, float fontSize,
        float padding)
    {
        if (state.Menu.FrameOpenIndex < 0)
        {
            return;
        }

        var menu = builder.Menus[state.Menu.FrameOpenIndex];
        if (gui.Pass == Pass.Pass2Render)
        {
            HandleMenuKeyboard(gui, state, menu.Items);
        }

        using var focusScope = gui.EnterFocusNavigationScope($"{id}/focus");
        focusScope.SetActiveWithoutAutoFocus();
        RenderMenuBarDropdown(gui, state, menu, fontSize, padding);
    }

    static void RenderMenuBarTitle(Gui gui, MenuBarState state, MenuBarMenu menu, int index, float padding)
    {
        using var scope = gui.StyledNode("menu-title", modifiers: state.Menu.FrameOpenIndex == index ? OpenModifier : NoModifiers).ExpandHeight().Padding(padding, 0).AlignContentY(0.5f).Enter();
        if (gui.Pass == Pass.Pass2Render)
        {
            state.Menu.RecordTitle(index, gui.CurrentNode.Rect);
            gui.RegisterFocusable(canReceiveFocus: true, isInteractable: true);
            var interaction = gui.GetInteractable();
            var hovered = interaction.OnHover();
            var clicked = interaction.OnClick();
            if (clicked)
            {
                gui.RequestFocus(FocusReason.Mouse);
            }

            var viaKeyboard = !clicked && TitleKeyboardOpened(gui, state.Menu.FrameOpenIndex == index);
            state.Menu.UpdateTitle(index, hovered, clicked || viaKeyboard, viaKeyboard);
            PublishMenuSemantics(gui, menu.Title.Label ?? "", true, false, ControlRole.Menu);
        }

        gui.Content(menu.Title);
    }

    static bool MenuKeyboardActivated(Gui gui) => gui.HasFocus()
        && (gui.IsAcceptPressed);

    /// <summary>Whether Accept toggles the focused title, or Down opens it while it is closed.</summary>
    static bool TitleKeyboardOpened(Gui gui, bool isOpen) => MenuKeyboardActivated(gui)
        || (!isOpen && gui.HasFocus() && gui.IsNavigationPressed(FocusDirection.Down));

    static void RenderMenuBarDropdown(Gui gui, MenuBarState state, MenuBarMenu menu, float fontSize, float padding)
    {
        if (DropdownAnchor(state.Menu) is not { } anchor)
        {
            return;
        }

        RenderMenuGroup(gui, state, menu.Key, menu.Items,
            new Vector2(anchor.X, anchor.Y + anchor.H), depth: 0,
            fontSize, padding);
    }

    /// <summary>
    /// The rect an open menu hangs below: its title's, else the whole bar's when the title has no size yet, or null when
    /// neither is known.
    /// </summary>
    internal static Rect? DropdownAnchor(MenuBehavior menu)
    {
        if (menu.FrameTitleRect(menu.FrameOpenIndex) is not { } title)
        {
            return null;
        }

        var anchor = HasSize(title) ? title : menu.FrameBarRect;
        return HasSize(anchor) ? anchor : null;
    }

    static bool HasSize(Rect rect) => rect.W > 0 && rect.H > 0;

    static void RenderMenuGroup(Gui gui, MenuBarState state, string baseId, List<FlyoutItem> items,
        Vector2 position, int depth,
        float fontSize, float padding)
        => RenderMenuGroup(gui, state, baseId, items, position, depth, fontSize, padding, MenuBarZIndex);

    static void RenderMenuGroup(Gui gui, MenuBarState state, string baseId, List<FlyoutItem> items,
        Vector2 position, int depth,
        float fontSize, float padding, int zIndex)
    {
        var appearance = state.Appearance;
        var itemHeight = appearance.ItemHeight;
        var separatorHeight = appearance.SeparatorHeight;

        var hasCheckColumn = items.Any(i => i.IsChecked != null);
        var menuWidth = CalculateFlyoutWidth(items, fontSize, padding, appearance.MinWidth, hasCheckColumn);
        var menuHeight = items.Sum(i => i.IsSeparator ? separatorHeight : itemHeight);

        var adjustedPosition = depth == 0
            ? OverlayPlacement.Anchored(gui.LayoutBounds, new Rect(position.X, position.Y, 0f, 0f), new Vector2(menuWidth, menuHeight))
            : ConstrainToScreen(gui, position, menuWidth, menuHeight);
        var groupRect = new Rect(adjustedPosition.X, adjustedPosition.Y, menuWidth, menuHeight);

        state.Menu.AddSubmenuRect(groupRect);

        var mousePos = gui.LocalMousePosition;
        var hoverIndex = MenuBehavior.HoveredRow(items, groupRect, mousePos, itemHeight, separatorHeight);

        var openSubmenuIndex = state.Menu.ResolveBranch(gui, baseId, items, groupRect, hoverIndex, depth);

        var nodeId = $"/menubar/{baseId}/v{depth}";
        var menuNode = gui.StyledNode("menu", state.Classes, depth == 0 ? state.PopupId ?? nodeId : nodeId);
        UseFontSize(gui, menuNode, fontSize);
        using (menuNode.Width(menuWidth).Height(menuHeight)
                   .AbsoluteScreen(adjustedPosition.X, adjustedPosition.Y)
                   .BlockInput()
                   .Enter())
        {
            gui.SetZIndex(zIndex);
            gui.SetEscapesAncestorClips();

            for (var i = 0; i < items.Count; i++)
            {
                RenderMenuBarRow(gui, state, items, i, nodeId, menuWidth, itemHeight, separatorHeight,
                    hasCheckColumn, fontSize, padding, depth);
            }
        }

        if (openSubmenuIndex >= 0 && items[openSubmenuIndex].Submenu is { } submenu)
        {
            var rowOffset = MenuBehavior.RowOffset(items, openSubmenuIndex, itemHeight, separatorHeight);
            RenderMenuGroup(gui, state, $"{baseId}/{items[openSubmenuIndex].Key}", submenu,
                SubmenuPosition(gui, submenu, groupRect, rowOffset, fontSize, padding, appearance.MinWidth), depth + 1,
                fontSize, padding, zIndex);
        }
    }

    static void RenderMenuBarRow(Gui gui, MenuBarState state, List<FlyoutItem> items, int index,
        string nodeId, float width, float itemHeight, float separatorHeight,
        bool hasCheckColumn, float fontSize, float padding, int depth)
    {
        var item = items[index];
        if (item.IsSeparator)
        {
            RenderMenuSeparator(gui, width, separatorHeight, $"{nodeId}/s{index}", padding);
            return;
        }
        using var scope = gui.StyledNode("menu-item", id: $"{nodeId}/i{index}",
            modifiers: state.Menu.IsRowSelected(depth, index) ? ["highlighted"] : [], disabled: !item.Enabled)
            .Width(width).Height(itemHeight)
            .Padding(padding, 0).Direction(Axis.Horizontal).AlignContentY(0.5f).Enter();
        if (gui.Pass == Pass.Pass2Render)
        {
            HandleMenuRow(gui, state, item, index, depth);
            PublishMenuSemantics(gui, item.Label, item.Enabled, item.IsChecked?.Invoke() == true);
        }

        RenderMenuRowContent(gui, state, item, hasCheckColumn, fontSize);
        if (!item.Tooltip.IsEmpty)
        {
            RenderMenuTooltip(gui, item.Tooltip, fontSize, padding);
        }
    }

    /// <summary>
    /// Shows a row's tooltip beside the menu, on the left where the right has no room, so that it covers no other row.
    /// </summary>
    static void RenderMenuTooltip(Gui gui, Content tooltip, float fontSize, float padding)
    {
        const float maxWidth = 320f;
        const float gap = 4f;
        var row = gui.CurrentNode;
        var id = $"{row.Id}/tip";
        var rect = gui.ControlState(id, static () => new TooltipState()).AnchorRect;
        var text = tooltip.Label is { } label ? gui.LayoutPlainText(label, maxWidth - padding * 2, fontSize).Width : 0f;
        var width = Math.Min(text + padding * 2, maxWidth);
        var fits = rect.X + rect.W + gap + width <= gui.LayoutBounds.X + gui.LayoutBounds.W;
        var corner = new Vector2(fits ? rect.X + rect.W + gap : rect.X - gap - width, rect.Y);
        gui.Tooltip(row, tooltip, offset: corner - gui.LocalMousePosition, maxWidth: maxWidth, id: id);
    }

    static void RenderMenuSeparator(Gui gui, float width, float height, string id, float padding)
    {
        using var scope = gui.StyledNode("menu-separator", id: id).Width(width).Height(height).Enter();
        if (gui.Pass != Pass.Pass2Render)
        {
            return;
        }

        var rect = gui.CurrentNode.Rect;
        var color = gui.CurrentNode.Scope.Get<LayoutNodeScopeTextColor>().Value;
        var y = rect.Y + rect.H * 0.5f;
        gui.DrawLine(new Vector2(rect.X + padding, y), new Vector2(rect.X + rect.W - padding, y), color);
    }

    static void HandleMenuRow(Gui gui, MenuBarState state, FlyoutItem item, int index, int depth)
    {
        gui.RegisterFocusable(canReceiveFocus: item.Enabled, isInteractable: true, claimsArrowKeys: true);
        if (state.Menu.IsKeyboardTarget(depth, index))
        {
            gui.RequestFocus(FocusReason.Keyboard);
        }

        var interaction = gui.GetInteractable();
        var hovered = interaction.OnHover();
        if (hovered)
        {
            PreviewMenuRow(item);
        }

        if (interaction.OnClick())
        {
            ActivateMenuRow(state, item, depth, index);
        }
    }

    static void PreviewMenuRow(FlyoutItem item)
    {
        if (item.Enabled)
        {
            item.OnHover?.Invoke();
        }
    }

    static void RenderMenuRowContent(Gui gui, MenuBarState state, FlyoutItem item, bool hasCheckColumn,
        float fontSize)
    {
        var color = gui.CurrentNode.Scope.Get<LayoutNodeScopeTextColor>().Value;
        RenderMenuCheckColumn(gui, state, item, hasCheckColumn, fontSize, color);
        gui.Content(item.Content);
        gui.Node().Expand();
        if (item.HasSubmenu)
        {
            using var scope = gui.StyledNode("menu-expander").Width(fontSize).AlignContentX(0.5f).AlignContentY(0.5f).Enter();
            gui.DrawText(WidgetIcons.ChevronRight, fontSize * 0.7f, color);
        }
        else if (!string.IsNullOrEmpty(item.Shortcut))
        {
            using var shortcut = gui.StyledNode("menu-shortcut").Enter();
            gui.DrawText(item.Shortcut, fontSize * 0.9f, centerInRect: false);
        }
    }

    static void RenderMenuCheckColumn(Gui gui, MenuBarState state, FlyoutItem item, bool hasCheckColumn,
        float fontSize, Color color)
    {
        if (!hasCheckColumn)
        {
            return;
        }

        using var scope = gui.StyledNode("menu-check").Width(14f).AlignContentX(0.5f).AlignContentY(0.5f).Enter();
        var id = gui.CurrentNode.Id;
        if (gui.Pass == Pass.Pass1Build)
        {
            state.FrameChecks[id] = item.IsChecked?.Invoke() == true;
        }

        if (state.FrameChecks.GetValueOrDefault(id))
        {
            gui.DrawText(WidgetIcons.Check, fontSize, color);
        }
    }

    /// <summary>Applies keyboard navigation to the menu tree and runs the leaf row Accept activated, if any.</summary>
    static void HandleMenuKeyboard(Gui gui, MenuBarState state, List<FlyoutItem> root)
    {
        if (state.Menu.HandleKeyboard(gui, root) is FlyoutItem item)
        {
            RunMenuItem(state, item);
        }
    }
}
