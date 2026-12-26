using MASS4.Timeline;

namespace Example05;

/// <summary>Controls the scene's looping playhead with a monotonic clock.</summary>
sealed class SceneTransport(TimeProvider clock, TimelineTime duration)
{
    TimelineTime _anchor;
    TimelineTime _duration = duration;
    long _startedAt;
    double _speed = 1;

    internal bool IsPlaying { get; private set; }
    internal TimelineTime Position => PositionAt(clock.GetTimestamp());

    internal void Seek(TimelineTime time)
    {
        _anchor = time < TimelineTime.Zero ? TimelineTime.Zero : time;
        _startedAt = clock.GetTimestamp();
    }

    internal void Stop()
    {
        IsPlaying = false;
        Seek(TimelineTime.Zero);
    }

    internal void TogglePlayback()
    {
        var now = clock.GetTimestamp();
        _anchor = PositionAt(now);
        _startedAt = now;
        IsPlaying = !IsPlaying;
    }

    internal void SetSpeed(double speed)
    {
        Reanchor();
        _speed = speed;
    }

    internal void SetDuration(TimelineTime duration)
    {
        if (_duration == duration)
        {
            return;
        }

        Reanchor();
        _duration = duration;
    }

    void Reanchor()
    {
        var now = clock.GetTimestamp();
        _anchor = PositionAt(now);
        _startedAt = now;
    }

    TimelineTime PositionAt(long timestamp)
    {
        if (!IsPlaying || _duration <= TimelineTime.Zero)
        {
            return _anchor;
        }

        var elapsed = clock.GetElapsedTime(_startedAt, timestamp).TotalSeconds;
        var position = _anchor.TotalSeconds + elapsed * _speed;
        return TimelineTime.FromSeconds(position % _duration.TotalSeconds);
    }
}
