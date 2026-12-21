namespace Guinevere;

sealed partial class TextEditorView
{
    /// <summary>The inlay hints of a line laid out inside it, or null when it has none or hints are off.</summary>
    InlineHintMap? HintsOfLine(int line, int length)
    {
        if (_state.Hints.Count == 0)
        {
            return null;
        }

        var start = Buffer.LineStart(line);
        var hints = _state.Hints.InRange(start, start + length);
        return hints.Length == 0 ? null : new InlineHintMap(hints, start, length);
    }

    /// <summary>Colors the semantic tokens of a line over the highlighter's colors; a token spanning lines colors only its first.</summary>
    void StyleSemanticTokens(RichText rich, int line, int length, InlineHintMap? hints)
    {
        if (_state.SemanticStore.Count == 0)
        {
            return;
        }

        var start = Buffer.LineStart(line);
        foreach (var token in _state.SemanticStore.InRange(start, start + length))
        {
            var column = token.Start - start;
            var tokenLength = Math.Min(token.Length, length - column);
            if (tokenLength > 0
                && _view.Semantic.StyleOf(_gui, _colors, token.Type, token.Modifiers) is { } style)
            {
                StyleRange(rich, hints, column, tokenLength, style);
            }
        }
    }

    /// <summary>Gives the inserted labels of a line the muted inlay style.</summary>
    void StyleHints(RichText rich, InlineHintMap? hints)
    {
        if (hints is null)
        {
            return;
        }

        var style = new TextSpanStyle { Color = _colors.Inlay, Background = _colors.InlayBackground };
        for (var i = 0; i < hints.Count; i++)
        {
            rich.Style(hints.LabelStart(i), hints.LabelLength(i), style);
        }
    }

    /// <summary>Whether a line already has a breakpoint, execution or breakpoint decoration glyph.</summary>
    bool HasBreakpointGlyph(int line) =>
        (_options.Breakpoints && _state.Breakpoints.Contains(line))
        || (_state.Decorations.Count > 0 && _state.Decorations.TryGet(line, out var decoration)
            && decoration.Kind is LineDecorationKinds.Execution or LineDecorationKinds.Breakpoint
                or LineDecorationKinds.BreakpointUnverified or LineDecorationKinds.BreakpointConditional
                or LineDecorationKinds.BreakpointDisabled);

    /// <summary>Whether the code action lightbulb is drawn on a line: the caret's line, when actions exist and no breakpoint sits there.</summary>
    bool ShowsLightbulb(int line) =>
        _state.Language.CodeActions is not null && line == Buffer.LineOf(_state.Document.Primary.Caret)
        && _state.CodeActions.Count > 0 && !HasBreakpointGlyph(line);

    /// <summary>One glyph cell: the lightbulb, or the breakpoint marker and the line's decoration.</summary>
    void DrawGlyph(Vector2 center, int line, bool breakpoints)
    {
        if (ShowsLightbulb(line))
        {
            DrawLightbulb(center);
            return;
        }

        var radius = LineHeight * BreakpointRadius;
        if (breakpoints && _state.Breakpoints.Contains(line))
        {
            _gui.DrawCircleFilled(center, radius, _colors.Breakpoint);
        }

        if (_state.Decorations.Count > 0 && _state.Decorations.TryGet(line, out var decoration))
        {
            DrawDecorationGlyph(decoration.Kind, center, radius);
        }
    }

    void DrawDecorationGlyph(string kind, Vector2 center, float radius)
    {
        switch (kind)
        {
            case LineDecorationKinds.Breakpoint:
                _gui.DrawCircleFilled(center, radius, _colors.Breakpoint);
                break;
            case LineDecorationKinds.BreakpointUnverified:
                _gui.DrawCircleFilled(center, radius, _colors.BreakpointUnverified);
                _gui.DrawCircleFilled(center, radius * 0.55f, _colors.Gutter);
                break;
            case LineDecorationKinds.BreakpointConditional:
                _gui.DrawCircleFilled(center, radius, _colors.BreakpointConditional);
                _gui.DrawCircleFilled(center, radius * 0.4f, _colors.Gutter);
                break;
            case LineDecorationKinds.BreakpointLogpoint:
                DrawDiamond(center, radius * 1.1f, _colors.BreakpointConditional);
                break;
            case LineDecorationKinds.BreakpointDisabled:
                _gui.DrawCircleFilled(center, radius, _colors.BreakpointDisabled);
                break;
            case LineDecorationKinds.Execution:
                DrawExecutionArrow(center, radius);
                break;
            case LineDecorationKinds.Error:
                _gui.DrawRect(new Rect(center.X - radius * 0.8f, center.Y - radius * 0.8f, radius * 1.6f, radius * 1.6f),
                    _colors.Error, 2f);
                break;
            case LineDecorationKinds.Warning:
                _gui.DrawTriangleFilled(center + new Vector2(0, -radius), center + new Vector2(-radius, radius * 0.8f),
                    center + new Vector2(radius, radius * 0.8f), _colors.Warning);
                break;
        }
    }

    /// <summary>A filled diamond, the mark of a logpoint.</summary>
    void DrawDiamond(Vector2 center, float radius, Color color)
    {
        var top = center + new Vector2(0, -radius);
        var bottom = center + new Vector2(0, radius);
        // The halves overlap by a pixel so no seam shows where they meet.
        _gui.DrawTriangleFilled(top, center + new Vector2(-radius, 0.5f), center + new Vector2(radius, 0.5f), color);
        _gui.DrawTriangleFilled(bottom, center + new Vector2(-radius, -0.5f), center + new Vector2(radius, -0.5f), color);
    }

    /// <summary>A right-pointing arrow with a stem, the debugger's current line.</summary>
    void DrawExecutionArrow(Vector2 center, float radius)
    {
        _gui.DrawRect(new Rect(center.X - radius * 1.1f, center.Y - radius * 0.4f, radius * 1.0f, radius * 0.8f),
            _colors.Execution);
        _gui.DrawTriangleFilled(center + new Vector2(-radius * 0.2f, -radius), center + new Vector2(-radius * 0.2f, radius),
            center + new Vector2(radius * 1.1f, 0), _colors.Execution);
    }

    /// <summary>A bulb: a disc over a small base.</summary>
    void DrawLightbulb(Vector2 center)
    {
        var radius = LineHeight * BreakpointRadius;
        _gui.DrawCircleFilled(center + new Vector2(0, -radius * 0.2f), radius * 0.85f, _colors.CodeAction);
        _gui.DrawRect(new Rect(center.X - radius * 0.35f, center.Y + radius * 0.5f, radius * 0.7f, radius * 0.4f),
            _colors.CodeAction, 1f);
    }

    /// <summary>Tints a whole row for a decoration: its own background, or the execution line's.</summary>
    void DrawLineDecoration(int row, int line)
    {
        if (_state.Decorations.TryGet(line, out var decoration)
            && (decoration.Background ?? (decoration.Kind == LineDecorationKinds.Execution ? _colors.ExecutionLine
                : null)) is { } color)
        {
            _gui.DrawRect(new Rect(Inner.X, RowY(row), Inner.W, LineHeight), color);
        }
    }

    /// <summary>Boxes behind the other occurrences of the symbol at the caret.</summary>
    void DrawDocumentHighlights(int first, int count)
    {
        if (_state.DocumentHighlights.Count == 0)
        {
            return;
        }

        foreach (var highlight in _state.DocumentHighlights)
        {
            var color = highlight.Kind switch
            {
                DocumentHighlightKind.Read => _colors.HighlightRead,
                DocumentHighlightKind.Write => _colors.HighlightWrite,
                _ => _colors.HighlightText,
            };
            ForRangeOnRows(highlight.Start, highlight.Start + highlight.Length, first, count, false,
                rect => _gui.DrawRect(rect, color, 2f));
        }
    }

    /// <summary>Underlines the word a Ctrl+click would navigate from.</summary>
    void DrawLink(int first, int count)
    {
        if (_view.Link is { } link)
        {
            ForRangeOnRows(link.Start, link.End, first, count, false,
                rect => _gui.DrawRect(new Rect(rect.X, rect.Y + rect.H - 2f, rect.W, 1f), _colors.Link));
        }
    }

    /// <summary>The word under the pointer while only Ctrl is held and a host handles navigation, or null.</summary>
    (int Start, int End)? LinkAt(Vector2 point)
    {
        if (!_state.HandlesNavigation || KeyChord.Held(_gui.Input) != KeyModifiers.Control
            || point.X < TextLeft - TextPadding || point.X >= Right - ScrollbarWidth)
        {
            return null;
        }

        var (start, end) = TextNavigation.WordAt(Buffer, OffsetAt(point));
        return end > start ? (start, end) : null;
    }

    /// <summary>A Ctrl+click that a host handles as a request for the definition at the pointer.</summary>
    bool PressLink(int offset, int clicks)
    {
        if (clicks != 1 || !_state.HandlesNavigation || KeyChord.Held(_gui.Input) != KeyModifiers.Control)
        {
            return false;
        }

        _state.RequestNavigation(NavigationKind.Definition, offset);
        return true;
    }
}
