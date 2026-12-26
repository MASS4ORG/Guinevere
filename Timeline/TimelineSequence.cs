using System.Collections.Immutable;

namespace MASS4.Timeline;

/// <summary>Resolves host-owned nested documents by payload key.</summary>
public interface ITimelineSequenceResolver
{
    /// <summary>Returns a nested document or null when the payload is not a sequence.</summary>
    TimelineDocument? Resolve(string payloadKey);
}

/// <summary>Samples nested sequences with explicit cycle and depth limits.</summary>
public static class TimelineSequence
{
    /// <summary>Returns samples in parent-first order with inherited weights.</summary>
    public static ImmutableArray<TimelineSample> Sample(TimelineDocument document, TimelineTime time,
        ITimelineSequenceResolver resolver, int maxDepth = 16)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        if (maxDepth is < 0 or > 64)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDepth));
        }

        var output = ImmutableArray.CreateBuilder<TimelineSample>();
        var active = new HashSet<TimelineDocument>(ReferenceEqualityComparer.Instance) { document };
        Visit(document, time, 1, 0, maxDepth, resolver, active, output);
        return output.ToImmutable();
    }
    static void Visit(TimelineDocument document, TimelineTime time, double weight, int depth, int maxDepth,
        ITimelineSequenceResolver resolver, HashSet<TimelineDocument> active,
            ImmutableArray<TimelineSample>.Builder output)
    {
        foreach (var sample in TimelineEvaluator.Sample(document, time))
        {
            var weighted = sample with { Weight = sample.Weight * weight };
            output.Add(weighted);
            if (sample.Clip.PayloadKey is not { } key || resolver.Resolve(key) is not { } nested)
            {
                continue;
            }

            if (depth >= maxDepth || !active.Add(nested))
            {
                throw new InvalidOperationException("Sequence cycle or depth limit exceeded.");
            }

            try { Visit(nested, sample.SourceTime, weighted.Weight, depth + 1, maxDepth, resolver, active, output); }
            finally { active.Remove(nested); }
        }
    }
}
