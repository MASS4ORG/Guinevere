namespace Guinevere;

/// <summary>
/// The resolved horizontal geometry of a row of columns: widths, offsets, left and right pin groups, the
/// visible window, hit testing and on-screen bounds. Arrays are reused, so re-resolving costs nothing
/// unless the column count changes.
/// </summary>
sealed class ColumnBand
{
    const float Tolerance = 1e-4f;

    ColumnSpec[] _specs = [];
    int[] _open = [];

    /// <summary>How many columns the band holds.</summary>
    public int Count { get; private set; }

    /// <summary>The width of each column.</summary>
    public float[] Widths { get; private set; } = [];

    /// <summary>The distance from the left edge to each column's start; the entry past the end holds the total.</summary>
    public float[] Offsets { get; private set; } = [0f];

    /// <summary>The width of every column together.</summary>
    public float Total => Offsets[Count];

    /// <summary>How many leading columns are pinned left; they never scroll.</summary>
    public int LeftCount { get; private set; }

    /// <summary>The index of the first right-pinned column; the columns from here to the end are pinned right.</summary>
    public int RightStart { get; private set; }

    /// <summary>The width of the left-pinned columns together.</summary>
    public float LeftWidth => Offsets[LeftCount];

    /// <summary>The width of the right-pinned columns together.</summary>
    public float RightWidth => Total - Offsets[RightStart];

    /// <summary>
    /// Decides every column's width. Fixed and auto columns take their size within their limits, and star
    /// columns split what is left by weight; a share outside a column's limits pins it there and the
    /// rest is shared again. When nothing is left, star columns take their minimum.
    /// </summary>
    /// <param name="specs">The columns in display order: left-pinned, then scrolling, then right-pinned.</param>
    /// <param name="viewportWidth">The width the columns fill.</param>
    /// <param name="autoWidths">The content-sized width of each column, read for auto columns; may be empty.</param>
    public void Resolve(ReadOnlySpan<ColumnSpec> specs, float viewportWidth, ReadOnlySpan<float> autoWidths)
    {
        EnsureCapacity(specs.Length);
        specs.CopyTo(_specs);
        var openCount = 0;
        var free = viewportWidth;
        for (var i = 0; i < Count; i++)
        {
            if (specs[i].Length.Kind == TableLengthKind.Star)
            {
                Widths[i] = 0f;
                _open[openCount++] = i;
            }
            else
            {
                Widths[i] = FixedWidth(specs[i], autoWidths, i);
                free -= Widths[i];
            }
        }

        ShareStars(openCount, free);
        for (var i = 0; i < Count; i++)
        {
            Offsets[i + 1] = Offsets[i] + Widths[i];
        }

        LeftCount = LeftPinCount(specs);
        RightStart = RightPinStart(specs, LeftCount);
    }

    void EnsureCapacity(int length)
    {
        if (length == Count && Widths.Length == length)
        {
            return;
        }
        Count = length;
        Widths = new float[Count];
        Offsets = new float[Count + 1];
        _specs = new ColumnSpec[Count];
        _open = new int[Count];
    }

    static float FixedWidth(ColumnSpec spec, ReadOnlySpan<float> autoWidths, int index) =>
        Limit(spec, spec.Length.Kind == TableLengthKind.Auto ? autoWidths[index] : spec.Length.Value);

    static int LeftPinCount(ReadOnlySpan<ColumnSpec> specs)
    {
        var count = 0;
        while (count < specs.Length && specs[count].Pin == TablePin.Left)
        {
            count++;
        }
        return count;
    }

    static int RightPinStart(ReadOnlySpan<ColumnSpec> specs, int leftCount)
    {
        var start = specs.Length;
        while (start > leftCount && specs[start - 1].Pin == TablePin.Right)
        {
            start--;
        }
        return start;
    }

    /// <summary>
    /// The scrolling columns whose cells touch the space the pinned columns leave in view, widened by
    /// <paramref name="overscan"/> on each side. Pinned columns are not in the window; they are always built.
    /// </summary>
    /// <param name="scrollX">How far the scrolling columns are scrolled sideways.</param>
    /// <param name="viewportWidth">The width the whole band shows, pinned columns included.</param>
    /// <param name="overscan">Columns kept built beyond each edge.</param>
    public (int First, int Last) Window(float scrollX, float viewportWidth, int overscan)
    {
        var origin = Offsets[LeftCount];
        var scrollWidth = viewportWidth - LeftWidth - RightWidth;
        var first = LeftCount;
        while (first < RightStart - 1 && Offsets[first + 1] - origin <= scrollX)
        {
            first++;
        }

        var last = first + 1;
        while (last < RightStart && Offsets[last] - origin < scrollX + scrollWidth)
        {
            last++;
        }

        return (Math.Max(LeftCount, first - overscan), Math.Min(RightStart, last + overscan));
    }

    /// <summary>
    /// The column under <paramref name="x"/>, measured from the band's left edge as shown, or -1 when none is.
    /// Left-pinned columns stay put, right-pinned ones sit flush right, and scrolling ones show only between them.
    /// </summary>
    /// <param name="x">The horizontal position in viewport coordinates.</param>
    /// <param name="scrollX">How far the scrolling columns are scrolled sideways.</param>
    /// <param name="viewportWidth">The width the whole band shows, pinned columns included.</param>
    public int IndexAt(float x, float scrollX, float viewportWidth)
    {
        if (Count == 0 || x < 0f || x >= viewportWidth)
        {
            return -1;
        }

        if (x < LeftWidth)
        {
            return Find(x, 0, LeftCount);
        }

        var rightEdge = viewportWidth - RightWidth;
        if (x >= rightEdge)
        {
            return Find(x - rightEdge + Offsets[RightStart], RightStart, Count);
        }

        return Find(x + scrollX, LeftCount, RightStart);
    }

    /// <summary>
    /// The on-screen x and width of a column in viewport coordinates. A scrolling column's bounds are not
    /// clipped to the space between the pinned groups; the caller clips.
    /// </summary>
    /// <param name="index">The column.</param>
    /// <param name="scrollX">How far the scrolling columns are scrolled sideways.</param>
    /// <param name="viewportWidth">The width the whole band shows, pinned columns included.</param>
    public (float X, float Width) Bounds(int index, float scrollX, float viewportWidth)
    {
        var width = Widths[index];
        if (index < LeftCount)
        {
            return (Offsets[index], width);
        }

        if (index >= RightStart)
        {
            return (viewportWidth - RightWidth + Offsets[index] - Offsets[RightStart], width);
        }

        return (Offsets[index] - scrollX, width);
    }

    /// <summary>The column in [from, to) whose span holds <paramref name="position"/>, or -1.</summary>
    int Find(float position, int from, int to)
    {
        var low = from;
        var high = to - 1;
        var found = -1;
        while (low <= high)
        {
            var mid = low + (high - low) / 2;
            if (Offsets[mid] <= position)
            {
                found = mid;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        return found >= 0 && position < Offsets[found + 1] ? found : -1;
    }

    static float Limit(ColumnSpec spec, float width) =>
        Math.Clamp(width, spec.MinWidth, Math.Max(spec.MinWidth, spec.MaxWidth));

    /// <summary>
    /// Splits <paramref name="free"/> among the star columns listed in the open array. When the limits move the
    /// total, the columns that broke the limit in the dominant direction are pinned at it and the rest are
    /// shared again.
    /// </summary>
    void ShareStars(int openCount, float free)
    {
        while (openCount > 0)
        {
            var weight = StarWeight(openCount);
            var correction = StarCorrection(openCount, free, weight);
            if (Math.Abs(correction) < Tolerance)
            {
                break;
            }

            PinLimitedStars(ref openCount, ref free, weight, correction);
        }

        var remaining = StarWeight(openCount);
        for (var k = 0; k < openCount; k++)
        {
            var i = _open[k];
            Widths[i] = Share(_specs[i].Length, free, remaining);
        }
    }

    float StarWeight(int openCount)
    {
        var weight = 0f;
        for (var k = 0; k < openCount; k++)
        {
            weight += _specs[_open[k]].Length.Value;
        }
        return weight;
    }

    float StarCorrection(int openCount, float free, float weight)
    {
        var correction = 0f;
        for (var k = 0; k < openCount; k++)
        {
            var spec = _specs[_open[k]];
            var share = Share(spec.Length, free, weight);
            correction += Limit(spec, share) - share;
        }
        return correction;
    }

    /// <summary>Pins every open star column whose limit lies on the side the correction pushes toward.</summary>
    void PinLimitedStars(ref int openCount, ref float free, float weight, float correction)
    {
        for (var k = openCount - 1; k >= 0; k--)
        {
            var i = _open[k];
            var spec = _specs[i];
            var share = Share(spec.Length, free, weight);
            var limited = Limit(spec, share);
            if (correction > 0f ? limited <= share : limited >= share)
            {
                continue;
            }

            Widths[i] = limited;
            free -= limited;
            Array.Copy(_open, k + 1, _open, k, openCount - k - 1);
            openCount--;
        }
    }

    static float Share(TableLength length, float free, float weight) =>
        Math.Max(0f, free) * length.Value / weight;
}
