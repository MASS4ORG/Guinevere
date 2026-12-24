namespace Guinevere;

sealed partial class TextEditorView
{
    const float BlinkInterval = 0.5f;
    const double HoverDelay = 0.5;
    const float WheelLines = 3f;

    void HandleInput()
    {
        var input = _gui.Input;
        var interactable = _gui.GetInteractable(_node);
        var hovered = interactable.OnHover();
        if (interactable.OnClick(out var clicks))
        {
            _gui.RequestFocus(FocusReason.Mouse);
            Press(_gui.LocalMousePosition, clicks);
        }
        else if (interactable.OnClick(MouseButton.Right))
        {
            PressGutterContext(_gui.LocalMousePosition);
            PressDiagnosticContext(_gui.LocalMousePosition);
        }

        _state.IsFocused = _gui.HasFocus();
        if (hovered)
        {
            Wheel(input);
            TrackHover();
            _view.Link = LinkAt(_gui.LocalMousePosition);
        }
        else
        {
            _view.PointerAt = new Vector2(float.NaN);
            _view.Link = null;
        }

        Drag(input);
        if (!_state.IsFocused)
        {
            return;
        }

        var before = (_state.Document.Version, _state.Document.Primary);
        Keyboard(input);
        Typing(input);
        Blink(before != (_state.Document.Version, _state.Document.Primary));
    }

    void Wheel(IInputHandler input)
    {
        var delta = input.MouseWheelDelta;
        if (delta == 0f)
        {
            return;
        }

        var shift = input.IsKeyDown(KeyboardKey.LeftShift) || input.IsKeyDown(KeyboardKey.RightShift);
        if (shift)
        {
            _state.ScrollX -= delta * DigitWidth * WheelLines * 2f;
        }
        else if (!_options.HostScrolls)
        {
            _state.ScrollY -= delta * LineHeight * WheelLines;
        }

        _state.ClearHover();
    }

    /// <summary>A press: on the gutter it toggles breakpoints and folds or selects lines, on the scrollbar it grabs the thumb.</summary>
    void Press(Vector2 point, int clicks)
    {
        EndSelectionDrag();
        if (!_options.HostScrolls && point.X >= Right - ScrollbarWidth)
        {
            var thumb = ThumbRect();
            _view.ThumbGrab = point.Y >= thumb.Y && point.Y <= thumb.Y + thumb.H ? point.Y - thumb.Y : thumb.H * 0.5f;
            DragThumb(point.Y);
            return;
        }

        if (!_options.HostScrolls && MaxScrollX > 0f && point.Y >= Bottom - ScrollbarWidth && point.X >= Inner.X + GutterWidth)
        {
            var thumb = HorizontalThumbRect();
            _view.ThumbGrabX = point.X >= thumb.X && point.X <= thumb.X + thumb.W ? point.X - thumb.X : thumb.W * 0.5f;
            DragHorizontalThumb(point.X);
            return;
        }

        _state.CloseCompletion();
        _state.CloseCodeActionMenu();
        _state.CancelRename();
        var document = _state.Document;
        var offset = OffsetAt(point);
        if (point.X < Inner.X + GutterWidth)
        {
            PressGutter(point, offset);
            return;
        }

        if (PressLink(offset, clicks))
        {
            return;
        }

        SelectAt(point, offset, clicks);
        document.BreakUndoGroup();
        RestartBlink();
    }

    /// <summary>A right press on a diagnostic moves the caret there and lists the code actions that fix it.</summary>
    void PressDiagnosticContext(Vector2 point)
    {
        var offset = OffsetAt(point);
        if (point.X < Inner.X + GutterWidth || !_state.Diagnostics.Any(diagnostic =>
                offset >= diagnostic.Start && offset <= diagnostic.Start + diagnostic.Length))
        {
            return;
        }

        _gui.RequestFocus(FocusReason.Mouse);
        _state.CloseCompletion();
        _state.CloseCodeActionMenu();
        _state.CancelRename();
        var document = _state.Document;
        if (offset < document.Primary.Start || offset > document.Primary.Start + document.Primary.Length)
        {
            document.SetSelections([TextSelection.At(offset)]);
        }

        document.BreakUndoGroup();
        RestartBlink();
        _state.OpenCodeActionMenu();
    }

    /// <summary>Extends the selection or moves the thumb while the button stays down, scrolling at the edges.</summary>
    void Drag(IInputHandler input)
    {
        if (!input.IsMouseButtonDown(MouseButton.Left))
        {
            EndSelectionDrag();
            _view.ThumbGrab = null;
            _view.ThumbGrabX = null;
            return;
        }

        var point = _gui.LocalMousePosition;
        if (_view.ThumbGrab is not null)
        {
            DragThumb(point.Y);
            return;
        }

        if (_view.ThumbGrabX is not null)
        {
            DragHorizontalThumb(point.X);
            return;
        }

        if (!_view.Selecting)
        {
            return;
        }

        if (_view.BoxAnchor is { } anchor)
        {
            DragBoxSelection(point, anchor);
        }
        else
        {
            DragTextSelection(point);
        }

        _gui.RequestFrame();
    }

    void DragThumb(float y)
    {
        var thumb = ThumbRect();
        var travel = Math.Max(1f, Inner.H - thumb.H);
        var top = Math.Clamp(y - (_view.ThumbGrab ?? 0f) - Inner.Y, 0f, travel);
        _state.ScrollY = top / travel * MaxScrollY;
    }

    void DragHorizontalThumb(float x)
    {
        var thumb = HorizontalThumbRect();
        var travel = Math.Max(1f, HorizontalTrack - thumb.W);
        var left = Math.Clamp(x - (_view.ThumbGrabX ?? 0f) - Inner.X - GutterWidth, 0f, travel);
        _state.ScrollX = left / travel * MaxScrollX;
    }

    /// <summary>Runs the command bound to each key pressed this frame; an open completion list takes keys first.</summary>
    void Keyboard(IInputHandler input)
    {
        var modifiers = KeyChord.Held(input);
        if (modifiers == KeyModifiers.None && OverlayKeys(input))
        {
            return;
        }

        foreach (var key in _state.Keymap.Bindings.Keys.Select(static chord => chord.Key).Distinct())
        {
            if (input.IsKeyPressed(key) && _state.Keymap.CommandFor(new KeyChord(key, modifiers)) is { } command)
            {
                _state.Execute(command);
                if (command is "find" or "replace")
                {
                    _view.FocusFind = true;
                }
            }
        }
    }

    /// <summary>Gives keys to an open completion list, code action list or multi-signature help, in that order.</summary>
    bool OverlayKeys(IInputHandler input) =>
        (_state.Completion is not null && CompletionKeys(input))
        || (_state.IsCodeActionMenuOpen && ActionMenuKeys(input))
        || (_state.SignatureHelp is { Signatures.Count: > 1 } && SignatureKeys(input));

    bool ActionMenuKeys(IInputHandler input)
    {
        var command = input.IsKeyPressed(KeyboardKey.Down) ? "nextCodeAction"
            : input.IsKeyPressed(KeyboardKey.Up) ? "previousCodeAction"
            : input.IsKeyPressed(KeyboardKey.Enter) || input.IsKeyPressed(KeyboardKey.Tab) ? "acceptCodeAction"
            : input.IsKeyPressed(KeyboardKey.Escape) ? "cancel"
            : null;
        return command is not null && _state.Execute(command);
    }

    bool SignatureKeys(IInputHandler input)
    {
        var command = input.IsKeyPressed(KeyboardKey.Down) ? "nextSignature"
            : input.IsKeyPressed(KeyboardKey.Up) ? "previousSignature"
            : null;
        return command is not null && _state.Execute(command);
    }

    bool CompletionKeys(IInputHandler input)
    {
        var command = input.IsKeyPressed(KeyboardKey.Down) ? "nextSuggestion"
            : input.IsKeyPressed(KeyboardKey.Up) ? "previousSuggestion"
            : input.IsKeyPressed(KeyboardKey.Enter) || input.IsKeyPressed(KeyboardKey.Tab) ? "acceptSuggestion"
            : input.IsKeyPressed(KeyboardKey.Escape) ? "cancel"
            : null;
        return command is not null && _state.Execute(command);
    }

    /// <summary>Types committed characters; control characters come through key commands instead.</summary>
    void Typing(IInputHandler input)
    {
        var modifiers = KeyChord.Held(input);
        if ((modifiers & KeyModifiers.Control) != 0 && (modifiers & KeyModifiers.Alt) == 0)
        {
            return;
        }

        var typed = input.GetTypedCharacters();
        if (string.IsNullOrEmpty(typed))
        {
            return;
        }

        var text = new string([.. typed.Where(static c => c >= ' ' && c != '\x7f')]);
        if (text.Length > 0)
        {
            _state.Type(text);
        }
    }

    void Blink(bool moved)
    {
        if (moved)
        {
            RestartBlink();
            return;
        }

        _view.BlinkTimer += _gui.Clock.DeltaTime;
        if (_view.BlinkTimer >= BlinkInterval)
        {
            _view.BlinkTimer = 0;
            _view.CaretVisible = !_view.CaretVisible;
        }

        _gui.RequestFrameIn(BlinkInterval - _view.BlinkTimer);
    }

    void RestartBlink()
    {
        _view.BlinkTimer = 0;
        _view.CaretVisible = true;
    }

    /// <summary>Asks for hover information once the pointer has rested over text.</summary>
    void TrackHover()
    {
        var point = _gui.LocalMousePosition;
        var now = _gui.Clock.Elapsed;
        if (Vector2.DistanceSquared(point, _view.PointerAt) > 4f || float.IsNaN(_view.PointerAt.X))
        {
            _view.PointerAt = point;
            _view.PointerMovedAt = now;
            _state.ClearHover();
            return;
        }

        if (now - _view.PointerMovedAt < HoverDelay)
        {
            _gui.RequestFrameIn(HoverDelay - (now - _view.PointerMovedAt));
            return;
        }

        if (point.X >= TextLeft - TextPadding && point.X < Right - BarWidth)
        {
            _state.RequestHover(OffsetAt(point));
        }
    }

    /// <summary>The thumb of the vertical scrollbar.</summary>
    Rect ThumbRect()
    {
        var content = MaxScrollY + Inner.H;
        var height = Math.Clamp(Inner.H * Inner.H / Math.Max(content, 1f), 20f, Inner.H);
        var top = MaxScrollY <= 0f ? 0f : _state.ScrollY / MaxScrollY * (Inner.H - height);
        return new Rect(Right - ScrollbarWidth, Inner.Y + top, ScrollbarWidth, height);
    }

    /// <summary>Width the horizontal thumb travels in, between the gutter and the vertical scrollbar.</summary>
    float HorizontalTrack => Math.Max(1f, Inner.W - GutterWidth - ScrollbarWidth);

    /// <summary>The thumb of the horizontal scrollbar, over the bottom edge of the text.</summary>
    Rect HorizontalThumbRect()
    {
        var content = Math.Max(1f, MaxScrollX + TextWidth);
        var width = Math.Clamp(HorizontalTrack * TextWidth / content, Math.Min(20f, HorizontalTrack), HorizontalTrack);
        var left = MaxScrollX <= 0f ? 0f : _state.ScrollX / MaxScrollX * (HorizontalTrack - width);
        return new Rect(Inner.X + GutterWidth + left, Bottom - ScrollbarWidth, width, ScrollbarWidth);
    }
}
