namespace Guinevere;

/// <summary>
/// Represents an interactive UI element within the graphical user interface.
/// This structure encapsulates information necessary to enable interactivity for a specific
/// visual region or shape, including rectangle or custom-defined shapes, and associates it
/// with a graphical user interface context to handle various user interactions.
/// </summary>
public readonly struct InteractableElement
{
    readonly SKPath? _shape;
    readonly Rect _rect;
    readonly Gui _gui;
    readonly string _id;
    readonly LayoutNode? _node;

    /// <summary>
    /// Represents an interactive UI element in the graphical user interface,
    /// defining a specific shape or region for user interaction and associating it
    /// with a GUI context for handling input events such as clicks, hovers, and holds.
    /// </summary>
    public InteractableElement(Rect rect, Gui gui, string? id, LayoutNode? node = null)
    {
        _rect = rect;
        _gui = gui;
        _id = id ?? $"rect_{rect.X}_{rect.Y}_{rect.W}_{rect.H}";
        _node = node;
    }

    /// <summary>
    /// Represents an interactive element within the graphical user interface (GUI),
    /// enabling interaction such as clicks, hovers, and holds on specific visual regions defined by shapes.
    /// </summary>
    public InteractableElement(Shape path, Gui gui, string? id, LayoutNode? node = null)
    {
        _shape = path.Path;
        _gui = gui;
        _id = id ?? $"shape_{path.Path.GetHashCode()}";
        _node = node;
    }

    /// <summary>
    /// Determines whether the specified interaction type is occurring on the element.
    /// </summary>
    /// <param name="mask">The type of interaction(s) to check for, specified as a combination of one or more <see cref="Interactions"/> flags.</param>
    /// <returns>
    /// True if the specified interaction(s) are occurring on the element; otherwise, false.
    /// </returns>
    public bool On(Interactions mask)
    {
        var pos = LocalPointer();

        if (!Contains(pos))
        {
            return false;
        }

        if (mask.HasFlag(Interactions.Hover) && OnHover())
        {
            return true;
        }

        if (mask.HasFlag(Interactions.Hold) && IsHeld())
        {
            return true;
        }

        return mask.HasFlag(Interactions.Click) && OnClick();
    }

    /// <summary>
    /// Determines if the mouse cursor is currently hovering over the interactive
    /// element's defined shape or boundary within the associated GUI context.
    /// </summary>
    /// <returns>
    /// True if the cursor is within the interactive region of the element; otherwise, false.
    /// </returns>
    public bool OnHover()
    {
        if (_gui.IsHoverBlocked(_node))
        {
            return false;
        }

        var position = _gui.Input.MousePosition;
        var local = LocalPointer();
        if (!Contains(local))
        {
            return false;
        }

        if (OutsideClippedAncestors(position))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Whether a point is inside the hit shape. A rectangle decides points clearly inside or outside itself with
    /// comparisons, and only asks Skia for a point on its border or for a degenerate rectangle, so no path is built
    /// for a hover test.
    /// </summary>
    bool Contains(Vector2 point)
    {
        if (_shape is { } shape)
        {
            return shape.Contains(point.X, point.Y);
        }

        if (_rect.W > 0f && _rect.H > 0f)
        {
            var side = RectSide(point);
            if (side != RectSideKind.Border)
            {
                return side == RectSideKind.Inside;
            }
        }

        using var builder = new SKPathBuilder();
        builder.AddRect(_rect);
        using var path = builder.Detach();
        return path.Contains(point.X, point.Y);
    }

    enum RectSideKind { Outside, Border, Inside }

    /// <summary>Whether a point is clearly outside, clearly inside, or on the border of a rectangle with area.</summary>
    RectSideKind RectSide(Vector2 point)
    {
        if (IsOutsideRect(point))
        {
            return RectSideKind.Outside;
        }

        return IsInsideRect(point) ? RectSideKind.Inside : RectSideKind.Border;
    }

    bool IsOutsideRect(Vector2 point) => point.X < _rect.X || point.X > _rect.X + _rect.W
        || point.Y < _rect.Y || point.Y > _rect.Y + _rect.H;

    bool IsInsideRect(Vector2 point) => point.X > _rect.X && point.X < _rect.X + _rect.W
        && point.Y > _rect.Y && point.Y < _rect.Y + _rect.H;

    /// <summary>The pointer in the hit shape's layout coordinates, through any transform on the node.</summary>
    Vector2 LocalPointer()
    {
        var position = _gui.Input.MousePosition;
        return _node is null ? position : _node.ScreenToLocal(position);
    }

    /// <summary>
    /// The hit shape is the node's full rect, which clipping does not reduce — a row straddling the
    /// bottom edge of its scroll container keeps its whole height, so the pointer just below the
    /// container still hovers it. Drawing clips to the <see cref="LayoutNodeScopeIsClipped"/> ancestor
    /// rects; input must hold the pointer against the same rects, or content scrolled past a panel's
    /// edge stays tappable on the other side of it.
    /// </summary>
    /// <remarks>
    /// Shared with event hit testing. A node that escapes ancestor clips stops the climb at
    /// whichever ancestor declared that, rather than at <see cref="_node"/> itself, so a scroll area
    /// nested inside a dialog or popup still keeps its own rows — clipped out of view — from being
    /// hoverable or clickable past its own bounds.
    /// </remarks>
    bool OutsideClippedAncestors(Vector2 position) =>
        _node is not null && Gui.IsOutsideClippedAncestors(_node, position);

    /// <summary>
    /// Determines whether the specified mouse button is currently being held down
    /// on the interactive element.
    /// </summary>
    /// <param name="button">The mouse button to check, defaulting to the left button if not specified.</param>
    /// <returns>True if the specified mouse button is being held down; otherwise, false.</returns>
    public bool OnHold(MouseButton button = MouseButton.Left)
    {
        return IsHeld(button);
    }

    /// <summary>
    /// Determines if the interactive element is currently being held by the user,
    /// and provides details about the hold interaction, such as the start and current positions.
    /// </summary>
    /// <param name="args">When the method returns true, contains details about the hold interaction.
    /// The details include the starting position of the hold and the current mouse position.</param>
    /// <returns>True if the interactive element is being held; otherwise, false.</returns>
    public bool OnHold(out HoldArgs args)
    {
        args = default;
        if (!IsHeld())
        {
            return false;
        }

        args = new HoldArgs
        {
            StartPosition = _gui.Input.PrevMousePosition,
            CurrentPosition = _gui.Input.MousePosition
        };
        return true;
    }

    /// <summary>
    /// Determines whether the element is being dragged, reporting the press origin alongside the
    /// current position so callers can apply a movement threshold before treating it as a drag.
    /// </summary>
    /// <param name="args">When the method returns true, describes the drag in progress.</param>
    /// <param name="button">The mouse button to track. Defaults to <see cref="MouseButton.Left"/>.</param>
    /// <returns>True while the element is held; otherwise, false.</returns>
    public bool OnDrag(out DragArgs args, MouseButton button = MouseButton.Left)
    {
        args = default;
        if (!IsHeld(button))
        {
            return false;
        }

        args = new DragArgs
        {
            Origin = _gui.GetPressAnchor(_id),
            CurrentPosition = _gui.Input.MousePosition,
            FrameDelta = _gui.PointerFrameDelta
        };
        return true;
    }

    /// <summary>
    /// Resolves a press into a click on the frame the button comes back up, and only when the gesture
    /// began on this element, ended over it, and never strayed further than
    /// <paramref name="dragThreshold"/> from where it began.
    /// </summary>
    /// <param name="clickCount">One for a single click, two for a double click, and so on.</param>
    /// <param name="button">The mouse button to track. Defaults to <see cref="MouseButton.Left"/>.</param>
    /// <param name="dragThreshold">
    /// How far the pointer may travel and still be a click. Past it the gesture is somebody else's.
    /// </param>
    /// <returns>True on the frame the click completed.</returns>
    /// <remarks>
    /// The counterpart to a press-edge <c>OnClick</c>. An element that is
    /// also a drag source cannot use that: the press that starts the drag is the same press that would
    /// report the click, so a drag first selects — and in an editor, where selecting rebuilds whatever
    /// the selection points at, the drop target is gone before the pointer reaches it. Poll this every
    /// frame, as with <c>OnHold</c>: it is what claims the pointer on the press.
    /// </remarks>
    public bool OnClickCompleted(out int clickCount, MouseButton button = MouseButton.Left,
        float dragThreshold = 4f)
    {
        clickCount = 0;

        var down = _gui.Input.IsMouseButtonDown(button);
        var held = IsHeld(button);

        if (down)
        {
            // Still undecided. A press that goes on to be a drag must not have reported anything yet.
            if (held)
            {
                _gui.NotePressTravel(_id);
            }

            return false;
        }

        // The button is up, so only a press of ours counts, and only a gesture that ended here without
        // travelling. The press anchor outlives the frame the pointer is given back on, so this is true
        // whichever element resolved the hold first — the row's own drag source runs before this.
        if (!_gui.HasPressAnchor(_id))
        {
            return false;
        }

        if (_gui.NotePressTravel(_id) > dragThreshold)
        {
            return false;
        }

        if (!OnHover())
        {
            return false;
        }

        clickCount = _gui.RegisterClick($"{_id}:{button}");
        return true;
    }

    /// <summary>
    /// Whether the element was clicked, reporting how many clicks landed in a row on this element so a
    /// caller can tell a single click from a double one.
    /// </summary>
    /// <param name="clickCount">One for a single click, two for a double click, and so on.</param>
    /// <param name="button">The mouse button to check.</param>
    /// <returns>True on the frame the click happened.</returns>
    public bool OnClick(out int clickCount, MouseButton button = MouseButton.Left)
    {
        clickCount = 0;
        if (!OnClick(button))
        {
            return false;
        }

        clickCount = _gui.RegisterClick($"{_id}:{button}");
        return true;
    }

    /// <summary>Whether a press this frame can start holding: the button was pressed, the pointer is over this element, and it can be captured.</summary>
    bool CanBegin(MouseButton button) =>
        _gui.Input.IsMouseButtonPressed(button) && OnHover() && _gui.TryCapturePointer(_id, button);

    bool IsHeld(MouseButton button = MouseButton.Left)
    {
        var mouseDown = _gui.Input.IsMouseButtonDown(button);
        var isDragging = _gui.GetDragState(_id);

        // Stage 1: keep going while this element still holds the pointer.
        if (isDragging && mouseDown && _gui.HoldsPointer(_id, button))
        {
            return true;
        }

        // Stage 2: release, and hand the pointer back.
        if (isDragging && !mouseDown)
        {
            _gui.SetDragState(_id, false);
            _gui.ReleasePointer(_id);
            return false;
        }

        // Stage 3: begin only on the press itself, and only if nothing else already owns the pointer.
        // Testing the button's level here instead of its edge is what used to let any element the
        // cursor happened to cross mid-drag start a drag of its own.
        if (!CanBegin(button))
        {
            return false;
        }

        if (!isDragging)
        {
            _gui.SetPressAnchor(_id, _gui.Input.MousePosition, button);
        }

        _gui.SetDragState(_id, true);
        return true;
    }

    /// <summary>
    /// Determines if the specified mouse button was clicked while the interactive element is hovered.
    /// </summary>
    /// <param name="button">The mouse button to check for the click interaction. Defaults to <see cref="MouseButton.Left"/>.</param>
    /// <returns>True if the specified mouse button was clicked and the interactive element is hovered; otherwise, false.</returns>
    public bool OnClick(MouseButton button = MouseButton.Left)
    {
        return OnHover() && _gui.Input.IsMouseButtonPressed(button);
    }
}
