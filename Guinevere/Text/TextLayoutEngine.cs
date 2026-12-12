namespace Guinevere;

/// <summary>Fonts and constraints a text block is laid out with; compares by value so it can key the cache.</summary>
/// <param name="Content">The styled source.</param>
/// <param name="Font">Inherited font at its display-scaled size.</param>
/// <param name="Emoji">Last-resort fallback font.</param>
/// <param name="Widget">Icon font consulted during fallback.</param>
/// <param name="Scale">Display scale applied to logical sizes in span styles.</param>
/// <param name="MaxWidth">Wrap width, or zero or less for none.</param>
/// <param name="Options">Wrapping and truncation options.</param>
/// <param name="Alignment">Horizontal placement of each line.</param>
/// <param name="FontsVersion">Font registry version, so registering faces relayouts styled spans.</param>
/// <param name="Shaper">Turns font runs into glyphs.</param>
readonly record struct TextLayoutRequest(TextLayoutContent Content, FontKey Font, FontKey Emoji, FontKey Widget,
    float Scale, float MaxWidth, TextLayoutOptions Options, TextAlignment Alignment, int FontsVersion,
    ITextShaper Shaper)
{
    internal long Weight => Content.Weight + Options.TabStops.Count * 2L + Font.Weight + Emoji.Weight + Widget.Weight;
}

/// <summary>
/// Builds a <see cref="TextLayout"/> from styled content: font selection, shaping, spacing, wrapping, tabs,
/// indents, justification and runs.
/// </summary>
static partial class TextLayoutEngine
{
    enum PieceKind { Text, Hidden, Image, Missing }

    /// <summary>A source range shaped with one font; <see cref="Shaped"/> is null for images and hidden ranges.</summary>
    readonly record struct Piece(int Start, int End, Font Font, int Range, PieceKind Kind, ShapedText? Shaped);

    /// <summary>Per-range spacing in pixels and kerning, after inheriting the block's options.</summary>
    readonly record struct RangeSpacing(float Letter, float Word, bool Kerning);

    sealed partial class Build(TextLayoutRequest request, FontRegistry? fonts, FontCache? cache, Scratch scratch)
    {
        readonly Font _base = request.Font.Resolve(cache: cache);
        readonly Font _widget = request.Widget.Resolve(cache: cache);
        readonly string _text = request.Content.Text;
        readonly StyledRange[] _ranges = request.Content.Styled?.Ranges
            ?? scratch.PlainRange(request.Content.Text.Length);
        readonly TextLayoutOptions _options = request.Options;
        readonly List<Piece> _pieces = scratch.Pieces;
        readonly List<int> _tabs = scratch.Tabs;
        Dictionary<float, Font>? _otherEmoji;
        Font? _emoji;
        float _emojiSize;
        Font[] _rangeFonts = [];
        string _display = "";
        float[] _advance = [];
        float[] _prefix = [];
        byte[]? _levels;
        byte[]? _paragraphLevels;
        bool _reshapeLines;

        internal TextLayout Run()
        {
            _rangeFonts = Scratch.Sized(ref scratch.RangeFonts, _ranges.Length);
            for (var i = 0; i < _ranges.Length; i++)
            {
                _rangeFonts[i] = ResolveFont(_ranges[i].Style);
            }

            _display = DisplayText();
            _reshapeLines = NeedsLineReshape(_display);
            ResolveDirections();
            _advance = Scratch.Sized(ref scratch.Advance, _text.Length);
            for (var i = 0; i < _ranges.Length; i++)
            {
                AppendPieces(i);
            }

            _reshapeLines |= request.Shaper is not BasicTextShaper && HasMultiGraphemeClusters();
            _prefix = Prefix();
            var ranges = WrappedTextLayout.WrapRanges(_text, request.MaxWidth, Measure, _options, scratch.Lines);
            return Lay(ranges);
        }

        Font ResolveFont(TextSpanStyle style)
        {
            var font = style.Font ?? _base;
            var size = style.Size is { } logical ? logical * request.Scale : _base.Size;
            if (style.Weight is null && style.Italic is null)
            {
                return font.Size.Equals(size) ? font : font.Resized(size, cache);
            }

            return Restyle(font, size, Math.Clamp(style.Weight ?? font.Weight, 1, 1000), style.Italic ?? font.Italic);
        }

        /// <summary>A registered face for the weight and slant, or the face synthesized when none is registered.</summary>
        Font Restyle(Font font, float size, int weight, bool italic) =>
            fonts?.Resolve(font.Families ?? $"\"{font.FamilyName}\"", size, weight, italic)
            ?? font.Resized(size, cache).Restyled(weight, italic, cache);

        /// <summary>The emoji font at a size; the first size sits in fields, further sizes in a dictionary.</summary>
        Font EmojiAt(float size)
        {
            if (_emoji is null)
            {
                _emojiSize = size;
                return _emoji = request.Emoji.Resolve(size, cache);
            }

            if (_emojiSize.Equals(size))
            {
                return _emoji;
            }

            _otherEmoji ??= [];
            if (!_otherEmoji.TryGetValue(size, out var font))
            {
                _otherEmoji[size] = font = request.Emoji.Resolve(size, cache);
            }

            return font;
        }

        /// <summary>The source with each range's letter case applied character by character, keeping offsets.</summary>
        string DisplayText()
        {
            char[]? chars = null;
            foreach (var range in _ranges)
            {
                var textCase = range.Style.Case ?? _options.Case;
                if (textCase == TextCase.None)
                {
                    continue;
                }

                chars ??= _text.ToCharArray();
                for (var i = range.Start; i < range.End; i++)
                {
                    chars[i] = Cased(chars[i], textCase, i);
                }
            }

            return chars is null ? _text : new string(chars);
        }

        char Cased(char value, TextCase textCase, int offset) => textCase switch
        {
            TextCase.Upper => char.ToUpperInvariant(value),
            TextCase.Lower => char.ToLowerInvariant(value),
            _ => offset == 0 || !char.IsLetterOrDigit(_text[offset - 1]) ? char.ToUpperInvariant(value) : value
        };

        RangeSpacing Spacing(int index)
        {
            var style = _ranges[index].Style;
            var size = _rangeFonts[index].Size;
            return new RangeSpacing((style.LetterSpacing ?? _options.LetterSpacing) * size,
                (style.WordSpacing ?? _options.WordSpacing) * size, style.Kerning ?? _options.Kerning);
        }

        void AppendPieces(int index)
        {
            var range = _ranges[index];
            var font = _rangeFonts[index];
            if (range.Image is { } image)
            {
                _pieces.Add(new Piece(range.Start, range.End, font, index, PieceKind.Image, null));
                if (range.End > range.Start)
                {
                    _advance[range.Start] = image.Width * request.Scale;
                }

                return;
            }

            var fontRanges = scratch.FontRanges;
            fontRanges.Clear();
            FontTextLayout.AppendRanges(fontRanges, _display, range.Start, range.End, font, _widget,
                EmojiAt(font.Size), cache);
            var spacing = Spacing(index);
            foreach (var fontRange in fontRanges)
            {
                AppendDirectionalPieces(fontRange, index, spacing);
            }
        }

        Piece Shape(FontRange range, int index, RangeSpacing spacing)
        {
            if (range.Hidden)
            {
                return new Piece(range.Start, range.End, range.Font, index, PieceKind.Hidden, null);
            }

            var missing = range.Missing && _options.MissingGlyph is { Length: > 0 };
            var shaped = missing ? Placeholders(range) : ShapeRun(range, spacing.Kerning);
            AddShapedAdvances(_advance, 0, range.Start, range.End, shaped, spacing);
            return new Piece(range.Start, range.End, range.Font, index, missing ? PieceKind.Missing : PieceKind.Text,
                shaped);
        }

        ShapedText ShapeRun(FontRange range, bool kerning)
        {
            var length = range.End - range.Start;
            var rtl = IsRtl(range.Start);
            return request.Shaper switch
            {
                IDirectionalTextShaper directional => directional.Shape(range.Font, _display, range.Start, length,
                    kerning, rtl ? TextRunDirection.RightToLeft : TextRunDirection.LeftToRight),
                BasicTextShaper when rtl => BasicTextShaper.Shape(range.Font, _display, range.Start, length,
                    kerning, mirror: true),
                _ => request.Shaper.Shape(range.Font, _display, range.Start, length, kerning),
            };
        }

        /// <summary>The missing-glyph placeholder shaped once per unrenderable character.</summary>
        ShapedText Placeholders(FontRange range)
        {
            var placeholder = _options.MissingGlyph!;
            var font = range.Font.SkFont.GetGlyph(char.ConvertToUtf32(placeholder, 0)) != 0
                ? range.Font
                : EmojiAt(range.Font.Size);
            var one = request.Shaper.Shape(font, placeholder, 0, placeholder.Length, false);
            var glyphs = new List<ushort>();
            var advances = new List<float>();
            var clusters = new List<int>();
            var offset = 0;
            foreach (var rune in _display.AsSpan(range.Start, range.End - range.Start).EnumerateRunes())
            {
                glyphs.AddRange(one.Glyphs);
                advances.AddRange(one.Advances);
                clusters.AddRange(Enumerable.Repeat(offset, one.Glyphs.Length));
                offset += rune.Utf16SequenceLength;
            }

            return new ShapedText([.. glyphs], [.. advances], [.. clusters]);
        }

        /// <summary>Measures a candidate with whole-run advances or exact line-scoped shapes when needed.</summary>
        float Measure(int start, int end, string suffix)
        {
            if (!_reshapeLines)
            {
                var fastWidth = LineX(start, end);
                if (suffix.Length > 0)
                {
                    foreach (var marker in MarkerRuns(suffix, end))
                    {
                        fastWidth += Sum(marker.Shaped.Advances);
                    }
                }

                return fastWidth;
            }

            var pieces = ShapeLine(start, end);
            var advances = LineAdvances(start, end, pieces);
            var x = Indent(start);
            for (var offset = start; offset < end; offset++)
            {
                x = _text[offset] == '\t' ? NextTabStop(x) : x + advances[offset - start];
            }

            var width = x;
            if (suffix.Length == 0)
            {
                return width;
            }

            foreach (var marker in MarkerRuns(suffix, end))
            {
                width += Sum(marker.Shaped.Advances);
            }

            return width;
        }

        /// <summary>Running advance sums keep ordinary wrapping constant-time; tabs use their own stops.</summary>
        float[] Prefix()
        {
            var prefix = Scratch.Sized(ref scratch.Prefix, _text.Length + 1);
            for (var i = 0; i < _text.Length; i++)
            {
                prefix[i + 1] = prefix[i] + _advance[i];
                if (_text[i] == '\t')
                {
                    _tabs.Add(i);
                }
            }

            return prefix;
        }

        float LineX(int start, int end)
        {
            var x = Indent(start);
            var tab = _tabs.BinarySearch(start);
            tab = tab < 0 ? ~tab : tab;
            if (tab >= _tabs.Count || _tabs[tab] >= end)
            {
                return x + _prefix[end] - _prefix[start];
            }

            var from = start;
            for (; tab < _tabs.Count && _tabs[tab] < end; tab++)
            {
                x = NextTabStop(x + _prefix[_tabs[tab]] - _prefix[from]);
                from = _tabs[tab] + 1;
            }

            return x + _prefix[end] - _prefix[from];
        }

        int RangeAt(int offset)
        {
            for (var i = _ranges.Length - 1; i >= 0; i--)
            {
                if (_ranges[i].Start < offset || (_ranges[i].Start == offset && offset == 0))
                {
                    return i;
                }
            }

            return _ranges.Length > 0 ? 0 : -1;
        }

        /// <summary>A truncation marker split by fallback font and shaped in the style of the text before it.</summary>
        List<(string Text, Font Font, ShapedText Shaped)> MarkerRuns(string marker, int end)
        {
            var range = RangeAt(end);
            var font = range >= 0 ? _rangeFonts[range] : _base;
            var runs = new List<(string, Font, ShapedText)>();
            foreach (var run in FontTextLayout.Create(marker, font, _widget, EmojiAt(font.Size), cache))
            {
                runs.Add((run.Text, run.Font, request.Shaper.Shape(run.Font, run.Text, 0, run.Text.Length, false)));
            }

            return runs;
        }
    }

    /// <summary>The line box: the tallest ascent and descent of its runs, each with half-leading.</summary>
    struct LineMetrics
    {
        internal float Above;
        internal float Below;
        internal bool Any;

        internal void Add(Font font, RichTextImage? image, float shift, TextLayoutRequest request)
        {
            float above;
            float below;
            if (image is not null)
            {
                above = image.Height * request.Scale + shift;
                below = -shift;
            }
            else
            {
                var metrics = font.SkFont.Metrics;
                var ascent = -metrics.Ascent;
                var descent = metrics.Descent;
                var leading = (font.Size * request.Options.LineHeight - (ascent + descent)) / 2f;
                above = ascent + leading + shift;
                below = descent + leading - shift;
            }

            Above = Any ? Math.Max(Above, above) : above;
            Below = Any ? Math.Max(Below, below) : below;
            Any = true;
        }
    }

    /// <summary>Lays out <paramref name="request"/>; <paramref name="fonts"/> supplies real bold and italic faces.</summary>
    internal static TextLayout Create(TextLayoutRequest request, FontRegistry? fonts, FontCache? cache = null)
    {
        var scratch = Scratch.Acquire();
        try
        {
            return new Build(request, fonts, cache, scratch).Run();
        }
        finally
        {
            scratch.Release();
        }
    }
}
