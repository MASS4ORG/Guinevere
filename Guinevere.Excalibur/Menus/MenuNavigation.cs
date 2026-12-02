namespace Guinevere;

public static partial class ControlsExtensions
{
    sealed record MenuAppearance(float ItemHeight, float SeparatorHeight, float MinWidth);

    /// <summary>
    /// The metrics of a menu bar's drop-downs and of a cascade menu: rows a little taller than compact controls, a thin
    /// separator and a minimum width of 80% of a field.
    /// </summary>
    static MenuAppearance DefaultMenuAppearance(Gui gui) =>
        new(gui.ControlStyle.CompactHeight + 2f, 9f, gui.ControlStyle.FieldWidth * 0.8f);

    static void PreparePopupMenuFrame(Gui gui, MenuBarState state, string id, bool isOpen,
        MenuAppearance? appearance = null)
    {
        if (gui.Pass != Pass.Pass1Build)
        {
            return;
        }

        state.Appearance = appearance ?? state.Appearance;
        state.BeginPopupFrame(gui, id, isOpen);
    }

    static Vector2 SubmenuPosition(Gui gui, List<FlyoutItem> items, Rect parent, float rowOffset,
        float fontSize, float padding, float minWidth)
    {
        var width = CalculateFlyoutWidth(items, fontSize, padding, minWidth, items.Any(
            static item => item.IsChecked != null));
        return OverlayPlacement.Beside(gui.LayoutBounds, parent, rowOffset, width);
    }

    /// <summary>Activates a row: a submenu row opens by keyboard, a leaf row runs and closes the menus.</summary>
    static void ActivateMenuRow(MenuBarState state, FlyoutItem item, int depth, int index)
    {
        if (state.Menu.Activate(item, depth, index))
        {
            RunMenuItem(state, item);
        }
    }

    static void RunMenuItem(MenuBarState state, FlyoutItem item)
    {
        if (item.IsChecked is not null && item.OnCheckChanged is not null)
        {
            item.OnCheckChanged(!item.IsChecked());
        }
        else
        {
            item.Action?.Invoke();
        }

        state.Menu.Complete();
    }

    static void DismissPopupMenuOutside(Gui gui, MenuBarState state, bool rightClick) =>
        state.Menu.DismissOutside(gui, rightClick);
}
