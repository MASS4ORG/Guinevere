using System.Globalization;

namespace Guinevere;

/// <summary>A logical source offset and the side of a direction boundary that owns the caret.</summary>
/// <param name="Offset">UTF-16 offset in the source text.</param>
/// <param name="Trailing">Use the visual position after the preceding text at an ambiguous boundary.</param>
[PublicAPI]
public readonly record struct TextCaret(int Offset, bool Trailing);

public sealed partial class TextLayout
{
    /// <summary>Returns the visual caret rectangle for the selected side of a source offset.</summary>
    public Rect CaretBounds(TextCaret caret)
    {
        if (_lines.Length == 0)
        {
            return new Rect(0, 0, 1, Height);
        }

        var index = CaretLine(caret);
        var line = _lines[index];
        var offset = Math.Clamp(caret.Offset, line.Start, line.End);
        TextLayoutRun? fallback = null;
        for (var i = line.FirstRun; i < line.FirstRun + line.RunCount; i++)
        {
            var run = _runs[i];
            if (run.IsMarker || offset < run.Start || offset > run.End)
            {
                continue;
            }

            fallback = run;
            if (caret.Trailing ? offset > run.Start : offset < run.End)
            {
                return new Rect(run.X + PrefixWidth(run, offset - run.Start), line.Y, 1, line.Height);
            }
        }

        var x = fallback is { } found ? found.X + PrefixWidth(found, offset - found.Start) : line.X;
        return new Rect(x, line.Y, 1, line.Height);
    }

    int CaretLine(TextCaret caret)
    {
        var index = LineOf(caret.Offset);
        if (caret.Trailing && index > 0 && _lines[index - 1].End == caret.Offset)
        {
            return index - 1;
        }

        return index;
    }

    /// <summary>Returns the nearest caret and its side of a directional boundary.</summary>
    public TextCaret CaretAt(Vector2 point)
    {
        if (_lines.Length == 0)
        {
            return new TextCaret(0, false);
        }

        var line = _lines[LineAt(point.Y)];
        TextLayoutRun? last = null;
        for (var i = line.FirstRun; i < line.FirstRun + line.RunCount; i++)
        {
            var run = _runs[i];
            if (run.IsMarker)
            {
                break;
            }

            last = run;
            if (point.X < run.X + run.Width)
            {
                var offset = OffsetInRun(run, point.X - run.X, element: false);
                return new TextCaret(offset, offset == run.End);
            }
        }

        return last is { } found
            ? new TextCaret(found.IsRightToLeft ? found.Start : found.End, !found.IsRightToLeft)
            : new TextCaret(line.End, true);
    }

    /// <summary>Moves to the adjacent visual caret, preserving its side of a directional boundary.</summary>
    public TextCaret MoveCaretVisual(TextCaret caret, bool right)
    {
        if (_lines.Length == 0)
        {
            return caret;
        }

        var index = CaretLine(caret);
        var line = _lines[index];
        var x = CaretBounds(caret).X;
        var best = caret;
        var distance = float.PositiveInfinity;
        for (var i = line.FirstRun; i < line.FirstRun + line.RunCount; i++)
        {
            var run = _runs[i];
            if (!run.IsMarker)
            {
                FindAdjacentCaret(run, x, right, ref best, ref distance);
            }
        }

        if (float.IsFinite(distance))
        {
            return best;
        }

        var forward = right != line.IsParagraphRtl;
        var adjacentIndex = index + (forward ? 1 : -1);
        if (adjacentIndex < 0 || adjacentIndex >= _lines.Length)
        {
            return caret;
        }

        var adjacent = _lines[adjacentIndex];
        var fromRight = forward == adjacent.IsParagraphRtl;
        return CaretAt(new Vector2(fromRight ? adjacent.X + adjacent.Width : adjacent.X, adjacent.Y));
    }

    void FindAdjacentCaret(TextLayoutRun run, float x, bool right, ref TextCaret best, ref float distance)
    {
        for (var offset = run.Start; offset <= run.End;)
        {
            var candidateX = run.X + PrefixWidth(run, offset - run.Start);
            var delta = right ? candidateX - x : x - candidateX;
            if (delta > 0.01f && delta < distance - 0.01f)
            {
                distance = delta;
                best = new TextCaret(offset, offset == run.End);
            }

            if (offset == run.End)
            {
                break;
            }

            offset = Math.Min(run.End, offset + StringInfo.GetNextTextElementLength(Text, offset));
        }
    }

    internal TextCaret? VerticalCaret(TextCaret caret, bool down)
    {
        var adjacent = CaretLine(caret) + (down ? 1 : -1);
        return adjacent >= 0 && adjacent < _lines.Length
            ? CaretAt(new Vector2(CaretBounds(caret).X, _lines[adjacent].Y)) : null;
    }

    internal (TextCaret Caret, bool Forward) VisualWordStart(TextCaret caret, bool right)
    {
        var line = _lines[CaretLine(caret)];
        var x = CaretBounds(caret).X;
        for (var i = line.FirstRun; i < line.FirstRun + line.RunCount; i++)
        {
            var run = _runs[i];
            if (run.IsMarker || run.Width <= 0.01f)
            {
                continue;
            }

            var inside = right ? x >= run.X - 0.01f && x < run.X + run.Width - 0.01f
                : x > run.X + 0.01f && x <= run.X + run.Width + 0.01f;
            if (inside)
            {
                var point = new Vector2(x + (right ? 0.01f : -0.01f), line.Y);
                return (CaretAt(point), right != run.IsRightToLeft);
            }
        }

        return (caret, right != line.IsParagraphRtl);
    }
}
