namespace Guinevere;

public static partial class ControlsExtensions
{
    /// <summary>
    /// The option list of a dropdown with a <see cref="DropdownPopup"/>: optional title and search rows above rows that
    /// are leaves or, with a tree separator, expandable groups.
    /// </summary>
    static void DrawRichList(Gui gui, string id, IReadOnlyList<Content> options, int selectedIndex, Rect buttonRect,
        int maxVisibleItems, DropdownState state, DropdownPopup popup)
    {
        var rowHeight = buttonRect.H;
        var showSearch = options.Count >= popup.SearchThreshold;
        var rows = BuildDropdownRows(options, popup.TreeSeparator, popup.ExpandAll, state.Toggled,
            showSearch ? state.Query : "");
        var header = (string.IsNullOrEmpty(popup.Title) ? 0 : rowHeight) + (showSearch ? rowHeight : 0);
        var body = popup.Height > 0
            ? Math.Max(rowHeight, popup.Height - header)
            : Math.Min(Math.Max(1, rows.Count), Math.Max(1, maxVisibleItems)) * rowHeight;
        var width = popup.Width > 0 ? popup.Width : buttonRect.W;
        var top = buttonRect.Y + buttonRect.H + 2;
        if (top + header + body > gui.LayoutBounds.H)
        {
            top = Math.Max(0, buttonRect.Y - header - body - 2);
        }

        var chosen = -1;
        using (gui.StyledNode("listbox", id: $"{id}/list").Width(width).Height(header + body)
                   .AbsoluteScreen(buttonRect.X, top).BlockInput().Direction(Axis.Vertical).Enter())
        {
            using var focusScope = gui.EnterFocusNavigationScope($"{id}/focus");
            focusScope.SetActive();
            gui.SetZIndex(Math.Max(ListZIndex, gui.CurrentNode.Parent!.Scope.Get<LayoutNodeScopeZIndex>().Value + 1));
            UseControlFontSize(gui, gui.CurrentNode);
            if (!string.IsNullOrEmpty(popup.Title))
            {
                using (gui.Node(-1, rowHeight, $"{id}/title").ExpandWidth().Padding(gui.ControlStyle.Spacing, 0)
                           .AlignContentY(0.5f).Enter())
                {
                    gui.DrawText(popup.Title);
                }
            }

            if (showSearch)
            {
                RichSearch(gui, id, state, rowHeight);
            }

            using (gui.Node(-1, body, $"{id}/rows").ExpandWidth().Direction(Axis.Vertical).Enter())
            {
                gui.ScrollY();
                for (var position = 0; position < rows.Count; position++)
                {
                    chosen = Math.Max(chosen, RichRow(gui, id, rows, position, selectedIndex, rowHeight, state, popup));
                }
            }
        }

        CompleteDropdownSelection(gui, state, chosen, buttonRect);
    }

    static void RichSearch(Gui gui, string id, DropdownState state, float height)
    {
        using (gui.Node(-1, height, $"{id}/search").ExpandWidth().Enter())
        {
            var query = state.Query;
            gui.TextInput(ref query, placeholder: "Search…", grabFocus: state.FocusSearch, id: $"{id}/search-text")
                .Width(Size.Expand()).Height(height);
            if (gui.Pass == Pass.Pass2Render)
            {
                state.Query = query;
                state.FocusSearch = false;
            }
        }
    }

    static string RowFocusId(string id, DropdownRow row) =>
        row.Option >= 0 ? $"{id}/list/{row.Option}" : $"{id}/list/g:{row.Path}";

    /// <summary>Draws one row and returns the option index it confirmed, or -1.</summary>
    static int RichRow(Gui gui, string id, List<DropdownRow> rows, int position, int selectedIndex, float rowHeight,
        DropdownState state, DropdownPopup popup)
    {
        var row = rows[position];
        var leaf = row.Option >= 0;
        var marked = leaf && (row.Option == (state.Highlight >= 0 ? state.Highlight : selectedIndex));
        var padding = gui.ControlStyle.Spacing;
        var confirmed = -1;
        using (gui.StyledNode("option", id: RowFocusId(id, row), modifiers: marked ? SelectedModifier : NoModifiers)
                   .Height(rowHeight).ExpandWidth().Padding(padding + row.Depth * 12f, 0).AlignContentY(0.5f).Enter())
        {
            gui.CurrentNode.On<KeyDownEvent>(e => RichRowKey(gui, e, id, rows, position, state));
            PublishMenuSemantics(gui, row.Text, true, marked);
            var nodeId = gui.CurrentNode.Id;
            if (gui.Pass == Pass.Pass2Render)
            {
                gui.RegisterFocusable(parentId: $"{id}/button");
                if (gui.GetInteractable().OnClick())
                {
                    gui.RequestFocus(FocusReason.Mouse);
                    if (!leaf)
                    {
                        state.RequestedToggle = row.Path;
                    }
                    else if (!popup.ConfirmOnDoubleClick || gui.RegisterClick(nodeId) >= 2)
                    {
                        confirmed = row.Option;
                    }
                    else
                    {
                        state.Highlight = row.Option;
                        gui.RequestFrame();
                    }
                }
                else if (leaf && gui.HasFocus() && gui.IsAcceptPressed)
                {
                    confirmed = row.Option;
                }
            }

            gui.DrawText(leaf ? row.Text : $"{(row.Expanded ? "▾" : "▸")} {row.Text}");
        }

        return confirmed;
    }

    static void RichRowKey(Gui gui, KeyDownEvent e, string id, List<DropdownRow> rows, int position,
        DropdownState state)
    {
        var row = rows[position];
        switch (e.Key)
        {
            case KeyboardKey.Down:
            case KeyboardKey.Up:
                var next = (position + (e.Key == KeyboardKey.Down ? 1 : rows.Count - 1)) % rows.Count;
                gui.Focus.RequestFocus(RowFocusId(id, rows[next]), FocusReason.Keyboard);
                break;
            case KeyboardKey.Right when row.Option < 0 && !row.Expanded:
            case KeyboardKey.Left when row.Option < 0 && row.Expanded:
                state.RequestedToggle = row.Path;
                break;
            case KeyboardKey.Enter or KeyboardKey.KeyPadEnter or KeyboardKey.Space when row.Option < 0:
                state.RequestedToggle = row.Path;
                break;
            case KeyboardKey.Escape:
                CloseDropdown(gui, id, state);
                break;
            default:
                return;
        }

        gui.RequestFrame();
        e.PreventDefault();
        e.StopPropagation();
    }
}
