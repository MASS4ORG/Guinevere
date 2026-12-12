using System.Globalization;
using Meziantou.Framework;

namespace Guinevere;

static partial class TextLayoutEngine
{
    sealed partial class Build
    {
        /// <summary>Shapes the item with the whole line as context, excluding text beyond a soft break.</summary>
        ShapedText ShapeLineRun(FontRange range, bool kerning, int lineStart, int lineEnd)
        {
            var text = _display[lineStart..lineEnd];
            var itemStart = range.Start - lineStart;
            var itemLength = range.End - range.Start;
            var rtl = IsRtl(range.Start);
            return request.Shaper switch
            {
                IDirectionalTextShaper directional => directional.Shape(range.Font, text, itemStart, itemLength,
                    kerning, rtl ? TextRunDirection.RightToLeft : TextRunDirection.LeftToRight),
                BasicTextShaper when rtl => BasicTextShaper.Shape(range.Font, text, itemStart, itemLength, kerning,
                    mirror: true),
                _ => request.Shaper.Shape(range.Font, text, itemStart, itemLength, kerning),
            };
        }

        bool NeedsLineReshape(string text) => UnicodeBidi.MayRequireBidi(text);

        /// <summary>Whether the initial shape joined separate graphemes into a cluster that a wrap may split.</summary>
        bool HasMultiGraphemeClusters()
        {
            foreach (var piece in _pieces)
            {
                if (piece.Shaped is not { } shaped)
                {
                    continue;
                }

                var graphemes = 0;
                for (var at = piece.Start; at < piece.End; at += StringInfo.GetNextTextElementLength(_display, at))
                {
                    graphemes++;
                }

                if (shaped.Glyphs.Length >= graphemes)
                {
                    continue;
                }

                if (HasMultiGraphemeCluster(piece, shaped))
                {
                    return true;
                }
            }

            return false;
        }

        bool HasMultiGraphemeCluster(Piece piece, ShapedText shaped)
        {
            var clusters = shaped.Clusters.Distinct().Order().ToArray();
            for (var i = 0; i < clusters.Length; i++)
            {
                var offset = piece.Start + clusters[i];
                var end = i + 1 < clusters.Length ? piece.Start + clusters[i + 1] : piece.End;
                if (offset >= piece.Start && end <= piece.End
                    && offset + StringInfo.GetNextTextElementLength(_display, offset) < end)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Shapes just the source pieces that intersect a candidate line.</summary>
        Piece[] ShapeLine(int start, int end)
        {
            if (start == end)
            {
                return [];
            }

            var pieces = new List<Piece>();
            var first = FirstLinePiece(start);
            for (var index = first; index < _pieces.Count && _pieces[index].Start < end; index++)
            {
                var source = _pieces[index];
                var from = Math.Max(source.Start, start);
                var to = Math.Min(source.End, end);
                if (from >= to)
                {
                    continue;
                }

                if (source.Kind is PieceKind.Hidden or PieceKind.Image)
                {
                    pieces.Add(from == source.Start && to == source.End
                        ? source
                        : source with { Start = from, End = to });
                    continue;
                }

                var range = new FontRange(from, to, source.Font, false, source.Kind == PieceKind.Missing);
                var spacing = Spacing(source.Range);
                var shaped = source.Kind == PieceKind.Missing
                    ? Placeholders(range)
                    : ShapeLineRun(range, spacing.Kerning, start, end);
                pieces.Add(source with { Start = from, End = to, Shaped = shaped });
            }

            return [.. pieces];
        }

        int FirstLinePiece(int start)
        {
            var first = 0;
            var last = _pieces.Count;
            while (first < last)
            {
                var middle = first + (last - first) / 2;
                if (_pieces[middle].End <= start)
                {
                    first = middle + 1;
                }
                else
                {
                    last = middle;
                }
            }

            return first;
        }

        /// <summary>Maps each cluster's advance over graphemes to keep caret positions inside ligatures.</summary>
        float[] LineAdvances(int start, int end, Piece[] pieces)
        {
            var advances = new float[end - start];
            foreach (var piece in pieces)
            {
                if (piece.Shaped is not { } shaped)
                {
                    if (piece.Kind == PieceKind.Image && piece.End > piece.Start)
                    {
                        advances[piece.Start - start] = _ranges[piece.Range].Image!.Width * request.Scale;
                    }

                    continue;
                }

                AddShapedAdvances(advances, start, piece.Start, piece.End, shaped, Spacing(piece.Range));
            }

            return advances;
        }

        /// <summary>Distributes each cluster across graphemes while keeping marks within their grapheme.</summary>
        void AddShapedAdvances(float[] advances, int destinationStart, int sourceStart, int sourceEnd,
            ShapedText shaped, RangeSpacing spacing)
        {
            if (AddSimpleAdvances(advances, destinationStart, sourceStart, sourceEnd, shaped, spacing))
            {
                return;
            }

            AddClusterAdvances(advances, destinationStart, sourceStart, sourceEnd, shaped, spacing);
        }

        bool AddSimpleAdvances(float[] advances, int destinationStart, int sourceStart, int sourceEnd,
            ShapedText shaped, RangeSpacing spacing)
        {
            if (!HasSimpleClusters(sourceStart, sourceEnd, shaped))
            {
                return false;
            }

            for (var i = 0; i < shaped.Glyphs.Length; i++)
            {
                var offset = sourceStart + shaped.Clusters[i];
                if (!char.IsControl(_display[offset]))
                {
                    advances[offset - destinationStart] += shaped.Advances[i] + spacing.Letter
                        + (_display[offset] is ' ' or ' ' ? spacing.Word : 0f);
                }
            }

            return true;
        }

        bool HasSimpleClusters(int sourceStart, int sourceEnd, ShapedText shaped)
        {
            var glyph = 0;
            for (var at = sourceStart; at < sourceEnd; at += StringInfo.GetNextTextElementLength(_display, at))
            {
                if (glyph >= shaped.Glyphs.Length || shaped.Clusters[glyph] != at - sourceStart)
                {
                    return false;
                }

                glyph++;
            }

            return glyph == shaped.Glyphs.Length;
        }

        void AddClusterAdvances(float[] advances, int destinationStart, int sourceStart, int sourceEnd,
            ShapedText shaped, RangeSpacing spacing)
        {
            var clusters = ClusterAdvances(sourceStart, sourceEnd, shaped);
            PlaceClusterAdvances(advances, destinationStart, sourceStart, sourceEnd, spacing, clusters);
        }

        SortedDictionary<int, float> ClusterAdvances(int sourceStart, int sourceEnd, ShapedText shaped)
        {
            var clusters = new SortedDictionary<int, float>();
            for (var index = 0; index < shaped.Glyphs.Length; index++)
            {
                var offset = shaped.Clusters[index];
                var sourceOffset = sourceStart + offset;
                if (sourceOffset >= sourceEnd || char.IsControl(_display[sourceOffset]))
                {
                    continue;
                }

                clusters[offset] = clusters.GetValueOrDefault(offset) + shaped.Advances[index];
            }

            return clusters;
        }

        void PlaceClusterAdvances(float[] advances, int destinationStart, int sourceStart, int sourceEnd,
            RangeSpacing spacing, SortedDictionary<int, float> clusters)
        {
            var clusterOffsets = clusters.Keys.ToArray();
            var spacedElements = new HashSet<int>();
            var elementStart = destinationStart;
            for (var clusterIndex = 0; clusterIndex < clusterOffsets.Length; clusterIndex++)
            {
                var cluster = clusterOffsets[clusterIndex];
                var glyphAdvance = clusters[cluster];
                var offset = sourceStart + cluster;
                var insideElement = AdvanceElement(ref elementStart, offset);

                var clusterEnd = clusterIndex + 1 < clusterOffsets.Length
                    ? sourceStart + clusterOffsets[clusterIndex + 1]
                    : sourceEnd;
                var firstCluster = spacedElements.Add(elementStart);
                var word = _display[elementStart] is ' ' or ' ' ? spacing.Word : 0f;
                var total = glyphAdvance + (firstCluster ? spacing.Letter + word : 0f);
                if (insideElement)
                {
                    advances[elementStart - destinationStart] += total;
                    continue;
                }

                DistributeCluster(advances, destinationStart, offset, clusterEnd, total);
            }
        }

        bool AdvanceElement(ref int elementStart, int offset)
        {
            while (elementStart < offset)
            {
                var next = elementStart + StringInfo.GetNextTextElementLength(_display, elementStart);
                if (next > offset)
                {
                    return true;
                }

                elementStart = next;
            }

            return false;
        }

        void DistributeCluster(float[] advances, int destinationStart, int offset, int end, float total)
        {
            var elements = 0;
            for (var at = offset; at < end; at += StringInfo.GetNextTextElementLength(_display, at))
            {
                elements++;
            }

            if (elements == 0)
            {
                return;
            }

            var perElement = total / elements;
            for (var at = offset; at < end; at += StringInfo.GetNextTextElementLength(_display, at))
            {
                advances[at - destinationStart] += perElement;
            }
        }

        static float Sum(float[] values)
        {
            var total = 0f;
            foreach (var value in values)
            {
                total += value;
            }

            return total;
        }
    }
}
