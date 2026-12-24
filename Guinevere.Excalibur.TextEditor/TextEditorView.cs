namespace Guinevere;

/// <summary>
/// One frame of a text editor: metrics, the visible rows, input and drawing. Built fresh every pass from the
/// persistent <see cref="TextEditorState"/>.
/// </summary>
sealed partial class TextEditorView
{
    const float TextPadding = 6f;
    const float ScrollbarWidth = 10f;
    const int TokenBudget = 4_096;

    readonly Gui _gui;
    readonly TextEditorState _state;
    readonly TextEditorOptions _options;
    readonly TextEditorColors _colors;
    readonly LayoutNode _node;
    readonly TextEditorViewState _view;
    readonly List<SyntaxToken> _tokens = [];
    readonly Dictionary<int, EditorLineLayout> _lineLayouts = [];
    TextLayoutOptions _layoutOptions = new();
    TextLayoutOptions? _wrapOptions;
    Font _font = null!;
    float _size;
    int _tokenBudget = TokenBudget;
    int _layoutsVersion = -1;
    int _overlayVersion = -1;
    Rect _completionBounds;

    internal TextEditorView(Gui gui, TextEditorState state, TextEditorOptions options, LayoutNode node)
    {
        _gui = gui;
        _state = state;
        _options = options;
        _node = node;
        _view = state.View;
        _colors = _view.ColorsFor(gui);
    }

    ITextBuffer Buffer => _state.Document.Buffer;

    /// <summary>Height of every row.</summary>
    internal float LineHeight { get; private set; }

    /// <summary>Width of a digit, for the gutter.</summary>
    float DigitWidth { get; set; }

    /// <summary>Width of the gutter: its breakpoint, line-number and fold columns together.</summary>
    internal float GutterWidth { get; private set; }

    /// <summary>The editor's content box; the build pass runs before the layout, so it uses the last frame's.</summary>
    Rect Inner => _gui.Pass == Pass.Pass1Build ? _view.Inner : _node.InnerRect;

    float Right => Inner.X + Inner.W;

    float Bottom => Inner.Y + Inner.H;

    /// <summary>Left edge of column zero before horizontal scrolling.</summary>
    float TextLeft => Inner.X + GutterWidth + TextPadding;

    /// <summary>Width the text can use, left of the scrollbar.</summary>
    float TextWidth => Math.Max(0f, Inner.W - GutterWidth - TextPadding - BarWidth);

    /// <summary>Room for a scrollbar, which a host that scrolls does not need.</summary>
    float BarWidth => _options.HostScrolls ? 0f : ScrollbarWidth;

    int RowCount => _state.Folds.RowCount(Buffer.LineCount);

    EditorRows Rows => _view.Rows;

    float MaxScrollY => Math.Max(0f, _options.HostScrolls
        ? Rows.Total * LineHeight - Inner.H : (Rows.Total - 1) * LineHeight);

    float MaxScrollX => _view.WidestLine <= TextWidth ? 0f : _view.WidestLine + DigitWidth * 2f - TextWidth;

    /// <summary>Height the text can use, above the horizontal scrollbar when there is one.</summary>
    float ViewHeight => MaxScrollX > 0f ? Math.Max(LineHeight, Inner.H - BarWidth) : Inner.H;

    internal void Frame()
    {
        _gui.RegisterFocusable(claimsArrowKeys: true);
        _gui.Focus.RegisterTextInput(_node.Id);
        _gui.Focus.SetClaimsTab(_node.Id, true);
        _state.Clipboard ??= _gui.Platform.TryGet<IClipboard>(out var clipboard) ? clipboard : null;
        _state.Tokens.Use(_state.Language.Highlighter);
        Measure();
        if (_gui.Pass == Pass.Pass1Build)
        {
            CaptureOverlays();
        }
        else if (_gui.Pass == Pass.Pass2Render)
        {
            if (_view.Inner != _node.InnerRect)
            {
                _view.Inner = _node.InnerRect;
                _gui.RequestFrame();
            }

            _gui.ClipContent();
            HandleInput();
            UpdateRows();
            ReportVisibleLines();
            _state.Update(_gui.Clock.Elapsed);
            if (_state.IsWaitingForProviders)
            {
                _gui.RequestFrameIn(0.05);
            }

            Reveal();
            Draw();
        }

        BuildOverlays();
    }

    internal void Measure()
    {
        var scope = _gui.CurrentNodeScope;
        _size = _options.FontSize > 0f ? _options.FontSize : scope.Get<LayoutNodeScopeTextSize>().Value;
        _font = _options.Font ?? _gui.Fonts.ResolveRole(FontRole.Code) ?? scope.Get<LayoutNodeScopeTextFont>().Value;
        _layoutOptions = new TextLayoutOptions
        {
            WrapMode = TextWrapMode.None,
            LineHeight = _options.LineHeight,
            TabSize = _state.Settings.TabSize,
        };
        var digits = Layout(new RichText("0"));
        LineHeight = Math.Max(1f, digits.Height);
        DigitWidth = digits.Width;
        ResolveGutter();
        _state.PageRows = Math.Max(1, (int)(Inner.H / LineHeight));
        if (_gui.Pass == Pass.Pass2Render)
        {
            UpdateRows();
        }
    }

    TextLayout Layout(RichText text) => _gui.LayoutText(text, 0, _size, _font, _layoutOptions);


    /// <summary>
    /// The layout of a line with its syntax colors, or a plain layout while the highlighter is still catching up
    /// within its per-frame budget. Very long ASCII lines use sparse geometry without syntax styling.
    /// </summary>
    internal EditorLineLayout LineLayout(int line)
    {
        if (_layoutsVersion != _state.Document.Version || _overlayVersion != _state.OverlayVersion)
        {
            _lineLayouts.Clear();
            _layoutsVersion = _state.Document.Version;
            _overlayVersion = _state.OverlayVersion;
        }

        if (_lineLayouts.TryGetValue(line, out var cached))
        {
            return cached;
        }

        var layout = LargeLine(line) ?? StyledLine(line);
        _lineLayouts[line] = layout;
        return layout;
    }

    EditorLineLayout? LargeLine(int line)
    {
        if (Buffer.LineLength(line) > EditorLineCache.LongLineThreshold
            && _gui.TextShaper == BasicTextShaper.Instance
            && _view.Lines.Get(Buffer, line, new FontKey(_font, _size * _gui.FontScale),
                _layoutOptions.TabSize, LineHeight) is { } large)
        {
            return new EditorLineLayout(large);
        }

        return null;
    }

    EditorLineLayout StyledLine(int line)
    {
        var text = Buffer.Line(line);
        var hints = HintsOfLine(line, text.Length);
        var rich = LineText(text, hints);
        StyleLine(rich, text, line, hints);
        StyleSemanticTokens(rich, line, text.Length, hints);
        StyleHints(rich, hints);
        var layout = new EditorLineLayout(LayoutLine(rich, text.Length), hints);
        if (Rows.Wraps && Rows.Correct(line, layout.Rows))
        {
            _gui.RequestFrame();
        }

        return layout;
    }

    void StyleLine(RichText rich, string text, int line, InlineHintMap? hints)
    {
        _tokens.Clear();
        if (_state.Tokens.TryTokenize(Buffer, line, ref _tokenBudget, _tokens))
        {
            foreach (var token in _tokens)
            {
                if (token.Length > 0 && token.Start + token.Length <= text.Length
                    && _colors.StyleOf(token.Kind) is { } style)
                {
                    StyleRange(rich, hints, token.Start, token.Length, style);
                }
            }
        }
        else
        {
            _gui.RequestFrame();
        }
    }

    /// <summary>Styles a range of source columns, which spans any hint label inside it.</summary>
    static void StyleRange(RichText rich, InlineHintMap? hints, int start, int length, TextSpanStyle style)
    {
        var from = hints?.ToLayout(start, true) ?? start;
        var to = hints?.ToLayout(start + length, false) ?? start + length;
        if (to > from)
        {
            rich.Style(from, to - from, style);
        }
    }

    /// <summary>The offset under a point relative to the node's coordinate space, clamped to the text.</summary>
    internal int OffsetAt(Vector2 point)
    {
        var row = RowAt(point.Y);
        if (row < 0)
        {
            return 0;
        }

        if (row >= RowCount)
        {
            return Buffer.Length;
        }

        var line = _state.Folds.LineOfRow(row);
        var layout = LineLayout(line);
        var column = layout.OffsetAt(new Vector2(point.X - TextLeft + _state.ScrollX,
            Math.Max(0f, point.Y - RowY(row))));
        return Buffer.LineStart(line) + Math.Min(column, Buffer.LineLength(line));
    }

    /// <summary>The caret rectangle of an offset on screen, or null when its line is folded away.</summary>
    internal Rect? CaretRect(int offset)
    {
        var line = Buffer.LineOf(offset);
        if (_state.Folds.IsHidden(line))
        {
            return null;
        }

        var row = _state.Folds.RowOfLine(line);
        var top = RowY(row);
        if (top + Rows.Height(row) * LineHeight < Inner.Y || top > Bottom)
        {
            return null;
        }

        var caret = LineLayout(line).CaretBounds(offset - Buffer.LineStart(line));
        return new Rect(TextLeft - _state.ScrollX + caret.X, top + caret.Y, 2f, LineHeight);
    }

    /// <summary>Scrolls the primary caret into view after a command moved it, unfolding a region hiding it.</summary>
    void Reveal()
    {
        if (_state.RevealCaret)
        {
            _state.RevealCaret = false;
            var caret = _state.Document.Primary.Caret;
            var line = Buffer.LineOf(caret);
            if (_state.Folds.Reveal(line))
            {
                UpdateRows();
            }

            RevealRow(Rows.Top(_state.Folds.RowOfLine(line)) * LineHeight
                + LineLayout(line).CaretBounds(caret - Buffer.LineStart(line)).Y);
            if (CaretRect(caret) is { } rect)
            {
                var x = rect.X - TextLeft + _state.ScrollX;
                if (x < _state.ScrollX)
                {
                    _state.ScrollX = Math.Max(0f, x - DigitWidth * 4f);
                }
                else if (x > _state.ScrollX + TextWidth - DigitWidth)
                {
                    _state.ScrollX = x - TextWidth + DigitWidth * 4f;
                }
            }

            if (_state.ScrollX > 0f)
            {
                _view.WidestLine = Math.Max(_view.WidestLine, _state.ScrollX + TextWidth - DigitWidth * 2f);
            }
        }

        if (!_options.HostScrolls)
        {
            _state.ScrollY = Math.Clamp(_state.ScrollY, 0f, MaxScrollY);
        }

        _state.ScrollX = Math.Clamp(_state.ScrollX, 0f, MaxScrollX);
    }

    /// <summary>Scrolls a row at <paramref name="top"/> into view, to the middle of the view when it was off screen and centering was asked for.</summary>
    void RevealRow(float top)
    {
        var offscreen = top < _state.ScrollY || top + LineHeight > _state.ScrollY + ViewHeight;
        if (_state.CenterCaret && offscreen)
        {
            _state.ScrollY = Math.Clamp(top - (Inner.H - LineHeight) * 0.5f, 0f, MaxScrollY);
        }
        else if (top < _state.ScrollY)
        {
            _state.ScrollY = top;
        }
        else if (top + LineHeight > _state.ScrollY + ViewHeight)
        {
            _state.ScrollY = top + LineHeight - ViewHeight;
        }

        _state.CenterCaret = false;
    }

    /// <summary>Tells the state which lines are drawn, so it can ask for inlay hints of them.</summary>
    void ReportVisibleLines()
    {
        var (first, count) = VisibleRows();
        if (_state.Language.InlayHints is not null && count > 0)
        {
            _state.VisibleLines = (_state.Folds.LineOfRow(first), _state.Folds.LineOfRow(first + count - 1));
        }
    }
}
