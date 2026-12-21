namespace Guinevere;

sealed partial class TextEditorView
{
    const float DocumentationWidth = 320f;

    /// <summary>Fixes which language popups exist this frame, so both passes build the same nodes.</summary>
    void CaptureLanguageOverlays()
    {
        var help = _state.IsFocused ? _state.SignatureHelp : null;
        _view.Signature = (help, help?.ActiveSignature ?? 0, help?.ActiveParameter ?? 0);
        _view.Actions = _state.IsFocused && _state.IsCodeActionMenuOpen && _state.CodeActions.Count > 0
            ? _state.CodeActions
            : null;
        _view.ActionSelected = _state.CodeActionSelected;
        _view.Rename = _state.Rename;
    }

    /// <summary>The documentation of the selected completion, in a box beside the list, on the side with room.</summary>
    void BuildCompletionDocs()
    {
        var text = _view.CompletionDoc;
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var bounds = _completionBounds;
        var right = bounds.X + bounds.W + PopupPadding;
        var x = right + DocumentationWidth <= Inner.W ? right : Math.Max(0f, bounds.X - DocumentationWidth - PopupPadding);
        MarkdownPopup($"{_node.Id}/completion-docs", text, new Vector2(x, bounds.Y), DocumentationWidth, ZIndex + 1);
    }

    /// <summary>
    /// The signature help above the caret, or below it when the caret is near the top: the signature with the
    /// active parameter emphasized, and the documentation of that parameter or else of the signature.
    /// </summary>
    void BuildSignatureHelp()
    {
        var (session, index, parameter) = _view.Signature;
        if (session is null || index >= session.Signatures.Count)
        {
            return;
        }

        var signature = session.Signatures[index];
        var label = Layout(SignatureLabel(session, signature, index, parameter));
        var width = Math.Clamp(label.Width + PopupPadding * 4f, 160f, Math.Max(160f, Inner.W - 8f));
        var caret = _view.CaretRect;
        var above = caret.Y >= LineHeight * 3f;
        var host = _gui.Node(width, above ? caret.Y : Math.Max(0f, Inner.H - caret.Y - caret.H),
                $"{_node.Id}/signature-host")
            .Absolute(Math.Clamp(caret.X - PopupPadding * 2f, 0f, Math.Max(0f, Inner.W - width)),
                above ? 0f : caret.Y + caret.H)
            .Direction(Axis.Vertical).AlignContentY(above ? 1f : 0f).HitTestVisible(false);
        using (host.Enter())
        {
            _gui.SetZIndex(ZIndex + 1);
            _gui.SetEscapesAncestorClips();
            var popup = _gui.Node(width, -1f, $"{_node.Id}/signature").Direction(Axis.Vertical)
                .Padding(PopupPadding * 2f).HitTestVisible(false);
            using (popup.Enter())
            {
                if (_gui.Pass == Pass.Pass2Render)
                {
                    DrawPopupFrame(popup.Rect);
                }

                DrawSignatureText(label, signature, parameter);
            }
        }
    }

    void DrawSignatureText(TextLayout label, SignatureInfo signature, int parameter)
    {
        var line = _gui.Node(label.Width, label.Height, $"{_node.Id}/signature-label");
        if (_gui.Pass == Pass.Pass2Render)
        {
            using (line.Enter())
            {
                _gui.DrawTextLayout(label, new Vector2(line.Rect.X, line.Rect.Y), _colors.Text);
            }
        }

        var docs = parameter >= 0 && parameter < signature.Parameters.Count
            && signature.Parameters[parameter].Documentation is { Length: > 0 } parameterDocs
                ? parameterDocs
                : signature.Documentation;
        if (!string.IsNullOrWhiteSpace(docs))
        {
            _gui.Markdown(docs, style: new MarkdownStyle
            {
                FontSize = _size * 0.95f,
                Text = _colors.Text,
                CodeFont = _font,
                Syntax = _colors.ToSyntaxTheme(),
            });
        }
    }

    RichText SignatureLabel(SignatureHelpSession session, SignatureInfo signature, int index, int parameter)
    {
        var rich = new RichText(signature.Label);
        if (parameter >= 0 && parameter < signature.Parameters.Count)
        {
            var (start, length, _) = signature.Parameters[parameter];
            if (start >= 0 && length > 0 && start + length <= signature.Label.Length)
            {
                rich.Style(start, length, new TextSpanStyle
                {
                    Color = _colors.SignatureActive,
                    Weight = 700,
                    Decoration = TextDecoration.Underline,
                });
            }
        }

        return session.Signatures.Count > 1
            ? rich.Append($"  {index + 1}/{session.Signatures.Count}", TextSpanStyle.Colored(_colors.LineNumber))
            : rich;
    }

    /// <summary>The list of code actions under the caret; a click chooses one.</summary>
    void BuildCodeActions()
    {
        if (_view.Actions is not { } actions)
        {
            return;
        }

        var rows = Math.Min(actions.Count, CompletionRows);
        var width = actions.Take(50).Max(action => Layout(ActionLabel(action)).Width) + PopupPadding * 4f;
        var height = rows * LineHeight + PopupPadding * 2f;
        var caret = _view.CaretRect;
        var y = caret.Y + caret.H + height > Inner.H && caret.Y > height ? caret.Y - height : caret.Y + caret.H;
        var popup = _gui.Node(width, height, $"{_node.Id}/actions")
            .Absolute(Math.Max(0f, caret.X - PopupPadding * 2f), y);
        popup.BlockInput();
        using (popup.Enter())
        {
            _gui.SetZIndex(ZIndex);
            _gui.SetEscapesAncestorClips();
            if (_gui.Pass != Pass.Pass2Render)
            {
                return;
            }

            var rect = popup.Rect;
            var first = DrawListRows(rect, actions.Count, rows, _view.ActionSelected,
                index => ActionLabel(actions[index]));
            if (_gui.GetInteractable(popup).OnClick())
            {
                _state.ChooseCodeAction(first + (int)((_gui.LocalMousePosition.Y - rect.Y - PopupPadding) / LineHeight));
                _gui.RequestFocus(_node.Id);
            }
        }
    }

    RichText ActionLabel(CodeActionItem action) => new(action.IsPreferred ? "★ " + action.Title : action.Title);

    /// <summary>
    /// The rename box over the name being renamed, a text field that takes focus once. Enter confirms, Escape
    /// cancels, and losing focus cancels too.
    /// </summary>
    void BuildRename()
    {
        if (_view.Rename is not { } session || CaretRect(session.Start) is not { } start)
        {
            if (_view.Rename is not null && _gui.Pass == Pass.Pass2Render)
            {
                _state.CancelRename();
            }

            return;
        }

        var width = Math.Min(Inner.W, Math.Max(DigitWidth * 12f, DigitWidth * (session.Length + 4)) + PopupPadding * 4f);
        var field = _gui.Node(width, LineHeight + PopupPadding * 2f, $"{_node.Id}/rename/{session.Id}")
            .Absolute(Math.Max(0f, start.X - Inner.X - PopupPadding), start.Y - Inner.Y - PopupPadding)
            .Padding(PopupPadding, PopupPadding * 2f);
        field.BlockInput();
        using (field.Enter())
        {
            _gui.SetZIndex(ZIndex);
            _gui.SetEscapesAncestorClips();
            var edit = TextEditor.State(_gui, field.Id, session.Placeholder);
            if (_gui.Pass == Pass.Pass2Render)
            {
                var rect = field.Rect;
                _gui.DrawRect(new Rect(rect.X - 1, rect.Y - 1, rect.W + 2, rect.H + 2), _colors.PopupBorder, 4f);
                TextEditor.Process(_gui, edit, _gui.GetInteractable(field), _size);
                FocusRename(session, edit);
                DrawFindField(field, edit);
            }
        }
    }

    /// <summary>Gives a new rename box focus once, then confirms or cancels it by key or by losing focus.</summary>
    void FocusRename(RenameSession session, TextEditState edit)
    {
        if (_view.RenameFocusedFor != session.Id)
        {
            _view.RenameFocusedFor = session.Id;
            _view.RenameHadFocus = false;
            _gui.RequestFocus(FocusReason.Keyboard);
            return;
        }

        if (!_gui.HasFocus())
        {
            if (_view.RenameHadFocus)
            {
                _state.CancelRename();
            }

            return;
        }

        _view.RenameHadFocus = true;
        var input = _gui.Input;
        if (input.IsKeyPressed(KeyboardKey.Enter) || input.IsKeyPressed(KeyboardKey.KeyPadEnter))
        {
            _state.CommitRename(edit.Text);
            _gui.RequestFocus(_node.Id);
        }
        else if (input.IsKeyPressed(KeyboardKey.Escape))
        {
            _state.CancelRename();
            _gui.RequestFocus(_node.Id);
        }
    }
}
