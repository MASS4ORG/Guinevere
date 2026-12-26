using Example05;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks the demo's playhead across speed changes, jumps, and project edits.</summary>
public sealed class SceneTransportTests
{
    /// <summary>Each speed starts from the previous playhead and scales elapsed time.</summary>
    [Theory]
    [InlineData(0.5, 5)]
    [InlineData(1, 6)]
    [InlineData(1.5, 7)]
    [InlineData(2, 8)]
    public void SpeedChangePreservesCurrentPosition(double speed, int afterTwoSeconds)
    {
        var clock = new ManualTimeProvider();
        var transport = new SceneTransport(clock, new TimelineTime(12, 1));
        transport.Seek(new TimelineTime(3, 1));
        transport.TogglePlayback();
        clock.Advance(1);
        transport.SetSpeed(speed);
        Assert.Equal(new TimelineTime(4, 1), transport.Position);

        clock.Advance(2);
        Assert.Equal(new TimelineTime(afterTwoSeconds, 1), transport.Position);
        transport.TogglePlayback();
        clock.Advance(4);
        Assert.Equal(new TimelineTime(afterTwoSeconds, 1), transport.Position);
    }

    /// <summary>Pausing and scrubbing retain exact frame time, and playback can reach newly authored content.</summary>
    [Fact]
    public void ExactScrubAndLongerProjectUseTheNewExtent()
    {
        var clock = new ManualTimeProvider();
        var transport = new SceneTransport(clock, new TimelineTime(6, 1));
        var frame = new TimelineFrameRate(30000, 1001).AtFrame(231);
        transport.Seek(frame);
        Assert.Equal(frame, transport.Position);

        transport.SetDuration(new TimelineTime(10, 1));
        transport.Seek(new TimelineTime(8, 1));
        transport.TogglePlayback();
        clock.Advance(1);
        Assert.Equal(new TimelineTime(9, 1), transport.Position);
        clock.Advance(2);
        Assert.Equal(new TimelineTime(1, 1), transport.Position);
        transport.Stop();
        Assert.Equal(TimelineTime.Zero, transport.Position);
        Assert.False(transport.IsPlaying);
    }

    sealed class ManualTimeProvider : TimeProvider
    {
        long _timestamp;

        /// <summary>Uses ticks as timestamps for deterministic playback tests.</summary>
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        /// <summary>Returns the test's current timestamp.</summary>
        public override long GetTimestamp() => _timestamp;

        internal void Advance(int seconds) => _timestamp += TimeSpan.FromSeconds(seconds).Ticks;
    }
}
