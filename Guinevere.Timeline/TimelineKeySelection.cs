using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Identifies a key by its channel and exact time.</summary>
public readonly record struct TimelineKeyId(Guid ChannelId, TimelineTime Time);

/// <summary>A selection shared by timeline keyframe views.</summary>
public sealed class TimelineKeySelection : HashSet<TimelineKeyId>
{
    /// <summary>Replaces the selection with one key.</summary>
    public void Select(TimelineKeyId key)
    {
        Clear();
        Add(key);
    }
}
