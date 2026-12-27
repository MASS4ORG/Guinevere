using MASS4.Timeline;

namespace Example05;

/// <summary>Controls the scene's playhead with a monotonic clock.</summary>
sealed class SceneTransport(TimeProvider clock, TimelineTime duration)
{
    TimelineTime _anchor;
    long _startedAt;
    double _speed = 1;
    bool _playing;
    bool _loop = true;

    /// <summary>Gets whether time advances; a non-looping playback stops at the end.</summary>
    internal bool IsPlaying => _playing && (_loop || PositionAt(clock.GetTimestamp()) < Duration);
    internal TimelineTime Position => PositionAt(clock.GetTimestamp());
    internal TimelineTime Duration { get; private set; } = duration;

    internal bool Loop
    {
        get => _loop;
        set
        {
            Reanchor();
            _loop = value;
        }
    }

    internal void Seek(TimelineTime time)
    {
        _playing = IsPlaying;
        _anchor = time < TimelineTime.Zero ? TimelineTime.Zero : time;
        _startedAt = clock.GetTimestamp();
    }

    internal void Stop()
    {
        _playing = false;
        Seek(TimelineTime.Zero);
    }

    internal void Pause()
    {
        Reanchor();
        _playing = false;
    }

    /// <summary>Starts or pauses playback; a pause lands on the time the snap returns.</summary>
    internal void TogglePlayback(Func<TimelineTime, TimelineTime>? snap = null)
    {
        if (IsPlaying)
        {
            Pause();
            Seek(snap?.Invoke(_anchor) ?? _anchor);
            return;
        }

        Reanchor();
        if (!_loop && _anchor >= Duration)
        {
            _anchor = TimelineTime.Zero;
        }
        _playing = true;
    }

    internal void SetSpeed(double speed)
    {
        Reanchor();
        _speed = speed;
    }

    internal void SetDuration(TimelineTime duration)
    {
        if (Duration == duration)
        {
            return;
        }

        Reanchor();
        Duration = duration;
    }

    void Reanchor()
    {
        var playing = IsPlaying;
        var now = clock.GetTimestamp();
        _anchor = PositionAt(now);
        _startedAt = now;
        _playing = playing;
    }

    TimelineTime PositionAt(long timestamp)
    {
        if (!_playing || Duration <= TimelineTime.Zero)
        {
            return _anchor;
        }

        var elapsed = clock.GetElapsedTime(_startedAt, timestamp).TotalSeconds;
        var position = _anchor.TotalSeconds + elapsed * _speed;
        if (_loop)
        {
            return TimelineTime.FromSeconds(position % Duration.TotalSeconds);
        }

        return position < Duration.TotalSeconds ? TimelineTime.FromSeconds(position) : Duration;
    }
}
