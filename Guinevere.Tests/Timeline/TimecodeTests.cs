using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks SMPTE non-drop and drop-frame label boundaries.</summary>
public sealed class TimecodeTests
{
    /// <summary>Non-drop timecode uses signed frame indices and expands hours past two digits.</summary>
    [Theory]
    [InlineData(0, 24, "00:00:00:00")]
    [InlineData(-1, 24, "-00:00:00:01")]
    [InlineData(87887, 24, "01:01:01:23")]
    [InlineData(2_073_600, 24, "24:00:00:00")]
    public void FormatsNonDropFrames(long frame, long rate, string expected)
        => Assert.Equal(expected, TimelineTimecode.Format(frame, new TimelineFrameRate(rate)));

    /// <summary>Drop-frame numbering skips labels at minute and ten-minute boundaries.</summary>
    [Theory]
    [InlineData(1799, 30000, 1001, "00:00:59;29")]
    [InlineData(1800, 30000, 1001, "00:01:00;02")]
    [InlineData(17982, 30000, 1001, "00:10:00;00")]
    [InlineData(3599, 60000, 1001, "00:00:59;59")]
    [InlineData(3600, 60000, 1001, "00:01:00;04")]
    [InlineData(35964, 60000, 1001, "00:10:00;00")]
    [InlineData(107892, 30000, 1001, "01:00:00;00")]
    public void FormatsDropFrameBoundaries(long frame, long numerator, long denominator, string expected)
        => Assert.Equal(expected,
            TimelineTimecode.Format(frame, new TimelineFrameRate(numerator, denominator), true));

    /// <summary>Exact rational time converts to the nearest frame with ties rounded to even.</summary>
    [Fact]
    public void ConvertsExactTimeToFrameIndex()
    {
        var rate = new TimelineFrameRate(30000, 1001);
        Assert.Equal("00:01:00;02", TimelineTimecode.Format(new TimelineTime(1800 * 1001, 30000), rate, true));
        Assert.Equal("00:00:00:00", TimelineTimecode.Format(new TimelineTime(1, 48), new TimelineFrameRate(24)));
        Assert.Equal("00:00:00:02", TimelineTimecode.Format(new TimelineTime(1, 16), new TimelineFrameRate(24)));
        Assert.Equal("-00:00:00:01", TimelineTimecode.Format(new TimelineTime(-1, 24), new TimelineFrameRate(24)));
    }

    /// <summary>Drop-frame mode rejects rates that do not have a defined SMPTE convention.</summary>
    [Fact]
    public void RejectsUnsupportedDropFrameRates()
        => Assert.Throws<ArgumentOutOfRangeException>(static () =>
            TimelineTimecode.Format(0, new TimelineFrameRate(25), true));
}
