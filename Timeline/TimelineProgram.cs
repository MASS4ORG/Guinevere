using System.Collections.Immutable;

namespace MASS4.Timeline;

/// <summary>Connects typed payload curves to a host-owned destination without reflection.</summary>
public sealed class TimelineChannel<T> : ITimelineProgramChannel
{
    readonly Dictionary<string, TimelineCurve<T>> _sources = [];
    readonly ITimelineBinding<T> _binding;
    readonly Func<IEnumerable<(T Value, double Weight)>, T> _blend;

    /// <summary>Creates a channel with an explicit binding and a value-specific blending policy.</summary>
    public TimelineChannel(string bindingKey, ITimelineBinding<T> binding,
        Func<IEnumerable<(T Value, double Weight)>, T> blend)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bindingKey);
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(blend);
        BindingKey = bindingKey;
        _binding = binding;
        _blend = blend;
    }

    /// <summary>Gets the destination identifier used by timeline clips.</summary>
    public string BindingKey { get; }

    /// <summary>Registers or replaces a payload curve evaluated in clip source time.</summary>
    public void SetSource(string payloadKey, TimelineCurve<T> curve)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(payloadKey);
        ArgumentNullException.ThrowIfNull(curve);
        _sources[payloadKey] = curve;
    }

    /// <summary>Removes a source that the host no longer provides.</summary>
    public bool RemoveSource(string payloadKey) => _sources.Remove(payloadKey);

    Action? ITimelineProgramChannel.Prepare(ImmutableArray<TimelineSample> samples)
    {
        List<(T Value, double Weight)>? values = null;
        foreach (var sample in samples)
        {
            if (!string.Equals(sample.Clip.BindingKey, BindingKey, StringComparison.Ordinal) || sample.Weight <= 0)
            {
                continue;
            }
            if (sample.Clip.PayloadKey is not { } key || !_sources.TryGetValue(key, out var curve))
            {
                throw new KeyNotFoundException($"No payload curve for binding '{BindingKey}'.");
            }
            (values ??= []).Add((curve.Evaluate(sample.SourceTime), sample.Weight));
        }
        if (values is null)
        {
            return null;
        }
        var result = _blend(values);
        return () => _binding.Apply(result);
    }
}

/// <summary>Samples registered channels and applies their values on the calling thread.</summary>
public sealed class TimelineProgram
{
    readonly List<ITimelineProgramChannel> _channels = [];
    readonly HashSet<string> _bindings = [];

    /// <summary>Registers a single typed channel for a destination identifier.</summary>
    public void AddChannel<T>(TimelineChannel<T> channel)
    {
        ArgumentNullException.ThrowIfNull(channel);
        if (!_bindings.Add(channel.BindingKey))
        {
            throw new ArgumentException("A destination already has a registered channel.", nameof(channel));
        }
        _channels.Add(channel);
    }

    /// <summary>Evaluates an immutable document without dispatching markers or changing playback state.</summary>
    public void Evaluate(TimelineDocument document, TimelineTime time) => Apply(TimelineEvaluator.Sample(document,
        time));

    /// <summary>Applies samples from a flat document or a nested sequence resolver.</summary>
    public void Apply(ImmutableArray<TimelineSample> samples)
    {
        if (samples.IsDefault)
        {
            throw new ArgumentException("Samples must be initialized.", nameof(samples));
        }
        List<Action>? prepared = null;
        foreach (var channel in _channels)
        {
            if (channel.Prepare(samples) is { } apply)
            {
                (prepared ??= []).Add(apply);
            }
        }
        if (prepared is null)
        {
            return;
        }
        // Resolve every curve before calling host code, so an invalid payload cannot partially apply a preview.
        foreach (var apply in prepared)
        {
            apply();
        }
    }
}

interface ITimelineProgramChannel
{
    string BindingKey { get; }
    Action? Prepare(ImmutableArray<TimelineSample> samples);
}
