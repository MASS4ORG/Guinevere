namespace Guinevere;

/// <summary>
/// The index arithmetic of a roving tab stop, as in a segmented control or radio group: arrows along the group's axis,
/// Home and End, wrapping and skipping disabled items.
/// </summary>
public static class RovingFocus
{
    /// <summary>
    /// The enabled item reached from <paramref name="from"/> by <paramref name="step"/> (+1 or -1) while wrapping at
    /// the ends, or -1 when no item is enabled.
    /// </summary>
    public static int NextEnabled(ReadOnlySpan<bool> enabled, int from, int step)
    {
        for (var offset = 1; offset <= enabled.Length; offset++)
        {
            var index = ((from + (offset * step)) % enabled.Length + enabled.Length) % enabled.Length;
            if (enabled[index])
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>The first or last enabled item, or -1 when none is enabled.</summary>
    public static int EdgeEnabled(ReadOnlySpan<bool> enabled, bool last)
    {
        for (var i = 0; i < enabled.Length; i++)
        {
            var index = last ? enabled.Length - 1 - i : i;
            if (enabled[index])
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>-1 or +1 for the previous or next arrow along the group's axis, otherwise 0.</summary>
    public static int AxisStep(KeyboardKey key, bool vertical) => (key, vertical) switch
    {
        (KeyboardKey.Left, false) or (KeyboardKey.Up, true) => -1,
        (KeyboardKey.Right, false) or (KeyboardKey.Down, true) => 1,
        _ => 0
    };

    /// <summary>
    /// The item <paramref name="key"/> moves the tab stop to from <paramref name="active"/>, or -1 when the group
    /// leaves the key alone, as it does the cross-axis arrows.
    /// </summary>
    public static int TargetFor(KeyboardKey key, bool vertical, ReadOnlySpan<bool> enabled, int active)
    {
        var step = AxisStep(key, vertical);
        if (step != 0)
        {
            return NextEnabled(enabled, active, step);
        }

        return key switch
        {
            KeyboardKey.Home => EdgeEnabled(enabled, last: false),
            KeyboardKey.End => EdgeEnabled(enabled, last: true),
            _ => -1
        };
    }
}
