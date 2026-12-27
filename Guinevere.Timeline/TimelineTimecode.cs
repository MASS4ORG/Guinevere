using System.Globalization;
using System.Numerics;
using JetBrains.Annotations;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Formats frame indices as SMPTE timecode for timeline labels and transport readouts.</summary>
[PublicAPI]
public static class TimelineTimecode
{
    /// <summary>Formats a signed frame index as HH:MM:SS:FF, or HH:MM:SS;FF for supported drop-frame rates.</summary>
    /// <param name="frame">The zero-based frame index; negative indices receive a leading minus sign.</param>
    /// <param name="frameRate">The rational frame rate used to choose the nominal timecode base.</param>
    /// <param name="dropFrame">Whether to apply SMPTE drop-frame numbering.</param>
    /// <returns>The formatted timecode with hours that expand beyond two digits when needed.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The rate is uninitialized or drop-frame is requested for an unsupported rate.</exception>
    [PublicAPI]
    public static string Format(long frame, TimelineFrameRate frameRate, bool dropFrame = false)
    {
        var nominal = NominalRate(frameRate);
        var dropped = dropFrame ? DropCount(frameRate, nominal) : 0;
        return FormatFrameIndex(new BigInteger(frame), nominal, dropped);
    }

    /// <summary>Converts exact timeline time to the nearest frame and formats it as SMPTE timecode.</summary>
    /// <param name="time">The exact timeline time in seconds.</param>
    /// <param name="frameRate">The rational frame rate used for conversion and nominal timecode base.</param>
    /// <param name="dropFrame">Whether to apply SMPTE drop-frame numbering.</param>
    /// <returns>The formatted timecode; midpoint frame values round to the even frame index.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The rate is uninitialized or drop-frame is requested for an unsupported rate.</exception>
    [PublicAPI]
    public static string Format(TimelineTime time, TimelineFrameRate frameRate, bool dropFrame = false)
    {
        var nominal = NominalRate(frameRate);
        var dropped = dropFrame ? DropCount(frameRate, nominal) : 0;
        var numerator = (BigInteger)time.Numerator * frameRate.Numerator;
        var denominator = (BigInteger)time.Denominator * frameRate.Denominator;
        var frameIndex = BigInteger.DivRem(BigInteger.Abs(numerator), denominator, out var remainder);
        var twiceRemainder = remainder * 2;
        if (twiceRemainder > denominator || (twiceRemainder == denominator && !frameIndex.IsEven))
        {
            frameIndex++;
        }

        return FormatFrameIndex(numerator.Sign < 0 ? -frameIndex : frameIndex, nominal, dropped);
    }

    static int NominalRate(TimelineFrameRate frameRate)
    {
        if (frameRate.Numerator <= 0 || frameRate.Denominator <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(frameRate));
        }

        var nominal = checked((int)Math.Round((double)frameRate.Numerator / frameRate.Denominator,
            MidpointRounding.AwayFromZero));
        return nominal > 0 ? nominal : throw new ArgumentOutOfRangeException(nameof(frameRate));
    }

    static string FormatFrameIndex(BigInteger frame, int nominal, int dropped)
    {
        var absolute = BigInteger.Abs(frame);
        if (dropped > 0)
        {
            var framesPerTenMinutes = nominal * 600L - dropped * 9L;
            var framesPerMinute = nominal * 60L - dropped;
            var tenMinuteBlocks = absolute / framesPerTenMinutes;
            var remainder = absolute % framesPerTenMinutes;
            var extraMinutes = BigInteger.Max(BigInteger.Zero,
                (remainder - dropped) / framesPerMinute);
            absolute += tenMinuteBlocks * dropped * 9 + extraMinutes * dropped;
        }

        var framesPerHour = (BigInteger)nominal * 3600;
        var hours = absolute / framesPerHour;
        var withinHour = absolute % framesPerHour;
        var minutes = withinHour / (nominal * 60L);
        var withinMinute = withinHour % (nominal * 60L);
        var seconds = withinMinute / nominal;
        var framePart = withinMinute % nominal;
        var sign = frame.Sign < 0 ? "-" : string.Empty;
        var separator = dropped > 0 ? ';' : ':';
        return string.Create(CultureInfo.InvariantCulture,
            $"{sign}{hours:00}:{minutes:00}:{seconds:00}{separator}{framePart:00}");
    }

    static int DropCount(TimelineFrameRate rate, int nominal)
    {
        if (nominal == 30 && rate.Numerator == 30000 && rate.Denominator == 1001)
        {
            return 2;
        }

        if (nominal == 60 && rate.Numerator == 60000 && rate.Denominator == 1001)
        {
            return 4;
        }

        throw new ArgumentOutOfRangeException(nameof(rate), "Drop-frame timecode requires 30000/1001 or 60000/1001 fps.");
    }
}
