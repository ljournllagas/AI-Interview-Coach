using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using InterviewCoach.Application.Diagnostics;

namespace InterviewCoach.Infrastructure.Diagnostics;

/// <summary>
/// One JSON object per stdout line so Cloud Logging parses voice events into jsonPayload.
/// Free-form exception text is capped and token-like query values are redacted.
/// </summary>
public sealed partial class JsonVoiceEventLog(TimeProvider clock, TextWriter? output = null) : IVoiceEventLog
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly TextWriter _output = output ?? Console.Out;
    private readonly object _gate = new();

    public void Write(
        string source,
        string level,
        string eventName,
        object fields,
        Exception? exception = null,
        DateTimeOffset? timestamp = null)
    {
        var eventNode = JsonSerializer.SerializeToNode(fields, fields.GetType(), Options) as JsonObject
            ?? new JsonObject();
        Scrub(eventNode);
        eventNode["ts"] = (timestamp ?? clock.GetUtcNow()).ToString("O", CultureInfo.InvariantCulture);
        eventNode["level"] = level;
        eventNode["source"] = source;
        eventNode["event"] = eventName;

        if (exception is not null)
        {
            eventNode["exceptionType"] = exception.GetType().FullName;
            eventNode["exceptionMessage"] = Clean(exception.Message, 500);
            eventNode["stackTrace"] = Clean(exception.StackTrace ?? string.Empty, 4000);
        }

        var line = eventNode.ToJsonString(Options);
        lock (_gate)
        {
            _output.WriteLine(line);
            _output.Flush();
        }
    }

    private static void Scrub(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            foreach (var key in obj.Select(property => property.Key).ToList())
            {
                if (obj[key] is JsonValue value && value.TryGetValue<string>(out var text))
                {
                    obj[key] = SecretPattern().Replace(text, "$1=[redacted]");
                }
                else
                {
                    Scrub(obj[key]);
                }
            }
        }
        else if (node is JsonArray array)
        {
            for (var index = 0; index < array.Count; index += 1)
            {
                if (array[index] is JsonValue value && value.TryGetValue<string>(out var text))
                {
                    array[index] = SecretPattern().Replace(text, "$1=[redacted]");
                }
                else
                {
                    Scrub(array[index]);
                }
            }
        }
    }

    private static string Clean(string value, int maxLength)
    {
        var redacted = SecretPattern().Replace(value ?? string.Empty, "$1=[redacted]");
        return redacted.Length <= maxLength ? redacted : redacted[..maxLength];
    }

    [GeneratedRegex(@"(?i)\b(access_token|api_key|apikey|key|token|secret)=[^&\s""']+")]
    private static partial Regex SecretPattern();
}
