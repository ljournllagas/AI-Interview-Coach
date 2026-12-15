using System.Text.Json;
using InterviewCoach.Application.Diagnostics;
using InterviewCoach.Infrastructure.Diagnostics;

namespace InterviewCoach.UnitTests.Diagnostics;

public sealed class VoiceDiagnosticsTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly Guid InterviewId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public void Ingest_normalizes_a_valid_client_event_and_redacts_secrets()
    {
        var log = new RecordingVoiceEventLog();
        var ingest = new VoiceDiagnosticsIngest(log, TimeProvider.System);
        var body = JsonSerializer.Serialize(new
        {
            events = new[]
            {
                new
                {
                    schemaVersion = 1,
                    appVersion = "build-1",
                    ts = "2026-12-15T10:00:00Z",
                    level = "warning",
                    source = "client",
                    @event = "voice.client.token.failed",
                    interviewId = InterviewId,
                    connectionId = "conn-1",
                    attempt = 2,
                    errorCode = "AI_PROVIDER",
                    message = new string('x', 400) + " access_token=secret-value",
                },
            },
        });

        ingest.Ingest(body, "owner@example.test");

        var recorded = Assert.Single(log.Events);
        Assert.Equal("client", recorded.Source);
        Assert.Equal("warning", recorded.Level);
        Assert.Equal("voice.client.token.failed", recorded.EventName);
        Assert.Equal(
            DateTimeOffset.Parse("2026-12-15T10:00:00Z"),
            recorded.Timestamp!.Value);
        Assert.Equal("build-1", recorded.Fields.GetProperty("appVersion").GetString());
        Assert.Equal(InterviewId, recorded.Fields.GetProperty("interviewId").GetGuid());
        Assert.Equal("conn-1", recorded.Fields.GetProperty("connectionId").GetString());
        Assert.Equal(2, recorded.Fields.GetProperty("attempt").GetInt32());
        Assert.DoesNotContain("secret-value", recorded.Fields.GetProperty("message").GetString());
        Assert.True(recorded.Fields.GetProperty("message").GetString()!.Length <= 300);
        Assert.True(recorded.Fields.TryGetProperty("receivedAt", out _));
    }

    [Fact]
    public void Ingest_drops_unknown_events_and_fields_and_logs_one_aggregate_warning()
    {
        var log = new RecordingVoiceEventLog();
        var ingest = new VoiceDiagnosticsIngest(log, TimeProvider.System);
        var body = JsonSerializer.Serialize(new
        {
            events = new object[]
            {
                new
                {
                    schemaVersion = 1,
                    appVersion = "build-1",
                    ts = "2026-12-15T10:00:00Z",
                    @event = "voice.client.not_a_real_event",
                    interviewId = InterviewId,
                },
                new Dictionary<string, object?>
                {
                    ["schemaVersion"] = 1,
                    ["appVersion"] = "build-1",
                    ["ts"] = "2026-12-15T10:00:00Z",
                    ["event"] = "voice.client.mic.requested",
                    ["interviewId"] = InterviewId,
                    ["transcript"] = "must not be logged",
                },
                new
                {
                    schemaVersion = 1,
                    appVersion = "build-1",
                    ts = "2026-12-15T10:00:01Z",
                    @event = "voice.client.mic.requested",
                    interviewId = InterviewId,
                },
            },
        });

        ingest.Ingest(body, "owner@example.test");

        Assert.Equal(2, log.Events.Count);
        var accepted = Assert.Single(log.Events, entry => entry.Source == "client");
        Assert.Equal("voice.client.mic.requested", accepted.EventName);
        var rejected = Assert.Single(log.Events, entry => entry.EventName == "voice.api.client_events.rejected");
        Assert.Equal("warning", rejected.Level);
        Assert.Equal(2, rejected.Fields.GetProperty("rejected").GetInt32());
        Assert.Equal(3, rejected.Fields.GetProperty("total").GetInt32());
        Assert.DoesNotContain("must not be logged", log.Events.SelectMany(entry => entry.RawFields).Aggregate(string.Empty, (a, b) => a + b));
    }

    [Fact]
    public void Ingest_caps_a_request_at_one_hundred_events_and_logs_the_overflow()
    {
        var log = new RecordingVoiceEventLog();
        var ingest = new VoiceDiagnosticsIngest(log, TimeProvider.System);

        ingest.Ingest(ValidBatch(105, InterviewId, "2026-12-15T10:00:00Z"), "owner@example.test");

        Assert.Equal(100, log.Events.Count(entry => entry.Source == "client"));
        var dropped = Assert.Single(log.Events, entry => entry.EventName == "voice.api.client_events.dropped");
        Assert.Equal("warning", dropped.Level);
        Assert.Equal(5, dropped.Fields.GetProperty("droppedCount").GetInt32());
        Assert.Equal("too_many_events", dropped.Fields.GetProperty("reason").GetString());
    }

    [Fact]
    public void Ingest_enforces_six_hundred_events_per_minute_per_interview()
    {
        var log = new RecordingVoiceEventLog();
        var ingest = new VoiceDiagnosticsIngest(log, new FixedTime(new DateTimeOffset(2026, 12, 15, 10, 0, 30, TimeSpan.Zero)));

        for (var batch = 0; batch < 6; batch += 1)
        {
            ingest.Ingest(ValidBatch(100, InterviewId, "2026-12-15T10:00:00Z"), "owner@example.test");
        }

        Assert.Equal(600, log.Events.Count(entry => entry.Source == "client"));

        ingest.Ingest(ValidBatch(100, InterviewId, "2026-12-15T10:00:01Z"), "owner@example.test");

        Assert.Equal(600, log.Events.Count(entry => entry.Source == "client"));
        var dropped = Assert.Single(log.Events, entry => entry.EventName == "voice.api.client_events.dropped");
        Assert.Equal("rate_limited", dropped.Fields.GetProperty("reason").GetString());
        Assert.Equal(100, dropped.Fields.GetProperty("droppedCount").GetInt32());
    }

    [Fact]
    public void RecordOversized_logs_an_aggregate_drop_without_logging_a_large_body()
    {
        var log = new RecordingVoiceEventLog();
        var ingest = new VoiceDiagnosticsIngest(log, TimeProvider.System);

        ingest.RecordOversized("owner@example.test");
        ingest.RecordOversized("owner@example.test");

        var dropped = Assert.Single(log.Events);
        Assert.Equal("voice.api.client_events.dropped", dropped.EventName);
        Assert.Equal("payload_too_large", dropped.Fields.GetProperty("reason").GetString());
    }

    [Fact]
    public void Json_voice_event_log_writes_one_flat_line_and_redacts_exception_text()
    {
        var writer = new StringWriter();
        var now = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
        var log = new JsonVoiceEventLog(new FixedTime(now), writer);

        log.Write(
            "api",
            "error",
            "voice.api.token.failed",
            new { interviewId = InterviewId, attempt = 2, message = "failed access_token=abc" },
            new InvalidOperationException("provider failed token=secret"),
            now);

        var line = writer.ToString().Trim();
        Assert.DoesNotContain('\n', line);
        using var document = JsonDocument.Parse(line);
        var root = document.RootElement;
        Assert.Equal("api", root.GetProperty("source").GetString());
        Assert.Equal("error", root.GetProperty("level").GetString());
        Assert.Equal("voice.api.token.failed", root.GetProperty("event").GetString());
        Assert.Equal("2026-12-15T10:00:00.0000000+00:00", root.GetProperty("ts").GetString());
        Assert.Equal(InterviewId, root.GetProperty("interviewId").GetGuid());
        Assert.Equal(2, root.GetProperty("attempt").GetInt32());
        Assert.DoesNotContain("abc", root.GetProperty("message").GetString());
        Assert.Equal("System.InvalidOperationException", root.GetProperty("exceptionType").GetString());
        Assert.Contains("[redacted]", root.GetProperty("exceptionMessage").GetString());
        Assert.False(root.TryGetProperty("data", out _));
    }

    private static string ValidBatch(int count, Guid interviewId, string timestamp) =>
        JsonSerializer.Serialize(new
        {
            events = Enumerable.Range(0, count).Select(_ => new
            {
                schemaVersion = 1,
                appVersion = "build-1",
                ts = timestamp,
                level = "info",
                source = "client",
                @event = "voice.client.session.health",
                interviewId,
                audioFramesSent = 1,
            }),
        });

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed record RecordedVoiceEvent(
        string Source,
        string Level,
        string EventName,
        JsonElement Fields,
        IReadOnlyList<string> RawFields,
        Exception? Exception,
        DateTimeOffset? Timestamp);

    private sealed class RecordingVoiceEventLog : IVoiceEventLog
    {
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
            var raw = JsonSerializer.Serialize(fields, fields.GetType(), JsonOptions);
            var node = JsonSerializer.Deserialize<JsonElement>(raw);
            var rawFields = node.EnumerateObject().Select(property => property.Name).ToList();
            lock (_gate)
            {
                _events.Add(new RecordedVoiceEvent(source, level, eventName, node, rawFields, exception, timestamp));
            }
        }
    }
}
