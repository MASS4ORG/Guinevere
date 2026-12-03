namespace Guinevere;

/// <summary>A component of an <see cref="Hsva"/> color, as edited by a one-dimensional strip.</summary>
public enum HsvChannel
{
    /// <summary>Hue, around the color circle.</summary>
    Hue,

    /// <summary>Saturation, from gray to the pure hue.</summary>
    Saturation,

    /// <summary>Value, from black to full brightness.</summary>
    Value,

    /// <summary>Alpha, from transparent to opaque.</summary>
    Alpha
}

/// <summary>
/// The pointer-to-color mapping of a color picker's areas and strips, so any drawn picker edits colors the same way.
/// All points and rects share one coordinate space.
/// </summary>
public static class ColorPickerGeometry
{
    /// <summary>Where a color sits on a saturation (left to right) and value (bottom to top) rectangle.</summary>
    public static Vector2 SaturationValuePoint(Rect area, Hsva value) =>
        new(area.X + Math.Clamp(value.S, 0f, 1f) * area.W, area.Y + (1f - Math.Clamp(value.V, 0f, 1f)) * area.H);

    /// <summary>Sets saturation and value from a point, clamped onto the rectangle; hue and alpha are kept.</summary>
    public static Hsva PickSaturationValue(Rect area, Vector2 point, Hsva value) =>
        value with
        {
            S = area.W > 0 ? Math.Clamp((point.X - area.X) / area.W, 0f, 1f) : value.S,
            V = area.H > 0 ? 1f - Math.Clamp((point.Y - area.Y) / area.H, 0f, 1f) : value.V
        };

    /// <summary>The disc a hue wheel fills inside <paramref name="area"/>: its center and radius.</summary>
    public static (Vector2 Center, float Radius) WheelDisc(Rect area) =>
        (new Vector2(area.X + area.W / 2f, area.Y + area.H / 2f), Math.Max(0f, Math.Min(area.W, area.H) / 2f));

    /// <summary>Where a color sits on a wheel with hue around the disc and saturation out from its center.</summary>
    public static Vector2 WheelPoint(Rect area, Hsva value)
    {
        var (center, radius) = WheelDisc(area);
        var angle = value.H * MathF.PI / 180f;
        var distance = Math.Clamp(value.S, 0f, 1f) * radius;
        return center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
    }

    /// <summary>Sets hue and saturation from a point, clamped to the disc; value and alpha are kept.</summary>
    public static Hsva PickWheel(Rect area, Vector2 point, Hsva value)
    {
        var (center, radius) = WheelDisc(area);
        if (radius <= 0)
        {
            return value;
        }

        var offset = point - center;
        var distance = offset.Length();
        if (distance < 0.0001f)
        {
            return value with { S = 0f };
        }

        var hue = MathF.Atan2(offset.Y, offset.X) * 180f / MathF.PI;
        return value with { H = hue < 0 ? hue + 360f : hue, S = Math.Min(1f, distance / radius) };
    }

    /// <summary>A point's position along a strip in [0, 1]; a vertical strip runs bottom to top.</summary>
    public static float StripFraction(Rect strip, Vector2 point, bool vertical) =>
        vertical
            ? strip.H > 0 ? 1f - (point.Y - strip.Y) / strip.H : 0f
            : strip.W > 0 ? (point.X - strip.X) / strip.W : 0f;

    /// <summary>A channel's position in [0, 1]; hue maps 0 to 360 degrees onto it.</summary>
    public static float ChannelFraction(Hsva value, HsvChannel channel) => channel switch
    {
        HsvChannel.Hue => value.H / 360f,
        HsvChannel.Saturation => value.S,
        HsvChannel.Value => value.V,
        _ => value.A
    };

    /// <summary>Sets one channel from a fraction, clamped; hue stops short of 360 so it does not wrap to red.</summary>
    public static Hsva WithChannel(Hsva value, HsvChannel channel, float fraction)
    {
        fraction = Math.Clamp(fraction, 0f, 1f);
        return channel switch
        {
            HsvChannel.Hue => value with { H = Math.Min(fraction * 360f, 359.9f) },
            HsvChannel.Saturation => value with { S = fraction },
            HsvChannel.Value => value with { V = fraction },
            _ => value with { A = fraction }
        };
    }
}
