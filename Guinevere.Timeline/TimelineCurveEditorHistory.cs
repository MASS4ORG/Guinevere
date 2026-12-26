using System.Collections.Immutable;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>A scalar channel displayed by the curve editor.</summary>
public sealed record TimelineCurveChannel(Guid Id, string Name, TimelineCurve<double> Curve)
{
    /// <summary>Gets the value interpolation used when edits rebuild this channel.</summary>
    public ITimelineValueSemantics<double> Semantics { get; init; } = Curve.ValueSemantics;
}

/// <summary>Persistent, transactional curve edits shared by keyframe views.</summary>
public sealed class TimelineCurveEditorHistory
{
    readonly Stack<ImmutableArray<TimelineCurveChannel>> _undo = new();
    readonly Stack<ImmutableArray<TimelineCurveChannel>> _redo = new();
    ImmutableArray<(Guid Channel, TimelineKeyframe<double> Key)> _clipboard = [];

    /// <summary>Creates history for channels with unique identities.</summary>
    public TimelineCurveEditorHistory(IEnumerable<TimelineCurveChannel> channels)
    {
        Channels = [.. channels];
        if (Channels.Select(static c => c.Id).Distinct().Count() != Channels.Length)
        {
            throw new ArgumentException("Channel identities must be unique.", nameof(channels));
        }
    }

    /// <summary>Gets the current immutable channel snapshot.</summary>
    public ImmutableArray<TimelineCurveChannel> Channels { get; private set; }
    /// <summary>Gets whether an edit can be undone.</summary>
    public bool CanUndo => _undo.Count > 0;
    /// <summary>Gets whether an edit can be redone.</summary>
    public bool CanRedo => _redo.Count > 0;

    /// <summary>Applies an edit atomically after validating all channel key times.</summary>
    public void Execute(Func<ImmutableArray<TimelineCurveChannel>, ImmutableArray<TimelineCurveChannel>> edit)
    {
        var next = edit(Channels);
        if (next.IsDefault || next.Select(static c => c.Id).Distinct().Count() != next.Length)
        {
            throw new ArgumentException("Invalid channel snapshot.", nameof(edit));
        }

        if (next.SequenceEqual(Channels))
        {
            return;
        }

        _undo.Push(Channels);
        Channels = next;
        _redo.Clear();
    }

    /// <summary>Restores the preceding snapshot.</summary>
    public void Undo() { if (_undo.TryPop(out var value)) { _redo.Push(Channels); Channels = value; } }
    /// <summary>Restores the next snapshot.</summary>
    public void Redo() { if (_redo.TryPop(out var value)) { _undo.Push(Channels); Channels = value; } }

    /// <summary>Copies the selected keys to the internal clipboard.</summary>
    public void Copy(TimelineKeySelection selection) => _clipboard = [.. Channels.SelectMany(c
        => c.Curve.Keys.Where(k => selection.Contains(new(c.Id, k.Time))).Select(k => (c.Id, k)))];

    /// <summary>Pastes copied keys at a new start time, rejecting duplicate times atomically.</summary>
    public void Paste(TimelineTime start, TimelineKeySelection selection)
    {
        if (_clipboard.IsEmpty)
        {
            return;
        }

        var origin = _clipboard.Min(item => item.Key.Time);
        var pasted = _clipboard.Select(item => (item.Channel, Key: item.Key with
        {
            Time =
            start + (item.Key.Time - origin)
        }))
            .ToArray();
        Execute(channels => [.. channels.Select(c => Rebuild(c, c.Curve.Keys.Concat(
            pasted.Where(p => p.Channel == c.Id).Select(p => p.Key))))]);
        selection.Clear();
        foreach (var item in pasted)
        {
            selection.Add(new(item.Channel, item.Key.Time));
        }
    }

    /// <summary>Moves or scales selected key times and offsets their values in one transaction.</summary>
    public void Transform(TimelineKeySelection selection, TimelineTime origin, double scale, TimelineTime delta,
        double valueDelta = 0)
    {
        if (!double.IsFinite(scale) || scale <= 0 || !double.IsFinite(valueDelta))
        {
            throw new ArgumentOutOfRangeException(nameof(scale));
        }

        var replacement = new List<TimelineKeyId>();
        Execute(channels => [.. channels.Select(channel => Rebuild(channel, channel.Curve.Keys.Select(key =>
        {
            if (!selection.Contains(new(channel.Id, key.Time)))
            {
                return key;
            }

            var offset = key.Time - origin;
            var time = origin + (Math.Abs(scale - 1) < 1e-12 ? offset :
                TimelineTime.FromSeconds(offset.TotalSeconds * scale)) + delta;
            replacement.Add(new(channel.Id, time));
            return key with
            {
                Time = time,
                Value = key.Value + valueDelta,
                InTangent = key.InTangent / scale,
                OutTangent = key.OutTangent / scale
            };
        })))]);
        selection.Clear();
        selection.UnionWith(replacement);
    }

    /// <summary>Deletes selected keys, provided each affected channel retains a key.</summary>
    public void Delete(TimelineKeySelection selection)
    {
        Execute(channels => [.. channels.Select(c => Rebuild(c,
            c.Curve.Keys.Where(k => !selection.Contains(new(c.Id, k.Time)))))]);
        selection.Clear();
    }

    /// <summary>Changes a single key in one transaction.</summary>
    public void ChangeKey(TimelineKeyId id, Func<TimelineKeyframe<double>, TimelineKeyframe<double>> change) =>
        Execute(channels => [.. channels.Select(c => c.Id == id.ChannelId
            ? Rebuild(c, c.Curve.Keys.Select(k => k.Time == id.Time ? change(k) : k)) : c)]);

    /// <summary>Sets the outgoing interpolation of the selected keys.</summary>
    public void SetInterpolation(TimelineKeySelection selection, TimelineInterpolation interpolation) =>
        Execute(channels => [.. channels.Select(c => c.Curve.Keys.Any(k => selection.Contains(new(c.Id, k.Time)))
            ? Rebuild(c, c.Curve.Keys.Select(k => selection.Contains(new(c.Id, k.Time))
                ? k with { Interpolation = interpolation } : k)) : c)]);

    static TimelineCurveChannel Rebuild(TimelineCurveChannel channel, IEnumerable<TimelineKeyframe<double>> keys) =>
        channel with { Curve = new TimelineCurve<double>(keys, channel.Semantics) };
}
