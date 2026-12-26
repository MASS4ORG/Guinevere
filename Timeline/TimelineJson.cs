using System.Text.Json;
using System.Text.Json.Serialization;

namespace MASS4.Timeline;

/// <summary>Serializes versioned documents, including optional clip blend envelopes; payloads are stored separately.</summary>
public static class TimelineJson
{
    static readonly JsonSerializerOptions Options = CreateOptions();
    sealed record Envelope(int Version, TimelineDocument Document);
    static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions { MaxDepth = 128 };
        options.Converters.Add(new TimeConverter());
        return options;
    }
    /// <summary>Writes a validated document in the current format.</summary>
    public static string Serialize(TimelineDocument document)
    {
        TimelineValidation.Validate(document);
        return JsonSerializer.Serialize(new Envelope(1, document), Options);
    }
    /// <summary>Reads and validates a document within the supplied character limit.</summary>
    public static TimelineDocument Deserialize(string json, int maxCharacters = 10_000_000)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (maxCharacters <= 0 || json.Length > maxCharacters)
        {
            throw new ArgumentException("Document exceeds the import limit.");
        }

        var envelope = JsonSerializer.Deserialize<Envelope>(json, Options) ??
            throw new JsonException("Missing document.");
        if (envelope.Version != 1 || envelope.Document is null)
        {
            throw new JsonException("Unsupported document version.");
        }

        TimelineValidation.Validate(envelope.Document);
        return envelope.Document;
    }
    sealed class TimeConverter : JsonConverter<TimelineTime>
    {
        /// <summary>Converts the timeline time value.</summary>
        public override TimelineTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartArray || !reader.Read() || reader.TokenType !=
                JsonTokenType.Number)
            {
                throw new JsonException();
            }

            var numerator = reader.GetInt64();
            if (!reader.Read() || reader.TokenType != JsonTokenType.Number)
            {
                throw new JsonException();
            }

            var denominator = reader.GetInt64();
            return !reader.Read() || reader.TokenType != JsonTokenType.EndArray || denominator <= 0
                ? throw new JsonException()
                : new TimelineTime(numerator, denominator);
        }
        /// <summary>Converts the timeline time value.</summary>
        public override void Write(Utf8JsonWriter writer, TimelineTime value, JsonSerializerOptions options)
        {
            writer.WriteStartArray();
            writer.WriteNumberValue(value.Numerator);
            writer.WriteNumberValue(value.Denominator);
            writer.WriteEndArray();
        }
    }
}
