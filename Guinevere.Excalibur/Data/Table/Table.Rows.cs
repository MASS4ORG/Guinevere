namespace Guinevere;

public static partial class ControlsExtensions
{
    const string BodyId = "table/body";

    /// <summary>
    /// What a pointer does to a row: a press selects it (Ctrl toggles, Shift extends from the anchor) and focuses
    /// the body, a second press activates it, dragging across rows selects the range, and a right-click selects it
    /// and opens the row menu. It runs in the render pass, so a change shows in the next frame's tree.
    /// </summary>
    static void RowInteraction<TRow>(in TableBuild<TRow> b, int row, string key, TRow item)
    {
        var gui = b.Gui;
        if (gui.Pass != Pass.Pass2Render || !b.Enabled || !HasRowActions(b))
        {
            return;
        }

        var interactable = gui.GetInteractable();
        if (interactable.OnClick(out var clicks))
        {
            PressRow(b, row, key, item, clicks);
        }
        else
        {
            ExtendRowDrag(b, row, key, interactable);
        }

        OpenRowMenu(b, row, key, interactable);
    }

    /// <summary>Whether rows can be selected or have a menu or an activation handler; otherwise they take no pointer input.</summary>
    static bool HasRowActions<TRow>(in TableBuild<TRow> b) =>
        b.Options.Selection != TableSelectionMode.None || b.Typed?.RowMenu is not null || b.Typed?.RowActivated is not null;

    static void PressRow<TRow>(in TableBuild<TRow> b, int row, string key, TRow item, int clicks)
    {
        b.Gui.RequestFocus(BodyId, FocusReason.Mouse);
        SelectPressedRow(b, row, key);
        if (clicks >= 2)
        {
            b.Node.Raise(NodeSignals.Clicked);
            b.Typed?.RowActivated?.Invoke(new TableRowContext<TRow>(row, item, new RowIdentity(key), b.State));
        }
    }

    static void SelectPressedRow<TRow>(in TableBuild<TRow> b, int row, string key)
    {
        var mode = b.Options.Selection;
        var state = b.State;
        var selection = state.Selection;
        var ctrl = IsModifierDown(b.Gui, KeyboardKey.LeftControl, KeyboardKey.RightControl);
        var shift = IsModifierDown(b.Gui, KeyboardKey.LeftShift, KeyboardKey.RightShift);
        if (mode == TableSelectionMode.None)
        {
            selection.SetCurrent(row, key);
            return;
        }

        selection.Click(b.Source, mode, row, key, ctrl, shift);
        state.DragSelecting = mode == TableSelectionMode.Multiple && !ctrl && !shift;
    }

    static void ExtendRowDrag<TRow>(in TableBuild<TRow> b, int row, string key, InteractableElement interactable)
    {
        var selection = b.State.Selection;
        if (b.State.DragSelecting && b.Gui.Input.IsMouseButtonDown(MouseButton.Left) && selection.CurrentIndex != row
            && interactable.OnHover())
        {
            selection.SelectRange(b.Source, selection.AnchorIndex, row, false);
            selection.SetCurrent(row, key);
        }
    }

    static void OpenRowMenu<TRow>(in TableBuild<TRow> b, int row, string key, InteractableElement interactable)
    {
        if (b.Typed?.RowMenu is null || !interactable.OnClick(MouseButton.Right))
        {
            return;
        }

        var state = b.State;
        var mode = b.Options.Selection;
        if (mode != TableSelectionMode.None && !state.Selection.Contains(key))
        {
            state.Selection.Click(b.Source, mode, row, key, false, false);
        }

        b.Gui.RequestFocus(BodyId, FocusReason.Mouse);
        state.MenuRow = row;
        state.MenuKey = key;
        state.RowMenuOpen = true;
    }

    /// <summary>
    /// The row menu of the last right-click, while it is open. It is built only then, so a table with a menu
    /// pays nothing for it per frame; it closes when the row it belongs to has moved or gone.
    /// </summary>
    static void RowContextMenu<TRow>(in TableBuild<TRow> b)
    {
        var state = b.State;
        if (!state.RowMenuOpen || b.Typed?.RowMenu is not { } build)
        {
            return;
        }

        var row = state.MenuRow;
        if (row < 0 || row >= state.FrameRowCount || b.Source.GetRowIdentity(row).Key != state.MenuKey)
        {
            state.RowMenuOpen = false;
            return;
        }

        var context = new TableRowContext<TRow>(row, b.Source[row], new RowIdentity(state.MenuKey), state);
        b.Gui.ContextMenu(ref state.RowMenuOpen, menu => build(menu, context), id: "table/row-menu");
    }

    /// <summary>
    /// What the keys do while the body has focus: Up, Down, Page Up, Page Down, Home and End move the keyboard
    /// row (Shift extends the selection, Ctrl moves without selecting), Space toggles it, Enter activates it,
    /// Ctrl+A selects every row, and Right and Left expand and collapse its details.
    /// </summary>
    static void BodyKeys<TRow>(in TableBuild<TRow> b)
    {
        var gui = b.Gui;
        var mode = b.Options.Selection;
        var state = b.State;
        if (!CanHandleBodyKeys(b))
        {
            return;
        }

        var input = gui.Input;
        var ctrl = IsModifierDown(gui, KeyboardKey.LeftControl, KeyboardKey.RightControl);
        var shift = IsModifierDown(gui, KeyboardKey.LeftShift, KeyboardKey.RightShift);
        var selection = state.Selection;
        var last = state.FrameRowCount - 1;
        var current = selection.CurrentIndex;
        var page = Math.Max(1, (int)(state.FrameViewportHeight / b.Metrics.RowHeight) - 1);
        var target = NavigationTarget(input, current, last, page);
        if (target is { } moved)
        {
            var row = Math.Clamp(moved, 0, last);
            selection.MoveTo(b.Source, mode, row, ctrl, shift);
            EnsureRowVisible(gui, state, b.Metrics, row);
        }
        else if (ctrl && mode == TableSelectionMode.Multiple && input.IsKeyPressed(KeyboardKey.A))
        {
            selection.SelectAll(b.Source);
        }
        else if (input.IsKeyPressed(KeyboardKey.Space))
        {
            selection.ToggleCurrent(mode);
        }
        else
        {
            CurrentKeyAction(b, current);
        }
    }

    /// <summary>Runs the current row's actions for a key that is not navigation or selection.</summary>
    static void CurrentKeyAction<TRow>(in TableBuild<TRow> b, int current)
    {
        if (b.State.Selection.CurrentKey is { } key && current >= 0)
        {
            CurrentRowActions(b, current, key);
        }
    }

    static bool CanHandleBodyKeys<TRow>(in TableBuild<TRow> b) => b.Enabled
        && b.Options.Selection != TableSelectionMode.None && b.State.FrameRowCount != 0 && b.Gui.HasFocus(BodyId);

    static int? NavigationTarget(IInputHandler input, int current, int last, int page)
    {
        if (NavigationStep(input, page) is { } step)
        {
            return current < 0 ? 0 : current + step;
        }

        if (input.IsKeyPressed(KeyboardKey.Home))
        {
            return 0;
        }

        return input.IsKeyPressed(KeyboardKey.End) ? last : null;
    }

    static int? NavigationStep(IInputHandler input, int page)
    {
        if (input.IsKeyPressed(KeyboardKey.Down))
        {
            return 1;
        }

        if (input.IsKeyPressed(KeyboardKey.Up))
        {
            return -1;
        }

        if (input.IsKeyPressed(KeyboardKey.PageDown))
        {
            return page;
        }

        return input.IsKeyPressed(KeyboardKey.PageUp) ? -page : null;
    }

    /// <summary>Enter activates the keyboard row, Right expands it and Left collapses it.</summary>
    static void CurrentRowActions<TRow>(in TableBuild<TRow> b, int row, string key)
    {
        var input = b.Gui.Input;
        var enter = input.IsKeyPressed(KeyboardKey.Enter);
        var right = input.IsKeyPressed(KeyboardKey.Right);
        var left = input.IsKeyPressed(KeyboardKey.Left);
        if (!enter && !right && !left)
        {
            return;
        }

        var context = new TableRowContext<TRow>(row, b.Source[row], new RowIdentity(key), b.State);
        if (enter)
        {
            ActivateKeyRow(b, context);
        }
        else if ((right || left) && RowHasDetails(b, context))
        {
            b.State.Expansion.SetExpanded(context.Identity, right, row);
        }
    }

    static void ActivateKeyRow<TRow>(in TableBuild<TRow> b, TableRowContext<TRow> context)
    {
        b.Node.Raise(NodeSignals.Clicked);
        b.Typed?.RowActivated?.Invoke(context);
    }

    static bool RowHasDetails<TRow>(in TableBuild<TRow> b, TableRowContext<TRow> context) =>
        b.Typed?.RowDetails is { } details && details.HasDetails(context);

    /// <summary>
    /// Scrolls the body just far enough to bring a row into view. The new offset reaches the row window one
    /// frame later, which the overscan covers for a step and a page; a jump to either end shows one blank frame.
    /// </summary>
    static void EnsureRowVisible(Gui gui, TableState state, TableMetrics metrics, int row)
    {
        var offsets = state.Geometry.Offsets;
        var top = offsets?.TopOf(row) ?? row * metrics.RowHeight;
        var bottom = top + metrics.RowHeight;
        var scroll = BodyScroll(gui, state).Y;
        if (top < scroll)
        {
            gui.ScrollBy(BodyId, new Vector2(0f, top - scroll));
        }
        else if (bottom > scroll + state.FrameViewportHeight)
        {
            gui.ScrollBy(BodyId, new Vector2(0f, bottom - scroll - state.FrameViewportHeight));
        }
    }
}
