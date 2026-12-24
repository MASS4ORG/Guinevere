namespace Guinevere;

/// <summary>
/// Manages focus state and navigation for GUI controls, providing Tab/Shift+Tab navigation
/// and cascaded focus behavior similar to Dear ImGui and other IM GUI libraries.
/// </summary>
public partial class FocusManager
{
    readonly Dictionary<string, FocusableControl> _focusableControls = new();
    readonly List<string> _frameControlOrder = [];
    readonly HashSet<string> _textInputIds = [];
    readonly List<string> _staleIds = [];
    string? _currentFocusedId;
    string? _nextFrameFocusId;
    bool _focusChangedThisFrame;
    FocusReason _nextFrameFocusReason = FocusReason.Programmatic;

    /// <summary>Why the focused control got focus, so a control can react to Tab differently to a click.</summary>
    public FocusReason CurrentFocusReason { get; private set; } = FocusReason.Programmatic;

    /// <summary>
    /// Gets the ID of the currently focused control, or null if no control has focus.
    /// </summary>
    public string? CurrentFocusedId => _currentFocusedId;

    /// <summary>
    /// Gets whether any control currently has focus.
    /// </summary>
    public bool HasAnyFocus => _currentFocusedId != null;

    /// <summary>Whether the focused control is an editor that must receive typed keystrokes.</summary>
    public bool IsTextInputFocused => _currentFocusedId is not null && _textInputIds.Contains(_currentFocusedId);

    bool FocusedClaimsArrowKeys =>
        _currentFocusedId is not null && _focusableControls.TryGetValue(_currentFocusedId, out var control)
        && control.ClaimsArrowKeys;

    bool FocusedClaimsTab =>
        _currentFocusedId is not null && _focusableControls.TryGetValue(_currentFocusedId, out var control)
        && control.ClaimsTab;

    internal bool CanNavigateDirectionally => !IsTextInputFocused && !FocusedClaimsArrowKeys;

    /// <summary>Marks a focusable control as a text editor.</summary>
    public void RegisterTextInput(string controlId) => _textInputIds.Add(controlId);

    /// <summary>
    /// Gets whether the focus state changed during the current frame.
    /// </summary>
    public bool FocusChangedThisFrame => _focusChangedThisFrame;

    /// <summary>
    /// Registers a control as focusable for the current frame.
    /// </summary>
    /// <param name="controlId">Unique identifier for the control</param>
    /// <param name="parentId">ID of the parent control for cascaded focus, or null if no parent</param>
    /// <param name="canReceiveFocus">Whether this control can receive keyboard focus</param>
    /// <param name="isInteractable">Whether this control responds to mouse interactions</param>
    public void RegisterFocusableControl(string controlId, string? parentId = null,
        bool canReceiveFocus = true, bool isInteractable = true) =>
        RegisterFocusableControl(controlId, parentId, canReceiveFocus, isInteractable, null);

    /// <summary>Registers a focusable control with a center for directional navigation.</summary>
    /// <param name="controlId">Unique identifier for the control.</param>
    /// <param name="navigationPosition">Center used for directional navigation.</param>
    public void RegisterFocusableControl(string controlId, Vector2? navigationPosition) =>
        RegisterFocusableControl(controlId, null, true, true, navigationPosition);

    /// <summary>Registers a focusable control with a center for directional navigation.</summary>
    /// <param name="controlId">Unique identifier for the control.</param>
    /// <param name="parentId">Logical parent control, if any.</param>
    /// <param name="canReceiveFocus">Whether the control can receive keyboard focus.</param>
    /// <param name="isInteractable">Whether the control responds to pointer interaction.</param>
    /// <param name="navigationPosition">Center used for directional navigation.</param>
    public void RegisterFocusableControl(string controlId, string? parentId, bool canReceiveFocus,
        bool isInteractable, Vector2? navigationPosition)
    {
        if (!_focusableControls.ContainsKey(controlId))
        {
            _focusableControls[controlId] = new FocusableControl
            {
                ParentId = parentId,
                CanReceiveFocus = canReceiveFocus,
                ScopeId = CurrentRegistrationScopeId,
                NavigationPosition = navigationPosition
            };
        }
        else
        {
            // Update existing control info
            var control = _focusableControls[controlId];
            control.ParentId = parentId;
            control.CanReceiveFocus = canReceiveFocus;
            control.ScopeId = CurrentRegistrationScopeId;
            control.NavigationPosition = navigationPosition;
        }

        if (!canReceiveFocus && _currentFocusedId == controlId)
        {
            ClearFocus();
        }

        // Track the order controls are registered this frame
        if (!_frameControlOrder.Contains(controlId))
        {
            _frameControlOrder.Add(controlId);
        }
    }

    /// <summary>
    /// Checks if the specified control currently has focus.
    /// </summary>
    /// <param name="controlId">The control ID to check</param>
    /// <returns>True if the control has focus, false otherwise</returns>
    public bool HasFocus(string controlId)
    {
        return _currentFocusedId == controlId;
    }

    /// <summary>
    /// Checks if the specified control or any of its descendants has focus.
    /// </summary>
    /// <param name="controlId">The control ID to check</param>
    /// <returns>True if the control or its descendants have focus, false otherwise</returns>
    public bool HasFocusWithin(string controlId)
    {
        if (_currentFocusedId == null)
        {
            return false;
        }

        // Check if the control itself has focus
        if (_currentFocusedId == controlId)
        {
            return true;
        }

        // Check if any descendant has focus by walking up the parent chain
        var current = _currentFocusedId;
        while (current != null)
        {
            if (_focusableControls.TryGetValue(current, out var control))
            {
                if (control.ParentId == controlId)
                {
                    return true;
                }

                current = control.ParentId;
            }
            else
            {
                break;
            }
        }

        return false;
    }

    /// <summary>
    /// Requests focus for the specified control.
    /// </summary>
    /// <param name="controlId">The control ID to focus</param>
    /// <param name="reason">The reason for the focus request</param>
    public void RequestFocus(string controlId, FocusReason reason = FocusReason.Programmatic)
    {
        if (_focusableControls.TryGetValue(controlId, out var control) && control.CanReceiveFocus)
        {
            if (_currentFocusedId != controlId)
            {
                _nextFrameFocusId = controlId;
                _nextFrameFocusReason = reason;
                _focusChangedThisFrame = true;
            }
        }
    }

    /// <summary>
    /// Marks a control that uses the arrow keys itself, such as a list or tree, so pressing them while it has focus
    /// never also moves focus to a neighbouring control.
    /// </summary>
    public void SetClaimsArrowKeys(string controlId, bool claims)
    {
        if (_focusableControls.TryGetValue(controlId, out var control))
        {
            control.ClaimsArrowKeys = claims;
        }
    }

    /// <summary>
    /// Marks a control that uses Tab itself, such as a code editor, so pressing Tab while it has focus indents
    /// instead of moving focus. Call it after registering the control.
    /// </summary>
    public void SetClaimsTab(string controlId, bool claims)
    {
        if (_focusableControls.TryGetValue(controlId, out var control))
        {
            control.ClaimsTab = claims;
        }
    }

    /// <summary>
    /// Clears focus from all controls.
    /// </summary>
    public void ClearFocus()
    {
        if (_currentFocusedId != null)
        {
            _nextFrameFocusId = null;
            _focusChangedThisFrame = true;
        }
    }

    /// <summary>
    /// Should be called at the beginning of each frame to prepare for focus management.
    /// </summary>
    public void BeginFrame()
    {
        RememberFocus();
        _directionalNeighbors.Clear();
        _frameControlOrder.Clear();
        _frameScopeIds.Clear();
        _scopeStack.Clear();
        _focusChangedThisFrame = false;

        // Apply any pending focus changes from the previous frame
        if (_nextFrameFocusId != _currentFocusedId)
        {
            _currentFocusedId = _nextFrameFocusId;
            CurrentFocusReason = _nextFrameFocusReason;
            _focusChangedThisFrame = true;
        }
    }

    /// <summary>
    /// Should be called at the end of each frame to clean up focus management.
    /// </summary>
    public void EndFrame()
    {
        // Remove controls that weren't registered this frame
        _staleIds.Clear();
        foreach (var id in _focusableControls.Keys)
        {
            if (!_frameControlOrder.Contains(id))
            {
                _staleIds.Add(id);
            }
        }

        foreach (var id in _staleIds)
        {
            _focusableControls.Remove(id);

            // If the removed control had focus, clear focus
            if (_currentFocusedId == id)
            {
                _currentFocusedId = null;

                // Another control may have asked for the keyboard in the frame this one disappeared.
                if (_nextFrameFocusId == id)
                {
                    _nextFrameFocusId = null;
                }
            }
        }

        RestoreActiveScope();

        _staleIds.Clear();
        foreach (var id in _scopes.Keys)
        {
            if (!_frameScopeIds.Contains(id))
            {
                _staleIds.Add(id);
            }
        }

        foreach (var id in _staleIds)
        {
            _scopes.Remove(id);
        }

        _staleIds.Clear();
    }

    /// <summary>
    /// Gets all parent IDs in the hierarchy chain for cascaded focus checking.
    /// </summary>
    /// <param name="controlId">The control to get parents for</param>
    /// <returns>List of parent IDs from immediate parent to root</returns>
    public List<string> GetParentChain(string controlId)
    {
        var parents = new List<string>();
        var current = controlId;

        while (current != null && _focusableControls.TryGetValue(current, out var control))
        {
            if (control.ParentId != null)
            {
                parents.Add(control.ParentId);
                current = control.ParentId;
            }
            else
            {
                break;
            }
        }

        return parents;
    }
}
