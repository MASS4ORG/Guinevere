using Meziantou.Framework;

namespace Guinevere;

static partial class TextLayoutEngine
{
    sealed partial class Build
    {
        void ResolveDirections()
        {
            if (_options.Direction != TextDirection.RightToLeft && !UnicodeBidi.MayRequireBidi(_display))
            {
                return;
            }

            _levels = new byte[_text.Length];
            _paragraphLevels = new byte[_text.Length];
            var direction = _options.Direction switch
            {
                TextDirection.LeftToRight => UnicodeBidiDirection.LeftToRight,
                TextDirection.RightToLeft => UnicodeBidiDirection.RightToLeft,
                _ => UnicodeBidiDirection.Auto,
            };
            for (var start = 0; start < _text.Length;)
            {
                var separator = _text.AsSpan(start).IndexOfAny(UnicodeTextBoundaries.ParagraphSeparators);
                var end = separator < 0 ? _text.Length : UnicodeTextBoundaries.AfterSeparator(_text, start + separator);
                var paragraph = _display.AsSpan(start, end - start);
                var level = UnicodeBidi.ResolveLevels(paragraph, direction,
                    _levels.AsSpan(start, end - start));
                _paragraphLevels.AsSpan(start, end - start).Fill((byte)level);
                start = end;
            }
        }

        bool IsRtl(int offset) => _levels is not null && (_levels[offset] & 1) != 0;

        bool IsParagraphRtl(int offset) => _paragraphLevels is not null && offset < _paragraphLevels.Length
            ? (_paragraphLevels[offset] & 1) != 0 : _options.Direction == TextDirection.RightToLeft;

        void AppendDirectionalPieces(FontRange range, int index, RangeSpacing spacing)
        {
            if (range.Hidden || range.Missing || request.Shaper is not IDirectionalTextShaper && _levels is null)
            {
                _pieces.Add(Shape(range, index, spacing));
                return;
            }

            foreach (var script in Unicode.EnumerateScriptRuns(_display.AsSpan(range.Start, range.End - range.Start)))
            {
                var start = range.Start + script.Index;
                AppendLevelPieces(range with { Start = start, End = start + script.Length }, index, spacing);
            }
        }

        void AppendLevelPieces(FontRange range, int index, RangeSpacing spacing)
        {
            var start = range.Start;
            while (start < range.End)
            {
                var next = start + 1;
                while (next < range.End && (_levels is null || _levels[next] == _levels[start]))
                {
                    next++;
                }

                _pieces.Add(Shape(range with { Start = start, End = next }, index, spacing));
                start = next;
            }
        }

        void OrderVisualRuns(PlacedLine placed, List<TextLayoutRun> runs, int first)
        {
            if (_levels is null || placed.Range.Start == placed.Range.End)
            {
                return;
            }

            var range = placed.Range;
            var length = range.End - range.Start;
            var levels = _levels.AsSpan(range.Start, length).ToArray();
            var line = _display.AsSpan(range.Start, length);
            UnicodeBidi.ResetLineLevels(line, _paragraphLevels![range.Start], levels);
            var order = new int[length];
            UnicodeBidi.GetVisualOrder(line, levels, order);
            var positions = new int[length];
            for (var i = 0; i < length; i++)
            {
                positions[order[i]] = i;
            }

            var ordered = runs.GetRange(first, runs.Count - first);
            ordered.Sort((a, b) => positions[a.Start - range.Start].CompareTo(positions[b.Start - range.Start]));
            var x = Indent(range.Start);
            for (var i = 0; i < ordered.Count; i++)
            {
                var run = ordered[i];
                runs[first + i] = run with { X = x };
                x += run.Width;
            }
        }
    }
}
