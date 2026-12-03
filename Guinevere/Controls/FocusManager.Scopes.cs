namespace Guinevere;

public partial class FocusManager
{
    readonly Dictionary<string, FocusNavigationScopeState> _scopes = new();
    readonly List<string> _scopeStack = [];
    readonly HashSet<string> _frameScopeIds = [];

    /// <summary>The scope that currently owns keyboard navigation, if any.</summary>
    public string? ActiveScopeId { get; private set; }

    internal string? CurrentRegistrationScopeId => _scopeStack.Count == 0 ? null : _scopeStack[^1];

    /// <summary>Begins registering controls in a nestable focus-navigation scope.</summary>
    public FocusNavigationScope EnterScope(string scopeId, string? restoreFocusId = null)
    {
        _frameScopeIds.Add(scopeId);
        if (!_scopes.TryGetValue(scopeId, out var scope))
        {
            _scopes[scopeId] = scope = new FocusNavigationScopeState();
        }

        scope.ParentId = CurrentRegistrationScopeId;
        if (restoreFocusId is not null)
        {
            scope.RestoreFocusId = restoreFocusId;
        }

        _scopeStack.Add(scopeId);
        return new FocusNavigationScope(this, scopeId);
    }

    /// <summary>Makes a scope the sole owner of Tab and directional navigation.</summary>
    public void ActivateScope(string scopeId, string? restoreFocusId = null) =>
        ActivateScope(scopeId, restoreFocusId, autoFocus: true);

    internal void ActivateScope(string scopeId, string? restoreFocusId, bool autoFocus)
    {
        if (!_scopes.TryGetValue(scopeId, out var scope))
        {
            return;
        }

        scope.AutoFocus = autoFocus;
        if (ActiveScopeId != scopeId)
        {
            scope.RestoreFocusId = restoreFocusId ?? _nextFrameFocusId ?? _currentFocusedId;
            ActiveScopeId = scopeId;
        }
    }

    internal void ExitScope(string scopeId)
    {
        if (_scopeStack.Count > 0 && _scopeStack[^1] == scopeId)
        {
            _scopeStack.RemoveAt(_scopeStack.Count - 1);
        }
    }

    /// <summary>Releases focus scheduled for this scope without disturbing focus requested elsewhere.</summary>
    internal bool ClearFocusInScope(string scopeId)
    {
        if (_nextFrameFocusId is not { } id || !_focusableControls.TryGetValue(id, out var control)
            || control.ScopeId != scopeId)
        {
            return false;
        }

        _nextFrameFocusId = null;
        _focusChangedThisFrame = true;
        return true;
    }
}

class FocusNavigationScopeState
{
    public string? ParentId { get; set; }
    public string? RestoreFocusId { get; set; }
    public bool AutoFocus { get; set; }
}

/// <summary>A frame-local registration scope that can constrain keyboard navigation.</summary>
public sealed class FocusNavigationScope : IDisposable
{
    readonly FocusManager _manager;
    readonly string _id;
    internal FocusNavigationScope(FocusManager manager, string id) => (_manager, _id) = (manager, id);
    /// <summary>Activates this scope until it is no longer registered in a frame.</summary>
    public void SetActive(string? restoreFocusId = null) => _manager.ActivateScope(_id, restoreFocusId);
    /// <summary>
    /// Restricts keyboard navigation to this scope without moving focus into it, so a pointer-opened popup leaves focus
    /// where it was. Focus enters the scope on the first navigation key or an explicit focus request.
    /// </summary>
    public void SetActiveWithoutAutoFocus() => _manager.ActivateScope(_id, restoreFocusId: null, autoFocus: false);
    /// <summary>Leaves the registration scope.</summary>
    public void Dispose() => _manager.ExitScope(_id);
}
