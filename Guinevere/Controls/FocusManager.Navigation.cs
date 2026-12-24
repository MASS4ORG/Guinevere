namespace Guinevere;

public partial class FocusManager
{
    static readonly (KeyboardKey Key, FocusDirection Direction)[] ArrowDirections =
    [
        (KeyboardKey.Left, FocusDirection.Left),
        (KeyboardKey.Right, FocusDirection.Right),
        (KeyboardKey.Up, FocusDirection.Up),
        (KeyboardKey.Down, FocusDirection.Down)
    ];

    /// <summary>Associates explicit next and previous focus targets with a control.</summary>
    public void SetNavigationLinks(string controlId, string? nextId = null, string? previousId = null)
    {
        if (!_focusableControls.TryGetValue(controlId, out var control))
        {
            return;
        }

        control.NextId = nextId;
        control.PreviousId = previousId;
    }

    /// <summary>Moves focus using explicit links first, then the closest control in the requested direction.</summary>
    public void Navigate(FocusDirection direction)
    {
        var candidates = GetNavigableIds();
        if (candidates.Count == 0)
        {
            return;
        }

        if (_currentFocusedId is null || !candidates.Contains(_currentFocusedId))
        {
            RequestFocus(candidates[0], FocusReason.Keyboard);
            return;
        }

        var current = _focusableControls[_currentFocusedId];
        if (TryLinkedNavigation(current, direction, candidates))
        {
            return;
        }

        if (direction <= FocusDirection.Previous)
        {
            NavigateSequential(direction, candidates);
        }
        else
        {
            NavigateSpatial(current, direction, candidates);
        }
    }

    /// <summary>
    /// Handles keyboard navigation (Tab/Shift+Tab and arrow keys) between focusable controls; Tab with Control held
    /// is left to the application.
    /// </summary>
    /// <param name="input">The input handler to check for key presses</param>
    public void HandleKeyboardNavigation(IInputHandler input)
    {
        if (input.IsKeyPressed(KeyboardKey.Tab) && !FocusedClaimsTab
            && !input.IsKeyDown(KeyboardKey.LeftControl) && !input.IsKeyDown(KeyboardKey.RightControl))
        {
            NavigateTab(input);
        }

        if (CanNavigateDirectionally)
        {
            NavigateArrows(input);
        }
    }

    void NavigateTab(IInputHandler input)
    {
        var focusableIds = GetNavigableIds();
        if (focusableIds.Count == 0)
        {
            return;
        }

        var isShiftHeld = input.IsKeyDown(KeyboardKey.LeftShift) || input.IsKeyDown(KeyboardKey.RightShift);
        if (_currentFocusedId is null || !focusableIds.Contains(_currentFocusedId))
        {
            RequestFocus(focusableIds[0], FocusReason.Keyboard);
            return;
        }

        NavigateSequential(isShiftHeld ? FocusDirection.Previous : FocusDirection.Next, focusableIds);
    }

    void NavigateArrows(IInputHandler input)
    {
        foreach (var (key, direction) in ArrowDirections)
        {
            if (input.IsKeyPressed(key))
            {
                Navigate(direction);
                return;
            }
        }
    }

    bool TryLinkedNavigation(FocusableControl current, FocusDirection direction, List<string> candidates)
    {
        var linked = direction switch
        {
            FocusDirection.Next => current.NextId,
            FocusDirection.Previous => current.PreviousId,
            _ => _directionalNeighbors.TryGetValue(_currentFocusedId!, out var neighbors)
                && neighbors.TryGetValue(direction, out var neighbor) ? neighbor : null
        };
        if (linked is not null && candidates.Contains(linked))
        {
            RequestFocus(linked, FocusReason.Keyboard);
            return true;
        }

        return false;
    }

    void NavigateSequential(FocusDirection direction, List<string> candidates)
    {
        var index = candidates.IndexOf(_currentFocusedId!);
        var step = direction == FocusDirection.Next ? 1 : candidates.Count - 1;
        RequestFocus(candidates[(index + step) % candidates.Count], FocusReason.Keyboard);
    }

    void NavigateSpatial(FocusableControl current, FocusDirection direction, List<string> candidates)
    {
        if (current.NavigationPosition is not { } origin)
        {
            return;
        }

        var target = candidates
            .Where(id => id != _currentFocusedId && _focusableControls[id].NavigationPosition is not null)
            .Select(id => (Id: id, Delta: _focusableControls[id].NavigationPosition!.Value - origin))
            .Where(x => IsInDirection(x.Delta, direction))
            .OrderBy(x => NavigationDistance(x.Delta, direction))
            .Select(x => x.Id)
            .FirstOrDefault();
        if (target is not null)
        {
            RequestFocus(target, FocusReason.Keyboard);
        }
    }

    List<string> GetNavigableIds()
    {
        var ids = new List<string>(_frameControlOrder.Count);
        foreach (var id in _frameControlOrder)
        {
            if (_focusableControls.TryGetValue(id, out var control) && control.CanReceiveFocus
                && (ActiveScopeId is null || control.ScopeId == ActiveScopeId))
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    static bool IsInDirection(Vector2 delta, FocusDirection direction) => direction switch
    {
        FocusDirection.Left => delta.X < 0,
        FocusDirection.Right => delta.X > 0,
        FocusDirection.Up => delta.Y < 0,
        FocusDirection.Down => delta.Y > 0,
        _ => false
    };

    static float NavigationDistance(Vector2 delta, FocusDirection direction)
    {
        var horizontal = direction is FocusDirection.Left or FocusDirection.Right;
        var primary = horizontal ? MathF.Abs(delta.X) : MathF.Abs(delta.Y);
        var secondary = horizontal ? MathF.Abs(delta.Y) : MathF.Abs(delta.X);
        return primary + secondary * 2;
    }
}
