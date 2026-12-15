using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace InterviewCoach.Application.Diagnostics;

/// <summary>
/// Validates untrusted browser voice events against a strict allowlist, applies per-interview and
/// per-user minute caps, and forwards normalized events to the voice log as flat JSON.
/// </summary>
public sealed partial class VoiceDiagnosticsIngest(IVoiceEventLog log, TimeProvider clock)
{
    public const int MaxEventsPerRequest = 100;
    public const int MaxEventsPerMinute = 600;
    public const int MaxMessageLength = 300;
    public const int MaxStringFieldLength = 200;

    private static readonly HashSet<string> AllowedEvents = new(StringComparer.Ordinal)
    {
        "voice.client.connect.requested",
        "voice.client.consent.required",
        "voice.client.mic.requested",
        "voice.client.mic.granted",
        "voice.client.mic.denied",
        "voice.client.mic.capture.started",
        "voice.client.mic.capture.failed",
        "voice.client.token.requested",
        "voice.client.token.received",
        "voice.client.token.failed",
        "voice.client.socket.opening",
        "voice.client.socket.opened",
        "voice.client.setup.sent",
        "voice.client.setup.completed",
        "voice.client.setup.failed",
        "voice.client.kickoff.sent",
        "voice.client.resumption.updated",
        "voice.client.go_away",
        "voice.client.socket.closed",
        "voice.client.reconnect.scheduled",
        "voice.client.session.failed",
        "voice.client.transcript.posting",
        "voice.client.transcript.posted",
        "voice.client.transcript.post_failed",
        "voice.client.steering.received",
        "voice.client.steering.sent",
        "voice.client.answer.submitted",
        "voice.client.audio.playback_failed",
        "voice.client.mute.changed",
        "voice.client.pause.requested",
        "voice.client.pause.succeeded",
        "voice.client.pause.failed",
        "voice.client.continue_in_text.requested",
        "voice.client.continue_in_text.succeeded",
        "voice.client.continue_in_text.failed",
        "voice.client.end.requested",
        "voice.client.end.succeeded",
        "voice.client.end.failed",
        "voice.client.session.health",
        "voice.client.session.summary",
    };

    private static readonly HashSet<string> EnvelopeFields = new(StringComparer.Ordinal)
    {
        "schemaVersion",
        "appVersion",
        "ts",
        "level",
        "source",
        "event",
        "interviewId",
        "connectionId",
        "attempt",
        "turnIndex",
        "segmentId",
        "usageId",
        "errorCode",
        "errorName",
        "message",
    };

    private static readonly HashSet<string> AllowedDataFields = new(StringComparer.Ordinal)
    {
        "reason",
        "status",
        "state",
        "code",
        "closeCode",
        "delayMs",
        "latencyMs",
        "durationMs",
        "audioFramesSent",
        "audioFramesReceived",
        "audioChunksPlayed",
        "reconnectCount",
        "socketState",
        "queuedEvents",
        "droppedEvents",
        "segmentCount",
        "finalCount",
        "resumed",
        "hasHandle",
        "timeLeftMs",
        "muted",
        "received",
        "failures",
        "setupComplete",
        "steeringLength",
    };

    private static readonly HashSet<string> GrowthFields = new(StringComparer.Ordinal)
    {
        "attempt",
        "turnIndex",
        "status",
        "code",
        "closeCode",
        "delayMs",
        "latencyMs",
        "durationMs",
        "audioFramesSent",
        "audioFramesReceived",
        "audioChunksPlayed",
        "reconnectCount",
        "queuedEvents",
        "droppedEvents",
        "segmentCount",
        "finalCount",
        "timeLeftMs",
        "failures",
        "steeringLength",
    };

    private readonly object _gate = new();
    private readonly Dictionary<string, Window> _interviews = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Window> _users = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTimeOffset> _lastDropWarning = new(StringComparer.Ordinal);

    public void RecordOversized(string userKey)
    {
        var now = clock.GetUtcNow();
        if (ShouldWarnDrop($"oversized:{userKey}", now))
        {
            log.Write(
                "api",
                "warning",
                "voice.api.client_events.dropped",
                new
                {
                    reason = "payload_too_large",
                    droppedCount = 1,
                    limitPerMinute = MaxEventsPerMinute,
                },
                timestamp: now);
        }
    }

    public void Ingest(string body, string userKey)
    {
        var now = clock.GetUtcNow();
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 8 });
        }
        catch (JsonException)
        {
            WriteRejected(now, 1, "invalid_json");
            return;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("events", out var eventsElement)
                || eventsElement.ValueKind != JsonValueKind.Array)
            {
                WriteRejected(now, 1, "invalid_batch");
                return;
            }

            var total = eventsElement.GetArrayLength();
            var toProcess = Math.Min(total, MaxEventsPerRequest);
            var overflow = total - toProcess;
            var accepted = new List<NormalizedEvent>();
            var rejected = 0;
            string? firstFailure = null;
            var firstInterviewId = (Guid?)null;
            var firstConnectionId = (string?)null;
            var index = 0;

            foreach (var element in eventsElement.EnumerateArray())
            {
                if (index++ >= MaxEventsPerRequest)
                {
                    break;
                }

                if (TryNormalize(element, now, out var normalized, out var failure))
                {
                    accepted.Add(normalized!);
                    firstInterviewId ??= normalized!.InterviewId;
                    firstConnectionId ??= normalized!.ConnectionId;
                }
                else
                {
                    rejected += 1;
                    firstFailure ??= failure;
                }
            }

            if (overflow > 0)
            {
                LogDrop(firstInterviewId, firstConnectionId, "too_many_events", overflow, now);
            }

            if (rejected > 0)
            {
                WriteRejected(now, rejected, firstFailure ?? "invalid_event", total);
            }

            foreach (var group in accepted.GroupBy(item => item.InterviewId))
            {
                var allowed = Allow(group.Key, userKey, group.Count(), now);
                if (allowed <= 0)
                {
                    var sample = group.First();
                    LogDrop(
                        group.Key,
                        sample.ConnectionId,
                        "rate_limited",
                        group.Count(),
                        now);
                    continue;
                }

                var emitted = 0;
                foreach (var item in group)
                {
                    if (emitted++ >= allowed)
                    {
                        break;
                    }

                    log.Write(
                        "client",
                        item.Level,
                        item.EventName,
                        item.Fields,
                        timestamp: item.Timestamp);
                }

                if (allowed < group.Count())
                {
                    var sample = group.First();
                    LogDrop(
                        group.Key,
                        sample.ConnectionId,
                        "rate_limited",
                        group.Count() - allowed,
                        now);
                }
            }
        }
    }

    private int Allow(Guid interviewId, string userKey, int count, DateTimeOffset now)
    {
        lock (_gate)
        {
            var windowStart = new DateTimeOffset(
                now.Year,
                now.Month,
                now.Day,
                now.Hour,
                now.Minute,
                0,
                TimeSpan.Zero);
            var windowEnd = windowStart.AddMinutes(1);
            var interview = WindowFor(_interviews, interviewId.ToString("N"), windowStart, windowEnd);
            var user = WindowFor(_users, userKey, windowStart, windowEnd);
            var remaining = Math.Min(
                MaxEventsPerMinute - interview.Count,
                MaxEventsPerMinute - user.Count);
            var allowed = Math.Clamp(remaining, 0, count);
            interview.Count += count;
            user.Count += count;
            return allowed;
        }
    }

    private static Window WindowFor(
        Dictionary<string, Window> map,
        string key,
        DateTimeOffset windowStart,
        DateTimeOffset windowEnd)
    {
        if (!map.TryGetValue(key, out var window) || window.End <= windowStart)
        {
            window = new Window(windowEnd);
            map[key] = window;
        }

        // Keep the maps bounded if the process runs for a long time with many keys.
        if (map.Count > 10_000)
        {
            foreach (var stale in map.Where(entry => entry.Value.End <= windowStart).Select(entry => entry.Key).ToList())
            {
                map.Remove(stale);
            }
        }

        return window;
    }

    private bool ShouldWarnDrop(string key, DateTimeOffset now)
    {
        lock (_gate)
        {
            if (_lastDropWarning.TryGetValue(key, out var last) && now - last < TimeSpan.FromMinutes(1))
            {
                return false;
            }

            _lastDropWarning[key] = now;
            return true;
        }
    }

    private void LogDrop(
        Guid? interviewId,
        string? connectionId,
        string reason,
        int droppedCount,
        DateTimeOffset now)
    {
        if (droppedCount <= 0)
        {
            return;
        }

        var key = $"drop:{interviewId?.ToString("N") ?? "none"}:{reason}";
        if (!ShouldWarnDrop(key, now))
        {
            return;
        }

        log.Write(
            "api",
            "warning",
            "voice.api.client_events.dropped",
            new
            {
                interviewId,
                connectionId,
                reason,
                droppedCount,
                limitPerMinute = MaxEventsPerMinute,
            },
            timestamp: now);
    }

    private void WriteRejected(
        DateTimeOffset now,
        int rejected,
        string reason,
        int total = 1) =>
        log.Write(
            "api",
            "warning",
            "voice.api.client_events.rejected",
            new { rejected, total, reason },
            timestamp: now);

    private static bool TryNormalize(
        JsonElement element,
        DateTimeOffset now,
        out NormalizedEvent? normalized,
        out string failure)
    {
        normalized = null;
        failure = "invalid_event";
        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        string? eventName = null;
        var level = "info";
        string? source = null;
        var schemaVersion = 1;
        DateTimeOffset timestamp = default;
        var hasTimestamp = false;
        Guid interviewId = Guid.Empty;
        string? connectionId = null;
        int? attempt = null;
        int? turnIndex = null;
        Guid? segmentId = null;
        Guid? usageId = null;
        string? errorCode = null;
        string? errorName = null;
        string? message = null;
        string? appVersion = "unknown";
        var fields = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["schemaVersion"] = 1,
        };

        foreach (var property in element.EnumerateObject())
        {
            var name = property.Name;
            if (!EnvelopeFields.Contains(name) && !AllowedDataFields.Contains(name))
            {
                failure = "unknown_field";
                return false;
            }

            var value = property.Value;
            if (value.ValueKind == JsonValueKind.Null)
            {
                if (name == "interviewId" || name == "event" || name == "ts" || name == "schemaVersion")
                {
                    failure = "missing_required";
                    return false;
                }

                continue;
            }

            switch (name)
            {
                case "event":
                    if (value.ValueKind != JsonValueKind.String)
                    {
                        failure = "invalid_type";
                        return false;
                    }

                    eventName = value.GetString();
                    break;
                case "level":
                    if (value.ValueKind != JsonValueKind.String
                        || value.GetString() is not ("info" or "warning" or "error"))
                    {
                        failure = "invalid_level";
                        return false;
                    }

                    level = value.GetString()!;
                    break;
                case "source":
                    if (value.ValueKind != JsonValueKind.String || value.GetString() != "client")
                    {
                        failure = "invalid_source";
                        return false;
                    }

                    source = "client";
                    break;
                case "schemaVersion":
                    if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out schemaVersion)
                        || schemaVersion != 1)
                    {
                        failure = "unsupported_schema";
                        return false;
                    }

                    break;
                case "ts":
                    if (value.ValueKind != JsonValueKind.String
                        || !DateTimeOffset.TryParse(
                            value.GetString(),
                            CultureInfo.InvariantCulture,
                            DateTimeStyles.RoundtripKind,
                            out timestamp))
                    {
                        failure = "invalid_timestamp";
                        return false;
                    }

                    hasTimestamp = true;
                    break;
                case "interviewId":
                    if (value.ValueKind != JsonValueKind.String
                        || !Guid.TryParse(value.GetString(), out interviewId)
                        || interviewId == Guid.Empty)
                    {
                        failure = "invalid_interview";
                        return false;
                    }

                    break;
                case "appVersion":
                    if (value.ValueKind != JsonValueKind.String)
                    {
                        failure = "invalid_type";
                        return false;
                    }

                    appVersion = Sanitize(value.GetString()!, 80);
                    if (appVersion.Length == 0)
                    {
                        appVersion = "unknown";
                    }

                    break;
                case "connectionId":
                    if (value.ValueKind != JsonValueKind.String)
                    {
                        failure = "invalid_type";
                        return false;
                    }

                    connectionId = Sanitize(value.GetString()!, 100);
                    if (connectionId.Length == 0)
                    {
                        connectionId = null;
                    }

                    break;
                case "errorCode":
                    if (value.ValueKind != JsonValueKind.String)
                    {
                        failure = "invalid_type";
                        return false;
                    }

                    errorCode = Sanitize(value.GetString()!, 100);
                    if (errorCode.Length == 0)
                    {
                        errorCode = null;
                    }

                    break;
                case "errorName":
                    if (value.ValueKind != JsonValueKind.String)
                    {
                        failure = "invalid_type";
                        return false;
                    }

                    errorName = Sanitize(value.GetString()!, 100);
                    if (errorName.Length == 0)
                    {
                        errorName = null;
                    }

                    break;
                case "message":
                    if (value.ValueKind != JsonValueKind.String)
                    {
                        failure = "invalid_type";
                        return false;
                    }

                    message = Sanitize(value.GetString()!, MaxMessageLength);
                    if (message.Length == 0)
                    {
                        message = null;
                    }

                    break;
                case "attempt":
                    if (!TryReadNonNegativeInt(value, out var attemptValue))
                    {
                        failure = "invalid_type";
                        return false;
                    }

                    attempt = attemptValue;
                    break;
                case "turnIndex":
                    if (!TryReadNonNegativeInt(value, out var turnValue))
                    {
                        failure = "invalid_type";
                        return false;
                    }

                    turnIndex = turnValue;
                    break;
                case "segmentId":
                    if (value.ValueKind != JsonValueKind.String
                        || !Guid.TryParse(value.GetString(), out var parsedSegment)
                        || parsedSegment == Guid.Empty)
                    {
                        failure = "invalid_type";
                        return false;
                    }

                    segmentId = parsedSegment;
                    break;
                case "usageId":
                    if (value.ValueKind != JsonValueKind.String
                        || !Guid.TryParse(value.GetString(), out var parsedUsage)
                        || parsedUsage == Guid.Empty)
                    {
                        failure = "invalid_type";
                        return false;
                    }

                    usageId = parsedUsage;
                    break;
                default:
                    if (GrowthFields.Contains(name))
                    {
                        if (!TryReadNonNegativeInt(value, out var number))
                        {
                            failure = "invalid_type";
                            return false;
                        }

                        fields[name] = number;
                    }
                    else if (value.ValueKind == JsonValueKind.String)
                    {
                        fields[name] = Sanitize(value.GetString()!, MaxStringFieldLength);
                    }
                    else if (value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    {
                        fields[name] = value.GetBoolean();
                    }
                    else
                    {
                        failure = "invalid_type";
                        return false;
                    }

                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(eventName) || !AllowedEvents.Contains(eventName))
        {
            failure = "unknown_event";
            return false;
        }

        if (interviewId == Guid.Empty || !hasTimestamp)
        {
            failure = "missing_required";
            return false;
        }

        source ??= "client";
        if (source != "client")
        {
            failure = "invalid_source";
            return false;
        }

        fields["interviewId"] = interviewId;
        fields["appVersion"] = appVersion;
        if (connectionId is not null)
        {
            fields["connectionId"] = connectionId;
        }

        if (attempt is not null)
        {
            fields["attempt"] = attempt;
        }

        if (turnIndex is not null)
        {
            fields["turnIndex"] = turnIndex;
        }

        if (segmentId is not null)
        {
            fields["segmentId"] = segmentId;
        }

        if (usageId is not null)
        {
            fields["usageId"] = usageId;
        }

        if (errorCode is not null)
        {
            fields["errorCode"] = errorCode;
        }

        if (errorName is not null)
        {
            fields["errorName"] = errorName;
        }

        if (message is not null)
        {
            fields["message"] = message;
        }

        fields["receivedAt"] = now.ToString("O", CultureInfo.InvariantCulture);
        normalized = new NormalizedEvent(
            eventName,
            level,
            timestamp,
            interviewId,
            connectionId,
            fields);
        return true;
    }

    private static bool TryReadNonNegativeInt(JsonElement value, out int number)
    {
        number = 0;
        return value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out number)
            && number >= 0;
    }

    private static string Sanitize(string value, int maxLength)
    {
        var singleLine = value.Replace('\r', ' ').Replace('\n', ' ').Trim();
        var redacted = SecretPattern().Replace(singleLine, "$1=[redacted]");
        return redacted.Length <= maxLength ? redacted : redacted[..maxLength];
    }

    [GeneratedRegex(@"(?i)\b(access_token|api_key|apikey|key|token|secret)=[^&\s""']+")]
    private static partial Regex SecretPattern();

    private sealed class Window(DateTimeOffset end)
    {
        public DateTimeOffset End { get; } = end;

        public int Count { get; set; }
    }

    private sealed record NormalizedEvent(
        string EventName,
        string Level,
        DateTimeOffset Timestamp,
        Guid InterviewId,
        string? ConnectionId,
        Dictionary<string, object?> Fields);
}
