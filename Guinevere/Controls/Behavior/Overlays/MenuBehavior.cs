namespace Guinevere;

/// <summary>
/// A headless menu tree driver: which top-level menu is open, the keyboard path through submenus, pointer
/// hover-intent submenu switching and outside-press dismissal. It works over <see cref="IMenuItem"/> rows and
/// takes every metric from the caller; live state is snapshotted per frame so both passes see one tree.
/// </summary>
/// <param name="switchDelay">Seconds an open submenu survives while the pointer crosses other rows toward it.</param>
public sealed class MenuBehavior(float switchDelay = MenuBehavior.DefaultSwitchDelay)
{
    /// <summary>The default seconds an open submenu survives while the pointer crosses other rows.</summary>
    public const float DefaultSwitchDelay = 0.3f;

    sealed class Branch
    {
        public int OpenIndex = -1;
        public float LastInside;
        public Rect Rect;
    }

    readonly List<int> _keyboardPath = [];
    readonly Dictionary<string, Branch> _branches = [];
    readonly Dictionary<string, int> _frameBranches = [];
    readonly List<Rect> _submenuRects = [];
    List<int> _frameKeyboardPath = [];
    List<Rect> _titleRects = [];
    List<Rect> _frameTitleRects = [];
    Vector2 _previousMouse;
    bool _popupOpen;
    bool _keyboardOpenPending;

    /// <summary>The open top-level menu, or -1 when none is open; a popup menu is open at index 0.</summary>
    public int OpenIndex { get; set; } = -1;

    /// <summary>The open top-level menu as snapshotted at the start of the frame.</summary>
    public int FrameOpenIndex { get; private set; } = -1;

    /// <summary>Whether the keyboard, rather than the pointer, drives the selection.</summary>
    public bool KeyboardActive { get; private set; }

    /// <summary>Whether the keyboard drove the selection at the start of the frame.</summary>
    public bool FrameKeyboardActive { get; private set; }

    /// <summary>Whether a collapsed menu bar is showing its titles.</summary>
    public bool Expanded { get; set; }

    /// <summary>Whether a collapsed menu bar was showing its titles at the start of the frame.</summary>
    public bool FrameExpanded { get; private set; }

    /// <summary>Whether a leaf row was completed since the frame began.</summary>
    public bool Activated { get; private set; }

    /// <summary>The selected row index at each open menu depth, innermost last.</summary>
    public IReadOnlyList<int> KeyboardPath => _keyboardPath;

    /// <summary>The keyboard path as snapshotted at the start of the frame.</summary>
    public IReadOnlyList<int> FrameKeyboardPath => _frameKeyboardPath;

    /// <summary>The menu bar's rect as last recorded.</summary>
    public Rect BarRect { get; set; }

    /// <summary>The menu bar's rect as snapshotted at the start of the frame.</summary>
    public Rect FrameBarRect { get; private set; }

    /// <summary>
    /// Snapshots the live state for both passes, clears the panel rects and drops keyboard mode when the pointer moves
    /// over a menu panel or a menu bar title.
    /// </summary>
    public void BeginFrame(Gui gui, string scopeId)
    {
        var mouse = gui.LocalMousePosition;
        if (Vector2.DistanceSquared(mouse, _previousMouse) > MotionEpsilon && PointerOverMenu(gui))
        {
            KeyboardActive = false;
            if (gui.Focus.ClearFocusInScope($"{scopeId}/focus"))
            {
                gui.RequestFrame();
            }
        }

        _submenuRects.Clear();
        _previousMouse = mouse;
        FrameOpenIndex = OpenIndex;
        FrameKeyboardActive = KeyboardActive;
        FrameExpanded = Expanded;
        _frameKeyboardPath = [.. _keyboardPath];
        _frameTitleRects = [.. _titleRects];
        FrameBarRect = BarRect;
        Activated = false;
        _frameBranches.Clear();
    }

    /// <summary>
    /// Starts a popup menu's frame on the build pass: closed menus reset, open ones show their root menu. When the
    /// menu opens this frame by keyboard or gamepad, <paramref name="viaKeyboard"/> selects its first row.
    /// </summary>
    public void BeginPopupFrame(Gui gui, string scopeId, bool isOpen, bool viaKeyboard = false)
    {
        if (gui.Pass != Pass.Pass1Build)
        {
            return;
        }

        if (!isOpen)
        {
            Reset();
        }
        else if (!_popupOpen && viaKeyboard)
        {
            KeyboardActive = true;
            _keyboardOpenPending = true;
        }

        _popupOpen = isOpen;
        OpenIndex = isOpen ? 0 : -1;
        BeginFrame(gui, scopeId);
    }

    /// <summary>Closes every menu and clears keyboard and hover state.</summary>
    public void Reset()
    {
        OpenIndex = -1;
        KeyboardActive = false;
        Expanded = false;
        _keyboardOpenPending = false;
        _keyboardPath.Clear();
        _branches.Clear();
    }

    /// <summary>
    /// Opens the top-level menu at <paramref name="index"/> with a clean hover state; opened
    /// <paramref name="viaKeyboard"/>, it selects its first row once the keyboard is handled.
    /// </summary>
    public void OpenTitle(int index, bool viaKeyboard = false)
    {
        OpenIndex = index;
        _branches.Clear();
        _keyboardPath.Clear();
        KeyboardActive = viaKeyboard;
        _keyboardOpenPending = viaKeyboard;
    }

    /// <summary>
    /// Applies a title's input: activating toggles its menu, and hovering switches to it while another menu is open.
    /// <paramref name="viaKeyboard"/> says the activation came from the keyboard or a gamepad.
    /// </summary>
    public void UpdateTitle(int index, bool hovered, bool activated, bool viaKeyboard = false)
    {
        var open = FrameOpenIndex == index;
        if (activated && open)
        {
            Reset();
        }
        else if (activated || (FrameOpenIndex >= 0 && !open && hovered))
        {
            OpenTitle(index, activated && viaKeyboard);
        }
    }

    /// <summary>
    /// Sizes the title list to <paramref name="count"/> titles, dropping recorded rects when it changes.
    /// </summary>
    public void SyncTitles(int count)
    {
        if (_titleRects.Count != count)
        {
            _titleRects = [.. Enumerable.Repeat(new Rect(), count)];
        }
    }

    /// <summary>Records where a title was laid out.</summary>
    public void RecordTitle(int index, Rect rect) => _titleRects[index] = rect;

    /// <summary>The snapshotted rect of a title, or null when the index is out of range.</summary>
    public Rect? FrameTitleRect(int index) =>
        index >= 0 && index < _frameTitleRects.Count ? _frameTitleRects[index] : null;

    /// <summary>
    /// Records the rect of a laid-out menu panel, which counts as inside for outside-press dismissal.
    /// </summary>
    public void AddSubmenuRect(Rect rect) => _submenuRects.Add(rect);

    /// <summary>
    /// Settles which submenu of the menu <paramref name="id"/> is open: the keyboard path wins, otherwise the hovered
    /// row, kept open for the switch delay while the pointer crosses other rows toward it.
    /// </summary>
    /// <returns>The open row index, or -1.</returns>
    public int ResolveBranch(Gui gui, string id, IReadOnlyList<IMenuItem> items, Rect rect, int hovered, int depth)
    {
        if (gui.Pass != Pass.Pass1Build)
        {
            return _frameBranches.GetValueOrDefault(id, -1);
        }

        if (!_branches.TryGetValue(id, out var branch))
        {
            _branches[id] = branch = new Branch();
        }

        branch.Rect = rect;
        var index = UpdateBranch(gui, id, items, hovered, depth, branch);
        _frameBranches[id] = index;
        return index;
    }

    /// <summary>
    /// Applies Cancel (closes everything), Up and Down (next selectable row), Right and Left (enter or leave a submenu)
    /// and Accept to the keyboard path.
    /// </summary>
    /// <returns>The leaf row Accept activated, which the caller runs and then completes; otherwise null.</returns>
    public IMenuItem? HandleKeyboard(Gui gui, IReadOnlyList<IMenuItem> root)
    {
        if (gui.IsCancelPressed)
        {
            Reset();
            return null;
        }

        var items = ResolveKeyboardMenu(root);
        if (SelectFirstOnKeyboardOpen(items))
        {
            return null;
        }

        StepKeyboard(gui, items);
        if (_keyboardPath.Count == 0)
        {
            return null;
        }

        var index = _keyboardPath[^1];
        return index < 0 || index >= items.Count ? null : HandleBranchKeys(gui, items, index);
    }

    /// <summary>
    /// Activates the row at <paramref name="index"/> of the menu at <paramref name="depth"/>: a submenu row opens by
    /// keyboard, a leaf row reports true so the caller can run it and call <see cref="Complete"/>.
    /// </summary>
    public bool Activate(IMenuItem item, int depth, int index)
    {
        if (!item.IsEnabled || item.IsSeparator)
        {
            return false;
        }

        if (!HasSubmenu(item))
        {
            return true;
        }

        while (_keyboardPath.Count <= depth)
        {
            _keyboardPath.Add(-1);
        }

        _keyboardPath[depth] = index;
        _keyboardPath.RemoveRange(depth + 1, _keyboardPath.Count - depth - 1);
        _keyboardPath.Add(NextSelectableIndex(item.Children!, -1, 1));
        KeyboardActive = true;
        return false;
    }

    /// <summary>Marks the frame as activated and closes every menu, after the caller ran a leaf row.</summary>
    public void Complete()
    {
        Activated = true;
        Reset();
    }

    /// <summary>
    /// Whether the keyboard path ends on the row at <paramref name="index"/> of the menu at <paramref name="depth"/>.
    /// </summary>
    public bool IsKeyboardTarget(int depth, int index) =>
        KeyboardActive && _keyboardPath.Count == depth + 1 && _keyboardPath[depth] == index;

    /// <summary>
    /// Whether the snapshotted keyboard path passes through the row at <paramref name="index"/> of the menu at
    /// <paramref name="depth"/>.
    /// </summary>
    public bool IsRowSelected(int depth, int index) =>
        FrameKeyboardActive && _frameKeyboardPath.Count > depth && _frameKeyboardPath[depth] == index;

    /// <summary>
    /// Closes a popup menu when a left press, or a right press when <paramref name="rightClick"/>, lands outside every
    /// menu panel; returns whether it closed.
    /// </summary>
    public bool DismissOutside(Gui gui, bool rightClick)
    {
        var pressed = gui.Input.IsMouseButtonPressed(MouseButton.Left)
            || (rightClick && gui.Input.IsMouseButtonPressed(MouseButton.Right));
        return pressed && !PointerInPanel(gui) && CloseAll();
    }

    /// <summary>Closes the bar's open menu when a left press lands outside every title and menu panel.</summary>
    public bool DismissBarOutside(Gui gui)
    {
        if (gui.Pass != Pass.Pass2Render || FrameOpenIndex < 0 || !gui.Input.IsMouseButtonPressed(MouseButton.Left))
        {
            return false;
        }

        return !_titleRects.Any(gui.IsPointerIn) && !PointerInPanel(gui) && CloseAll();
    }

    /// <summary>
    /// The next enabled, non-separator row from <paramref name="from"/> in direction <paramref name="delta"/>,
    /// wrapping; -1 if none.
    /// </summary>
    public static int NextSelectableIndex(IReadOnlyList<IMenuItem> items, int from, int delta)
    {
        var count = items.Count;
        for (var step = 1; step <= count; step++)
        {
            var index = (from + delta * step) % count;
            index += index < 0 ? count : 0;
            if (!items[index].IsSeparator && items[index].IsEnabled)
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>
    /// The row under <paramref name="mouse"/> in a menu panel at <paramref name="panel"/>, or -1 outside it.
    /// </summary>
    public static int HoveredRow(IReadOnlyList<IMenuItem> items, Rect panel, Vector2 mouse, float itemHeight,
        float separatorHeight)
    {
        if (!panel.Contains(mouse))
        {
            return -1;
        }

        var relative = mouse.Y - panel.Y;
        var top = 0f;
        for (var i = 0; i < items.Count; i++)
        {
            var height = items[i].IsSeparator ? separatorHeight : itemHeight;
            if (relative >= top && relative < top + height)
            {
                return i;
            }

            top += height;
        }

        return -1;
    }

    /// <summary>The distance from the top of a menu panel to the row at <paramref name="index"/>.</summary>
    public static float RowOffset(IReadOnlyList<IMenuItem> items, int index, float itemHeight, float separatorHeight)
    {
        var y = 0f;
        for (var i = 0; i < index; i++)
        {
            y += items[i].IsSeparator ? separatorHeight : itemHeight;
        }

        return y;
    }

    const float MotionEpsilon = 1e-6f;

    static bool HasSubmenu(IMenuItem item) => item.Children is { Count: > 0 };

    static bool IsValidSubmenu(IReadOnlyList<IMenuItem> items, int index) =>
        index >= 0 && index < items.Count && items[index].IsEnabled && HasSubmenu(items[index]);

    bool PointerInPanel(Gui gui) => _submenuRects.Any(gui.IsPointerIn);

    bool PointerOverMenu(Gui gui) => PointerInPanel(gui) || _titleRects.Any(gui.IsPointerIn);

    bool SelectFirstOnKeyboardOpen(IReadOnlyList<IMenuItem> items)
    {
        if (!_keyboardOpenPending)
        {
            return false;
        }

        _keyboardOpenPending = false;
        KeyboardActive = true;
        if (_keyboardPath.Count == 0)
        {
            _keyboardPath.Add(NextSelectableIndex(items, -1, 1));
        }

        return true;
    }

    bool CloseAll()
    {
        Reset();
        return true;
    }

    int UpdateBranch(Gui gui, string id, IReadOnlyList<IMenuItem> items, int hovered, int depth, Branch branch)
    {
        if (FrameKeyboardActive)
        {
            branch.OpenIndex = _frameKeyboardPath.Count > depth + 1 ? _frameKeyboardPath[depth] : -1;
            return branch.OpenIndex;
        }

        if (!IsValidSubmenu(items, branch.OpenIndex))
        {
            branch.OpenIndex = -1;
        }

        if (branch.OpenIndex >= 0 && KeepBranchOpen(gui, id, items, hovered, branch))
        {
            return branch.OpenIndex;
        }

        ChangeBranch(id, branch, IsValidSubmenu(items, hovered) ? hovered : -1);
        branch.LastInside = gui.Clock.Elapsed;
        return branch.OpenIndex;
    }

    bool KeepBranchOpen(Gui gui, string id, IReadOnlyList<IMenuItem> items, int hovered, Branch branch)
    {
        var now = gui.Clock.Elapsed;
        if (hovered == branch.OpenIndex || PointerInChild(gui, $"{id}/{items[branch.OpenIndex].Key}"))
        {
            branch.LastInside = now;
            return true;
        }

        // Delay switching as the pointer crosses neighboring rows on its way to the child panel.
        var outside = now - branch.LastInside;
        if (gui.Input.IsMouseButtonPressed(MouseButton.Left) || outside >= switchDelay)
        {
            return false;
        }

        gui.RequestFrameIn(switchDelay - outside);
        return true;
    }

    bool PointerInChild(Gui gui, string childId) => _branches.Any(pair =>
        (pair.Key == childId || pair.Key.StartsWith(childId + "/", StringComparison.Ordinal))
        && gui.IsPointerIn(pair.Value.Rect));

    void ChangeBranch(string id, Branch branch, int candidate)
    {
        if (candidate == branch.OpenIndex)
        {
            return;
        }

        foreach (var descendant in _branches.Keys
                     .Where(key => key.StartsWith(id + "/", StringComparison.Ordinal)).ToArray())
        {
            _branches.Remove(descendant);
        }

        branch.OpenIndex = candidate;
    }

    IReadOnlyList<IMenuItem> ResolveKeyboardMenu(IReadOnlyList<IMenuItem> root)
    {
        var items = root;
        for (var depth = 0; depth < _keyboardPath.Count - 1; depth++)
        {
            var index = _keyboardPath[depth];
            if (index < 0 || index >= items.Count || items[index].Children is not { } child)
            {
                _keyboardPath.RemoveRange(depth, _keyboardPath.Count - depth);
                break;
            }

            items = child;
        }

        return items;
    }

    void StepKeyboard(Gui gui, IReadOnlyList<IMenuItem> items)
    {
        var down = gui.IsNavigationPressed(FocusDirection.Down);
        var up = gui.IsNavigationPressed(FocusDirection.Up);
        if (!down && !up)
        {
            return;
        }

        KeyboardActive = true;
        if (_keyboardPath.Count == 0)
        {
            _keyboardPath.Add(-1);
        }

        _keyboardPath[^1] = NextSelectableIndex(items, _keyboardPath[^1], down ? 1 : -1);
    }

    IMenuItem? HandleBranchKeys(Gui gui, IReadOnlyList<IMenuItem> items, int index)
    {
        var item = items[index];
        if (gui.IsNavigationPressed(FocusDirection.Right) && HasSubmenu(item))
        {
            KeyboardActive = true;
            _keyboardPath.Add(NextSelectableIndex(item.Children!, -1, 1));
        }
        else if (gui.IsNavigationPressed(FocusDirection.Left) && _keyboardPath.Count > 1)
        {
            _keyboardPath.RemoveAt(_keyboardPath.Count - 1);
        }
        else if (KeyboardActive && gui.IsAcceptPressed && Activate(item, _keyboardPath.Count - 1, index))
        {
            return item;
        }

        return null;
    }
}
