namespace Guinevere;

/// <summary>
/// The open and dismiss rules of a popup, modal popup or dialog: it follows a caller's open flag, ignores the press
/// that opened it, closes on Cancel or a press outside, and remembers its laid-out size for centering and clamping.
/// </summary>
public sealed class PopupBehavior
{
    /// <summary>Whether the popup is open; the caller writes it back to its own flag after each frame.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Screen position of the popup's top-left corner while it is open.</summary>
    public Vector2 Position { get; set; }

    /// <summary>Whether a press outside the popup closes it.</summary>
    public bool CloseOnOutsidePress { get; set; } = true;

    /// <summary>Whether the semantic Cancel action closes the popup.</summary>
    public bool CloseOnCancel { get; set; } = true;

    /// <summary>
    /// Whether the popup opened since the guard was last consumed. The press that opens a popup is outside it, so
    /// this keeps the outside-press rule from closing it again at once.
    /// </summary>
    public bool JustOpened { get; private set; }

    /// <summary>The popup's size as last laid out, or zero before its first layout.</summary>
    public Vector2 Size { get; private set; }

    /// <summary>Whether a layout size has been recorded.</summary>
    public bool HasSize => Size.X > 0f;

    /// <summary>Copies the caller's open flag, and the position when given, into the behavior.</summary>
    public void Sync(bool isOpen, Vector2? position = null)
    {
        if (isOpen != IsOpen)
        {
            IsOpen = isOpen;
            JustOpened = isOpen;
        }

        if (isOpen && position.HasValue)
        {
            Position = position.Value;
        }
    }

    /// <summary>Closes the popup.</summary>
    public void Close() => IsOpen = false;

    /// <summary>Clears <see cref="JustOpened"/> once the frame is done with it.</summary>
    public void ConsumeJustOpened() => JustOpened = false;

    /// <summary>Closes the popup on the render pass when Cancel is pressed; returns whether it closed.</summary>
    public bool HandleCancel(Gui gui)
    {
        if (gui.Pass != Pass.Pass2Render || !CloseOnCancel || !gui.IsCancelPressed)
        {
            return false;
        }

        IsOpen = false;
        return true;
    }

    /// <summary>
    /// The popup's centered corner in <paramref name="bounds"/>, clamped; <paramref name="fallback"/> is the size
    /// used before the first layout.
    /// </summary>
    public Vector2 CenteredPosition(Rect bounds, Vector2 fallback) =>
        OverlayPlacement.CenterClamped(bounds, HasSize ? Size : fallback);

    /// <summary>
    /// Records the laid-out size when it moved by more than <paramref name="tolerance"/>; returns whether it changed.
    /// </summary>
    public bool RecordSize(Vector2 laidOut, float tolerance = 0f)
    {
        if (Vector2.Distance(laidOut, Size) <= tolerance)
        {
            return false;
        }

        Size = laidOut;
        return true;
    }

    /// <summary>
    /// Closes the popup when a press lands outside <paramref name="node"/> and, optionally, outside its input-blocking
    /// descendants; returns whether it closed.
    /// </summary>
    public bool DismissOutside(Gui gui, LayoutNode node, bool includeChildOverlays = true)
    {
        if (!OutsidePressDue(gui))
        {
            return false;
        }

        var pointer = gui.Input.MousePosition;
        var outside = !node.ContainsScreenPoint(pointer) && !(includeChildOverlays && InChildOverlay(node, pointer));
        return CloseIf(outside);
    }

    /// <summary>
    /// Closes the popup when a press lands outside the screen-space <paramref name="area"/>; returns whether it closed.
    /// </summary>
    public bool DismissOutside(Gui gui, Rect area) =>
        OutsidePressDue(gui) && CloseIf(!area.Contains(gui.Input.MousePosition));

    bool OutsidePressDue(Gui gui)
    {
        if (gui.Pass != Pass.Pass2Render || !IsOpen || !CloseOnOutsidePress)
        {
            return false;
        }

        if (JustOpened)
        {
            JustOpened = false;
            return false;
        }

        return gui.Input.IsMouseButtonPressed(MouseButton.Left);
    }

    bool CloseIf(bool outside)
    {
        IsOpen &= !outside;
        return outside;
    }

    static bool InChildOverlay(LayoutNode node, Vector2 pointer)
    {
        foreach (var child in node.Children)
        {
            if (child.Style.BlocksInput && child.ContainsScreenPoint(pointer) || InChildOverlay(child, pointer))
            {
                return true;
            }
        }

        return false;
    }
}
