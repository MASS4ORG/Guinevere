using System.Text.Json;
using System.Text.Json.Serialization;

namespace MASS4.Timeline;

/// <summary>Describes the intended use of a named time region.</summary>
public enum TimelineRegionKind
{
    /// <summary>A selected range of time.</summary>
    Selection,
    /// <summary>A range intended for looping by the host.</summary>
    Loop,
    /// <summary>A range between in and out points.</summary>
    InOut,
    /// <summary>A host-defined range.</summary>
    Custom
}

/// <summary>A named, immutable range of timeline time.</summary>
public sealed record TimelineRegion
{
    /// <summary>Gets the stable identity.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();
    /// <summary>Gets the display name.</summary>
    public string Name { get; init; } = string.Empty;
    /// <summary>Gets the occupied range.</summary>
    [JsonConverter(typeof(TimelineRegionRangeConverter))]
    public TimelineRange Range { get; init; }
    /// <summary>Gets the intended use of the range.</summary>
    public TimelineRegionKind Kind { get; init; }
}

/// <summary>Serializes a region range using exact timeline times.</summary>
public sealed class TimelineRegionRangeConverter : JsonConverter<TimelineRange>
{
    /// <inheritdoc />
    public override TimelineRange Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var json = JsonDocument.ParseValue(ref reader);
        var root = json.RootElement;
        var start = root.GetProperty("Start").Deserialize<TimelineTime>(options);
        var duration = root.GetProperty("Duration").Deserialize<TimelineTime>(options);
        return new TimelineRange(start, duration);
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, TimelineRange value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("Start");
        JsonSerializer.Serialize(writer, value.Start, options);
        writer.WritePropertyName("Duration");
        JsonSerializer.Serialize(writer, value.Duration, options);
        writer.WriteEndObject();
    }
}

/// <summary>Provides immutable marker and region operations for timeline history.</summary>
public static class TimelineRegionEdits
{
    /// <summary>Adds a region to a document.</summary>
    public static TimelineDocument AddRegion(TimelineDocument document, TimelineRegion region)
    {
        ArgumentNullException.ThrowIfNull(region);
        var result = document with { Regions = document.Regions.Add(region) };
        TimelineValidation.Validate(result);
        return result;
    }

    /// <summary>Replaces a region with the same identity.</summary>
    public static TimelineDocument UpdateRegion(TimelineDocument document, TimelineRegion region)
    {
        ArgumentNullException.ThrowIfNull(region);
        var index = IndexOfRegion(document, region.Id);
        var result = document with { Regions = document.Regions.SetItem(index, region) };
        TimelineValidation.Validate(result);
        return result;
    }

    /// <summary>Deletes a region by identity.</summary>
    public static TimelineDocument DeleteRegion(TimelineDocument document, Guid id) =>
        document with { Regions = document.Regions.RemoveAt(IndexOfRegion(document, id)) };

    /// <summary>Adds a marker to a document.</summary>
    public static TimelineDocument AddMarker(TimelineDocument document, TimelineMarker marker)
    {
        ArgumentNullException.ThrowIfNull(marker);
        var result = document with { Markers = document.Markers.Add(marker) };
        TimelineValidation.Validate(result);
        return result;
    }

    /// <summary>Deletes a marker by identity.</summary>
    public static TimelineDocument DeleteMarker(TimelineDocument document, Guid id)
    {
        for (var i = 0; i < document.Markers.Length; i++)
        {
            if (document.Markers[i].Id == id)
            {
                return document with { Markers = document.Markers.RemoveAt(i) };
            }
        }

        throw new ArgumentException("Marker does not exist.", nameof(id));
    }

    static int IndexOfRegion(TimelineDocument document, Guid id)
    {
        for (var i = 0; i < document.Regions.Length; i++)
        {
            if (document.Regions[i].Id == id)
            {
                return i;
            }
        }

        throw new ArgumentException("Region does not exist.", nameof(id));
    }
}
