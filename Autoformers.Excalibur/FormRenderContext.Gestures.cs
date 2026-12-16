namespace Autoformers;

/// <summary>Per-editor interaction state that outlives a frame: pointer drags and editor focus.</summary>
public sealed partial class FormRenderContext
{
    readonly HashSet<string> _dragging = [];
    readonly HashSet<string> _focusedEditors = [];

    internal bool IsDragging(string id) => _dragging.Contains(id);

    internal void SetDragging(string id, bool dragging)
    {
        if (dragging)
        {
            _dragging.Add(id);
        }
        else
        {
            _dragging.Remove(id);
        }
    }

    /// <summary>
    /// Whether the editor <paramref name="id"/> had focus on its previous render pass and no longer does, so a delayed
    /// editor commits what was typed when the user clicks away. Call once per render pass.
    /// </summary>
    internal bool FocusLost(string id, bool focused)
    {
        if (focused)
        {
            _focusedEditors.Add(id);
            return false;
        }

        return _focusedEditors.Remove(id);
    }
}
