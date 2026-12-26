using System.Collections.Immutable;

namespace MASS4.Timeline;

/// <summary>An immutable timeline and its root tracks and markers.</summary>
public sealed record TimelineDocument
{
    /// <summary>Gets the root tracks.</summary>
    public ImmutableArray<TimelineTrack> Tracks { get; init; } = [];
    /// <summary>Gets the document markers.</summary>
    public ImmutableArray<TimelineMarker> Markers { get; init; } = [];
    /// <summary>Gets the named time regions.</summary>
    public ImmutableArray<TimelineRegion> Regions { get; init; } = [];
}

/// <summary>An immutable track that can contain clips and child tracks.</summary>
public sealed record TimelineTrack
{
    /// <summary>Gets the stable identity.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();
    /// <summary>Gets the display name.</summary>
    public string Name { get; init; } = string.Empty;
    /// <summary>Gets the clips.</summary>
    public ImmutableArray<TimelineClip> Clips { get; init; } = [];
    /// <summary>Gets the nested tracks.</summary>
    public ImmutableArray<TimelineTrack> Children { get; init; } = [];
    /// <summary>Gets whether evaluation skips this track and its children.</summary>
    public bool IsMuted { get; init; }
    /// <summary>Gets whether editing this track is prohibited.</summary>
    public bool IsLocked { get; init; }
}

/// <summary>A fade window and the clip's offset within it, in local timeline time.</summary>
public sealed record TimelineBlendEnvelope(TimelineTime Offset, TimelineTime Duration, TimelineTime FadeIn,
    TimelineTime FadeOut);

/// <summary>An immutable clip in timeline and source time.</summary>
public sealed record TimelineClip
{
    /// <summary>Gets the stable identity.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();
    /// <summary>Gets the display name.</summary>
    public string Name { get; init; } = string.Empty;
    /// <summary>Gets the timeline start.</summary>
    public TimelineTime Start { get; init; }
    /// <summary>Gets the timeline duration.</summary>
    public TimelineTime Duration { get; init; }
    /// <summary>Gets the source time at the timeline start.</summary>
    public TimelineTime SourceOffset { get; init; }
    /// <summary>Gets the source-time multiplier.</summary>
    public double PlaybackRate { get; init; } = 1;
    /// <summary>Gets an optional exact playback-rate numerator that takes precedence over PlaybackRate.</summary>
    public long? PlaybackRateNumerator { get; init; }
    /// <summary>Gets the positive denominator of the exact playback rate.</summary>
    public long PlaybackRateDenominator { get; init; } = 1;
    /// <summary>Gets the host binding identifier.</summary>
    public string? BindingKey { get; init; }
    /// <summary>Gets the host payload identifier.</summary>
    public string? PayloadKey { get; init; }
    /// <summary>Gets the visible fade-in duration; BlendEnvelope takes precedence after a split.</summary>
    public TimelineTime FadeIn { get; init; }
    /// <summary>Gets the visible fade-out duration; BlendEnvelope takes precedence after a split.</summary>
    public TimelineTime FadeOut { get; init; }
    /// <summary>Gets an optional original fade window retained across splits.</summary>
    public TimelineBlendEnvelope? BlendEnvelope { get; init; }
    /// <summary>Gets the contribution multiplier.</summary>
    public double Weight { get; init; } = 1;
    /// <summary>Gets the occupied half-open range.</summary>
    public TimelineRange Range => new(Start, Duration);
    /// <summary>Maps a timeline position to source time using the exact rate when supplied.</summary>
    public TimelineTime MapSourceTime(TimelineTime time)
    {
        var elapsed = time - Start;
        return PlaybackRateNumerator is { } numerator
            ? SourceOffset + elapsed.Scale(numerator, PlaybackRateDenominator)
            : Math.Abs(PlaybackRate - 1) < 1e-15
            ? SourceOffset + elapsed
            : SourceOffset + TimelineTime.FromSeconds(elapsed.TotalSeconds * PlaybackRate);
    }
}

/// <summary>A named event position in timeline time.</summary>
public sealed record TimelineMarker
{
    /// <summary>Gets the stable identity.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();
    /// <summary>Gets the display name.</summary>
    public string Name { get; init; } = string.Empty;
    /// <summary>Gets the marker position.</summary>
    public TimelineTime Time { get; init; }
}
