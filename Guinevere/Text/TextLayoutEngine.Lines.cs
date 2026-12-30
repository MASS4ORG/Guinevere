namespace Guinevere;

static partial class TextLayoutEngine
{
    /// <summary>A wrapped line with the caret x of each of its offsets, before alignment.</summary>
    readonly record struct PlacedLine(LineRange Range, float[] X, float[] Advances, Piece[]? Pieces)
    {
        internal float Width => X[^1];
    }

    sealed partial class Build
    {
        bool IsParagraphStart(int offset)
        {
            while (offset > 0 && _text[offset - 1] == ' ')
            {
                offset--;
            }

            return offset == 0 || UnicodeTextBoundaries.ParagraphSeparators.Contains(_text[offset - 1]);
        }

        float Indent(int offset) => (IsParagraphStart(offset) ? _options.FirstLineIndent : _options.HangingIndent)
            * request.Scale;

        float NextTabStop(float x)
        {
            foreach (var stop in _options.TabStops)
            {
                if (stop * request.Scale > x + 0.01f)
                {
                    return stop * request.Scale;
                }
            }

            var interval = _options.TabSize * _base.SkFont.MeasureText(" ");
            return interval <= 0f ? x : (MathF.Floor((x + 0.01f) / interval) + 1f) * interval;
        }

        /// <summary>The caret x of every offset of a line, so justification can stretch its spaces.</summary>
        PlacedLine Place(LineRange range)
        {
            var pieces = _reshapeLines ? ShapeLine(range.Start, range.End) : null;
            var advances = pieces is null ? [] : LineAdvances(range.Start, range.End, pieces);
            var x = new float[range.End - range.Start + 1];
            var position = Indent(range.Start);
            for (var offset = range.Start; offset < range.End; offset++)
            {
                x[offset - range.Start] = position;
                var advance = pieces is null ? _advance[offset] : advances[offset - range.Start];
                position = _text[offset] == '\t' ? NextTabStop(position) : position + advance;
            }

            x[^1] = position;
            return new PlacedLine(range, x, advances, pieces);
        }

        /// <summary>Whether a line ends its paragraph or the text, so justification leaves it alone.</summary>
        bool EndsParagraph(LineRange range)
        {
            var end = range.End;
            while (end < _text.Length && _text[end] == ' ')
            {
                end++;
            }

            return end == _text.Length || UnicodeTextBoundaries.LineSeparators.Contains(_text[end])
                || range.Marker.Length > 0;
        }

        TextAlignment AlignmentOf(LineRange range) => request.Alignment != TextAlignment.Justify
            ? request.Alignment
            : EndsParagraph(range) || request.MaxWidth <= 0f ? _options.LastLineAlignment : TextAlignment.Justify;

        static void Justify(PlacedLine line, string text, float target)
        {
            var spaces = 0;
            for (var offset = line.Range.Start; offset < line.Range.End; offset++)
            {
                spaces += text[offset] == ' ' ? 1 : 0;
            }

            var extra = spaces == 0 ? 0f : (target - line.Width) / spaces;
            if (extra <= 0f)
            {
                return;
            }

            var added = 0f;
            for (var offset = line.Range.Start; offset < line.Range.End; offset++)
            {
                added += text[offset] == ' ' ? extra : 0f;
                line.X[offset - line.Range.Start + 1] += added;
            }
        }

        TextLayout Lay(List<LineRange> lineRanges)
        {
            var count = lineRanges.Count;
            var placed = Scratch.Sized(ref scratch.Placed, count);
            var widest = 0f;
            for (var i = 0; i < count; i++)
            {
                placed[i] = Place(lineRanges[i]);
                widest = Math.Max(widest, placed[i].Width + MarkerWidth(lineRanges[i]));
            }

            var wraps = request.MaxWidth > 0f && _options.WrapMode != TextWrapMode.None;
            var width = JustifyLines(placed.AsSpan(0, count), wraps ? Math.Min(widest, request.MaxWidth) : widest);
            var lines = new TextLayoutLine[count];
            var runs = scratch.Runs;
            var y = 0f;
            var piece = 0;
            for (var index = 0; index < count; index++)
            {
                var range = placed[index].Range;
                if (placed[index].Pieces is null)
                {
                    piece = FirstPieceOf(range, piece);
                }

                var line = LayLine(placed[index], piece, runs, y);
                lines[index] = Aligned(line, runs, width, AlignmentOf(range));
                y += line.Height;
            }

            return new TextLayout(_text, lines, [.. runs], request.Content.Links, width, y);
        }

        /// <summary>Stretches justified lines to the wrap width and returns the block width that results.</summary>
        float JustifyLines(ReadOnlySpan<PlacedLine> placed, float width)
        {
            foreach (var line in placed)
            {
                if (AlignmentOf(line.Range) == TextAlignment.Justify)
                {
                    Justify(line, _text, request.MaxWidth);
                    width = Math.Max(width, request.MaxWidth);
                }
            }

            return width;
        }

        float MarkerWidth(LineRange range) => range.Marker.Length == 0
            ? 0f
            : Measure(range.End, range.End, range.Marker) - Indent(range.End);

        /// <summary>
        /// Adds one line's runs, then places their baselines on the line box. Until then a run's baseline holds its
        /// shift, which the line box needs first.
        /// </summary>
        TextLayoutLine LayLine(PlacedLine placed, int firstPiece, List<TextLayoutRun> runs, float y)
        {
            var range = placed.Range;
            var first = runs.Count;
            var metrics = new LineMetrics();
            AppendSourceRuns(placed, firstPiece, runs, ref metrics);
            OrderVisualRuns(placed, runs, first);
            var sourceRuns = runs.Count;
            var x = AppendMarkerRuns(range, runs, placed.Width);
            if (sourceRuns < runs.Count && IsParagraphRtl(range.Start))
            {
                PlaceMarkerFirst(runs, first, sourceRuns, x - placed.Width);
            }

            if (!metrics.Any)
            {
                var fallback = RangeAt(range.Start);
                metrics.Add(fallback >= 0 ? _rangeFonts[fallback] : _base, null, 0f, request);
            }

            for (var i = first; i < runs.Count; i++)
            {
                runs[i] = runs[i] with { Baseline = y + metrics.Above - runs[i].Baseline };
            }

            return new TextLayoutLine(range.Start, range.End, 0f, y, x, metrics.Above + metrics.Below, metrics.Above,
                first, runs.Count - first)
            { IsParagraphRtl = IsParagraphRtl(range.Start) };
        }

        void AppendSourceRuns(PlacedLine placed, int firstPiece, List<TextLayoutRun> runs,
            ref LineMetrics metrics)
        {
            var range = placed.Range;
            if (placed.Pieces is not { } shapedPieces)
            {
                for (var index = firstPiece; index < _pieces.Count && _pieces[index].Start < range.End; index++)
                {
                    var piece = _pieces[index];
                    var start = Math.Max(piece.Start, range.Start);
                    var end = Math.Min(piece.End, range.End);
                    if (start < end)
                    {
                        AppendSourceRun(placed, piece, start, end, runs, ref metrics);
                    }
                }

                return;
            }

            foreach (var piece in shapedPieces)
            {
                AppendSourceRun(placed, piece, piece.Start, piece.End, runs, ref metrics);
            }
        }

        int FirstPieceOf(LineRange range, int piece)
        {
            while (piece < _pieces.Count && _pieces[piece].End <= range.Start && _pieces[piece].End < _text.Length)
            {
                piece++;
            }

            return piece;
        }

        void AppendSourceRun(PlacedLine placed, Piece piece, int start, int end, List<TextLayoutRun> runs,
            ref LineMetrics metrics)
        {
            var styled = _ranges[piece.Range];
            var shift = (styled.Style.BaselineShift ?? 0f) * request.Scale;
            runs.Add(SourceRun(placed, piece, start, end, styled, shift));
            metrics.Add(_rangeFonts[piece.Range], styled.Image, shift, request);
        }

        TextLayoutRun SourceRun(PlacedLine placed, Piece piece, int start, int end, StyledRange styled, float shift)
        {
            var origin = placed.X[start - placed.Range.Start];
            var offsets = CaretOffsets(placed, start, end, origin);
            var width = offsets[^1];
            var rtl = IsRtl(start);
            if (rtl)
            {
                if (ReferenceEquals(offsets, placed.X))
                {
                    offsets = (float[])offsets.Clone();
                }

                for (var i = 0; i < offsets.Length; i++)
                {
                    offsets[i] = width - offsets[i];
                }
            }

            var text = piece.Kind switch
            {
                PieceKind.Text => _display[start..end],
                PieceKind.Missing => _options.MissingGlyph!,
                _ => ""
            };
            return new TextLayoutRun(start, end, text, origin, width, shift, piece.Font, styled.Style,
                styled.Link, styled.Image, false)
            {
                Offsets = offsets,
                Glyphs = piece.Shaped is { } shaped
                    ? Glyphs(placed, piece, shaped, start, end, origin, width, rtl)
                    : null,
            };
        }

        /// <summary>
        /// Caret x of each offset of <c>start..end</c> relative to the run; a run that spans its whole line from the
        /// line's origin shares the line's array, which nothing changes afterwards.
        /// </summary>
        static float[] CaretOffsets(PlacedLine placed, int start, int end, float origin)
        {
            if (start == placed.Range.Start && end == placed.Range.End && origin.Equals(0f))
            {
                return placed.X;
            }

            var offsets = new float[end - start + 1];
            for (var i = 0; i < offsets.Length; i++)
            {
                offsets[i] = placed.X[start + i - placed.Range.Start] - origin;
            }

            return offsets;
        }

        /// <summary>The piece's glyphs inside <c>start..end</c>, placed at their characters' carets.</summary>
        RunGlyphs Glyphs(PlacedLine placed, Piece piece, ShapedText shaped, int start, int end, float origin,
            float width, bool rtl)
        {
            var clusterWidths = rtl ? ClusterWidths(placed, piece, shaped, start, end) : null;
            var count = 0;
            for (var g = 0; g < shaped.Glyphs.Length; g++)
            {
                count += IsVisibleGlyph(piece.Start + shaped.Clusters[g], start, end) ? 1 : 0;
            }

            var ids = new ushort[count];
            var x = new float[count];
            var y = shaped.YOffsets is null ? null : new float[count];
            FillGlyphs(placed, piece, shaped, start, end, origin, width, rtl, clusterWidths, ids, x, y);
            return new RunGlyphs(ids, x, y);
        }

        void FillGlyphs(PlacedLine placed, Piece piece, ShapedText shaped, int start, int end, float origin,
            float width, bool rtl, Dictionary<int, float>? clusterWidths, ushort[] ids, float[] x, float[]? y)
        {
            var cluster = -1;
            var within = 0f;
            var next = 0;
            for (var g = 0; g < shaped.Glyphs.Length; g++)
            {
                var offset = piece.Start + shaped.Clusters[g];
                if (!IsVisibleGlyph(offset, start, end))
                {
                    continue;
                }

                within = shaped.Clusters[g] == cluster ? within : 0f;
                cluster = shaped.Clusters[g];
                ids[next] = shaped.Glyphs[g];
                var logical = placed.X[offset - placed.Range.Start] - origin;
                var glyphX = rtl ? width - logical - clusterWidths![shaped.Clusters[g]] : logical;
                x[next] = glyphX + within + (shaped.XOffsets?[g] ?? 0f);
                if (y is not null)
                {
                    y[next] = shaped.YOffsets![g];
                }

                next++;
                within += shaped.Advances[g];
            }

        }

        static Dictionary<int, float> ClusterWidths(PlacedLine placed, Piece piece, ShapedText shaped,
            int start, int end)
        {
            var baseOffset = piece.Start;
            var clusters = shaped.Clusters.Distinct().Order().ToArray();
            var widths = new Dictionary<int, float>(clusters.Length);
            for (var i = 0; i < clusters.Length; i++)
            {
                var from = baseOffset + clusters[i];
                var to = i + 1 < clusters.Length ? baseOffset + clusters[i + 1] : piece.End;
                if (from < start || from >= end)
                {
                    continue;
                }

                to = Math.Min(to, end);
                widths[clusters[i]] = placed.X[to - placed.Range.Start] - placed.X[from - placed.Range.Start];
            }

            return widths;
        }

        /// <summary>Whether a source offset belongs to the visible slice and is drawable text.</summary>
        bool IsVisibleGlyph(int offset, int start, int end) =>
            offset >= start && offset < end && !char.IsControl(_display[offset])
            && char.GetUnicodeCategory(_display, offset) != System.Globalization.UnicodeCategory.Format;

        float AppendMarkerRuns(LineRange range, List<TextLayoutRun> runs, float x)
        {
            if (range.Marker.Length == 0)
            {
                return x;
            }

            var styleRange = RangeAt(range.End);
            var style = styleRange >= 0 ? _ranges[styleRange].Style : default;
            foreach (var (text, font, shaped) in MarkerRuns(range.Marker, range.End))
            {
                var positions = new float[shaped.Glyphs.Length];
                var width = 0f;
                for (var g = 0; g < positions.Length; g++)
                {
                    positions[g] = width;
                    width += shaped.Advances[g];
                }

                runs.Add(new TextLayoutRun(range.End, range.End, text, x, width, 0f, font, style, -1, null, true)
                {
                    Offsets = [0f],
                    Glyphs = new RunGlyphs(shaped.Glyphs, positions),
                });
                x += width;
            }

            return x;
        }

        /// <summary>Moves a line's marker to its left edge, where a right-to-left line ends.</summary>
        static void PlaceMarkerFirst(List<TextLayoutRun> runs, int first, int marker, float markerWidth)
        {
            var sourceLeft = runs[marker].X;
            for (var i = first; i < runs.Count; i++)
            {
                runs[i] = runs[i] with { X = runs[i].X + (i < marker ? markerWidth : -sourceLeft) };
            }
        }

        static TextLayoutLine Aligned(TextLayoutLine line, List<TextLayoutRun> runs, float width,
            TextAlignment alignment)
        {
            var factor = alignment switch
            {
                TextAlignment.Center => 0.5f,
                TextAlignment.End => 1f,
                _ => 0f
            };
            var dx = Math.Max(0f, (width - line.Width) * factor);
            if (dx == 0f)
            {
                return line;
            }

            for (var i = line.FirstRun; i < line.FirstRun + line.RunCount; i++)
            {
                runs[i] = runs[i] with { X = runs[i].X + dx };
            }

            return line with { X = dx };
        }
    }
}
