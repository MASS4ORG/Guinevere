namespace Guinevere;

/// <summary>
/// Represents a control that can participate in the focus system.
/// </summary>
public class FocusableControl
{
    /// <summary>
    /// ID of the parent control, or null if this is a root control.
    /// </summary>
    public string? ParentId { get; set; }

    /// <summary>
    /// Whether this control can receive keyboard focus.
    /// </summary>
    public bool CanReceiveFocus { get; set; } = true;

    /// <summary>The navigation scope containing this control.</summary>
    public string? ScopeId { get; set; }
    /// <summary>Explicit target used by forward navigation.</summary>
    public string? NextId { get; set; }
    /// <summary>Explicit target used by reverse navigation.</summary>
    public string? PreviousId { get; set; }
    /// <summary>Center point used to choose a directional navigation target.</summary>
    public Vector2? NavigationPosition { get; set; }
    /// <summary>Whether the control uses the arrow keys itself, so they never move focus away from it.</summary>
    public bool ClaimsArrowKeys { get; set; }
    /// <summary>Whether the control uses Tab itself, such as a code editor indenting, so Tab never moves focus.</summary>
    public bool ClaimsTab { get; set; }
}

/// <summary>Keyboard focus movement directions.</summary>
public enum FocusDirection
{
    /// <summary>Move forward in registration order.</summary>
    Next,
    /// <summary>Move backward in registration order.</summary>
    Previous,
    /// <summary>Move to the closest control on the left.</summary>
    Left,
    /// <summary>Move to the closest control on the right.</summary>
    Right,
    /// <summary>Move to the closest control above.</summary>
    Up,
    /// <summary>Move to the closest control below.</summary>
    Down
}

/// <summary>
/// Indicates the reason why focus was requested or changed.
/// </summary>
public enum FocusReason
{
    /// <summary>
    /// Focus was set programmatically via code.
    /// </summary>
    Programmatic,

    /// <summary>
    /// Focus was changed via keyboard navigation (Tab/Shift+Tab).
    /// </summary>
    Keyboard,

    /// <summary>
    /// Focus was changed via mouse click.
    /// </summary>
    Mouse
}
