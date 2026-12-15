using System.Text.Json;
using InterviewCoach.Application.Diagnostics;

namespace InterviewCoach.IntegrationTests.Infrastructure;

public sealed record RecordedVoiceEvent(
    string Source,
    string Level,
    string EventName,
    JsonElement Fields,
    Exception? Exception,
    DateTimeOffset? Timestamp);

public sealed class RecordingVoiceEventLog : IVoiceEventLog
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly List<RecordedVoiceEvent> _events = [];
    private readonly object _gate = new();

    public IReadOnlyList<RecordedVoiceEvent> Events
    {
        get
        {
            lock (_gate)
            {
                return _events.ToList();
            }
        }
    }

    public void Write(
        string source,
        string level,
        string eventName,
        object fields,
        Exception? exception = null,
        DateTimeOffset? timestamp = null)
    {
        var node = JsonSerializer.SerializeToElement(fields, fields.GetType(), JsonOptions);
        lock (_gate)
        {
            _events.Add(new RecordedVoiceEvent(source, level, eventName, node, exception, timestamp));
        }
    }
}
