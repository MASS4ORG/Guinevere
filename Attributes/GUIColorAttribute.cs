namespace MASS4.Attributes;

/// <summary>
/// Tints the member's controls (text and surface); nested content inherits the tint, and a nested tint multiplies
/// into it.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method)]
public sealed class GuiColorAttribute : Attribute
{
    /// <summary>A tint from channels in 0–1.</summary>
    public GuiColorAttribute(float r, float g, float b, float a = 1f) => (R, G, B, A) = (r, g, b, a);

    /// <summary>
    /// A tint from hex, a named color, an RGB/RGBA value, or a color member name.
    /// </summary>
    public GuiColorAttribute(string hex)
    {
        var color = Parse(hex);
        if (color is null && !string.IsNullOrWhiteSpace(hex) && !hex.StartsWith('#')
            && !hex.StartsWith("RGB", StringComparison.OrdinalIgnoreCase))
        {
            Reference = hex;
        }
        (R, G, B, A) = color ?? (1f, 0f, 1f, 1f);
    }

    /// <summary>The name of a member that supplies a dynamic color, when present.</summary>
    public string? Reference { get; }

    /// <summary>Red, 0–1.</summary>
    public float R { get; }

    /// <summary>Green, 0–1.</summary>
    public float G { get; }

    /// <summary>Blue, 0–1.</summary>
    public float B { get; }

    /// <summary>Alpha, 0–1.</summary>
    public float A { get; }

    /// <summary>Parses hex, a named color or an RGB/RGBA value into channels in 0–1; false when it is none of these.</summary>
    /// <param name="text">The color text.</param>
    /// <param name="color">The parsed red, green, blue and alpha channels.</param>
    public static bool TryParseColor(string? text, out (float R, float G, float B, float A) color)
    {
        var parsed = Parse(text);
        color = parsed ?? default;
        return parsed is not null;
    }

    static (float, float, float, float)? Parse(string? hex) => ParseNamedOrRgb(hex) ?? ParseHex(hex);

    static (float, float, float, float)? ParseNamedOrRgb(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        if (TryNamedColor(text, out var named))
        {
            return named;
        }
        return TryRgbColor(text, out var rgb) ? rgb : null;
    }

    static (float, float, float, float)? ParseHex(string? hex)
    {
        var digits = hex?.TrimStart('#') ?? "";
        if (digits.Length is not (6 or 8) || !uint.TryParse(digits, System.Globalization.NumberStyles.HexNumber,
                null, out var value))
        {
            return null;
        }

        if (digits.Length == 6)
        {
            value = (value << 8) | 0xFF;
        }

        return ((value >> 24) / 255f, ((value >> 16) & 0xFF) / 255f, ((value >> 8) & 0xFF) / 255f,
            (value & 0xFF) / 255f);
    }

    static bool TryNamedColor(string text, out (float, float, float, float) result)
    {
        var named = System.Drawing.Color.FromName(text);
        result = (named.R / 255f, named.G / 255f, named.B / 255f, named.A / 255f);
        return named.IsKnownColor;
    }

    static bool TryRgbColor(string text, out (float, float, float, float) result)
    {
        result = default;
        var start = text.IndexOf('(');
        if (start < 0 || !text.EndsWith(')'))
        {
            return false;
        }
        var name = text[..start].Trim();
        var parts = text[(start + 1)..^1].Split(',');
        if (!IsRgbFunction(name, parts.Length) || !TryParseChannels(parts, out var channels))
        {
            return false;
        }
        result = (channels[0], channels[1], channels[2], channels[3]);
        return true;
    }

    static bool IsRgbFunction(string name, int count) =>
        name.Equals("RGB", StringComparison.OrdinalIgnoreCase) && count == 3
        || name.Equals("RGBA", StringComparison.OrdinalIgnoreCase) && count == 4;

    static bool TryParseChannels(string[] parts, out float[] channels)
    {
        channels = [0, 0, 0, 1];
        for (var index = 0; index < parts.Length; index++)
        {
            if (!TryParseChannel(parts[index], out channels[index]))
            {
                return false;
            }
        }
        return true;
    }

    static bool TryParseChannel(string text, out float channel) =>
        float.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
            out channel) && float.IsFinite(channel);
}
