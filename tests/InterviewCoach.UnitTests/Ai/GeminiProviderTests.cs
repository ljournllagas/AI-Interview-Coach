using System.Net;
using System.Text;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Settings;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Domain.Users;
using InterviewCoach.Infrastructure.Ai;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace InterviewCoach.UnitTests.Ai;

public sealed class GeminiProviderTests
{
    private const string ApiKey = "test-api-key";
    private const string Schema = """{"type":"object","properties":{"ok":{"type":"boolean"}},"required":["ok"]}""";
    private const string Valid = """{"ok":true}""";
    private const string Invalid = """{"nope":1}""";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Success_returns_value_and_records_one_row()
    {
        var ledger = new RecordingLedger();
        var provider = CreateProvider(new StubHandler(_ => Response(HttpStatusCode.OK, Reply(Valid))), ledger);

        var result = await provider.GenerateStructuredAsync<Answer>(Request(), Ct);

        Assert.True(result.Value.Ok);
        Assert.Equal("economy-model", result.ModelId);
        Assert.Equal(1, result.Attempts);

        var row = Assert.Single(ledger.Records);
        Assert.Equal("op1#1", row.OperationId);
        Assert.Equal(TaskAliases.TextEconomy, row.TaskAlias);
        Assert.Equal("economy-model", row.ModelId);
        Assert.Equal(10, row.InputTokens);
        Assert.Equal(5, row.OutputTokens);
        Assert.Equal(2, row.ThinkingTokens);
        Assert.Equal(
            """{"promptTokenCount":10,"candidatesTokenCount":5,"thoughtsTokenCount":2}""",
            row.UsageMetadataJson);
    }

    [Fact]
    public async Task Reusing_a_schema_across_calls_does_not_crash_the_second_call()
    {
        var ledger = new RecordingLedger();
        var handler = new StubHandler(_ => Response(HttpStatusCode.OK, Reply(Valid)));
        var provider = CreateProvider(handler, ledger);

        var first = await provider.GenerateStructuredAsync<Answer>(Request("op1"), Ct);
        var second = await provider.GenerateStructuredAsync<Answer>(Request("op2"), Ct);

        Assert.True(first.Value.Ok);
        Assert.True(second.Value.Ok);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task Invalid_then_repaired_records_two_rows()
    {
        var ledger = new RecordingLedger();
        var handler = new StubHandler(attempt => Response(
            HttpStatusCode.OK,
            Reply(attempt == 1 ? Invalid : """{"ok":false}""")));
        var provider = CreateProvider(handler, ledger);

        var result = await provider.GenerateStructuredAsync<Answer>(Request(), Ct);

        Assert.False(result.Value.Ok);
        Assert.Equal(2, result.Attempts);
        Assert.Equal(new[] { "op1#1", "op1#2" }, ledger.Records.Select(row => row.OperationId));
        Assert.Contains("Return only valid JSON", handler.Bodies[1]);
    }

    [Fact]
    public async Task Invalid_twice_throws_AiOutputInvalid()
    {
        var ledger = new RecordingLedger();
        var handler = new StubHandler(_ => Response(HttpStatusCode.OK, Reply(Invalid)));
        var provider = CreateProvider(handler, ledger);

        await Assert.ThrowsAsync<AiOutputInvalidException>(
            () => provider.GenerateStructuredAsync<Answer>(Request(), Ct));

        Assert.Equal(2, handler.Calls);
        Assert.Equal(2, ledger.Records.Count);
    }

    [Fact]
    public async Task Transient_429_then_success_retries()
    {
        var clock = new RecordingTimeProvider();
        var ledger = new RecordingLedger();
        var handler = new StubHandler(attempt => Response(
            attempt == 1 ? HttpStatusCode.TooManyRequests : HttpStatusCode.OK,
            Reply(Valid)));
        var provider = CreateProvider(handler, ledger, clock: clock);

        var result = await provider.GenerateStructuredAsync<Answer>(Request(), Ct);

        Assert.True(result.Value.Ok);
        Assert.Equal(2, result.Attempts);
        Assert.Equal(2, ledger.Records.Count);
        Assert.Equal(TimeSpan.FromSeconds(1), Assert.Single(clock.Delays));
    }

    [Fact]
    public async Task Transient_exhausted_after_3_retries_throws_unavailable()
    {
        var clock = new RecordingTimeProvider();
        var ledger = new RecordingLedger();
        var handler = new StubHandler(_ => Response(HttpStatusCode.ServiceUnavailable, Reply(Valid)));
        var provider = CreateProvider(handler, ledger, clock: clock);

        await Assert.ThrowsAsync<AiProviderUnavailableException>(
            () => provider.GenerateStructuredAsync<Answer>(Request(), Ct));

        Assert.Equal(4, handler.Calls);
        Assert.Equal(4, ledger.Records.Count);
        Assert.Equal(
            new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4) },
            clock.Delays);
    }

    [Fact]
    public async Task Non_transient_400_not_retried_throws_AiProviderException()
    {
        var ledger = new RecordingLedger();
        var handler = new StubHandler(_ => Response(HttpStatusCode.BadRequest, """{"error":{"code":400}}"""));
        var provider = CreateProvider(handler, ledger);

        await Assert.ThrowsAsync<AiProviderException>(
            () => provider.GenerateStructuredAsync<Answer>(Request(), Ct));

        Assert.Equal(1, handler.Calls);
        Assert.Empty(ledger.Records);
    }

    [Theory]
    [InlineData(AiConsentState.Never)]
    [InlineData(AiConsentState.Outdated)]
    [InlineData(AiConsentState.Withdrawn)]
    public async Task Consent_not_current_throws_without_http_call(AiConsentState state)
    {
        var handler = new StubHandler(_ => Response(HttpStatusCode.OK, Reply(Valid)));
        var provider = CreateProvider(handler, consent: new FixedConsent(state));

        await Assert.ThrowsAsync<AiConsentRequiredException>(
            () => provider.GenerateStructuredAsync<Answer>(Request(), Ct));

        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Attempt_without_usage_metadata_writes_no_row()
    {
        var ledger = new RecordingLedger();
        var handler = new StubHandler(_ => Response(HttpStatusCode.InternalServerError, string.Empty));
        var provider = CreateProvider(handler, ledger, clock: new RecordingTimeProvider());

        await Assert.ThrowsAsync<AiProviderUnavailableException>(
            () => provider.GenerateStructuredAsync<Answer>(Request(), Ct));

        Assert.Equal(4, handler.Calls);
        Assert.Empty(ledger.Records);
    }

    [Fact]
    public async Task Ledger_failure_still_returns_result_and_logs_counts_only()
    {
        var logger = new CapturingLogger();
        var provider = CreateProvider(
            new StubHandler(_ => Response(HttpStatusCode.OK, Reply(Valid))),
            new ThrowingLedger(),
            logger: logger);

        var result = await provider.GenerateStructuredAsync<Answer>(Request(content: "SECRET-PROMPT"), Ct);

        Assert.True(result.Value.Ok);

        var message = Assert.Single(logger.Messages);
        Assert.Contains("op1#1", message);
        Assert.Contains(TaskAliases.TextEconomy, message);
        Assert.Contains("economy-model", message);
        Assert.Contains("10", message);
        Assert.DoesNotContain("SECRET-PROMPT", message);
        Assert.DoesNotContain(ApiKey, message);
    }

    [Fact]
    public async Task Api_key_sent_in_header_not_url()
    {
        var handler = new StubHandler(_ => Response(HttpStatusCode.OK, Reply(Valid)));
        var provider = CreateProvider(handler);

        await provider.GenerateStructuredAsync<Answer>(Request(), Ct);

        var uri = Assert.Single(handler.Uris);
        Assert.DoesNotContain(ApiKey, uri);
        Assert.Contains("/v1beta/models/economy-model:generateContent", uri);
        Assert.Equal(ApiKey, Assert.Single(handler.ApiKeys));
    }

    [Fact]
    public async Task Guard_is_checked_before_the_first_attempt()
    {
        var events = new List<string>();
        var handler = new StubHandler(_ =>
        {
            events.Add("http");
            return Response(HttpStatusCode.OK, Reply(Valid));
        });
        var provider = CreateProvider(handler, guard: new RecordingGuard(events));

        await provider.GenerateStructuredAsync<Answer>(Request(), Ct);

        Assert.Equal(["guard", "http"], events);
    }

    [Fact]
    public async Task Live_token_locks_tolerant_turn_detection()
    {
        var handler = new StubHandler(_ => Response(
            HttpStatusCode.OK,
            """{"name":"auth_tokens/test-token"}"""));
        var issuer = new GeminiLiveTokenIssuer(
            new HttpClient(handler),
            new GeminiOptions { ApiKey = ApiKey, ApiVersion = "v1beta", LiveModelId = "live-model" },
            new FixedCredentialProvider(),
            TimeProvider.System);

        var token = await issuer.IssueAsync(
            new LiveTokenRequest(Guid.NewGuid(), "live-model", "instruction"),
            Ct);

        Assert.Equal("auth_tokens/test-token", token.Token);
        using var body = JsonDocument.Parse(Assert.Single(handler.Bodies));
        var detection = body.RootElement
            .GetProperty("bidiGenerateContentSetup")
            .GetProperty("realtimeInputConfig")
            .GetProperty("automaticActivityDetection");
        Assert.False(detection.GetProperty("disabled").GetBoolean());
        Assert.Equal("START_SENSITIVITY_HIGH", detection.GetProperty("startOfSpeechSensitivity").GetString());
        Assert.Equal("END_SENSITIVITY_LOW", detection.GetProperty("endOfSpeechSensitivity").GetString());
        Assert.Equal(300, detection.GetProperty("prefixPaddingMs").GetInt32());
        Assert.Equal(1800, detection.GetProperty("silenceDurationMs").GetInt32());
    }

    [Fact]
    public async Task Live_token_response_without_name_throws_unavailable()
    {
        var issuer = new GeminiLiveTokenIssuer(
            new HttpClient(new StubHandler(_ => Response(HttpStatusCode.OK, "{}"))),
            new GeminiOptions { ApiKey = ApiKey, ApiVersion = "v1beta", LiveModelId = "live-model" },
            new FixedCredentialProvider(),
            TimeProvider.System);

        await Assert.ThrowsAsync<AiProviderUnavailableException>(
            () => issuer.IssueAsync(new LiveTokenRequest(Guid.NewGuid(), "live-model", "instruction"), Ct));
    }

    private static StructuredRequest Request(string operationId = "op1", string content = "Reply with ok true.") =>
        new(operationId, TaskAliases.TextEconomy, "You reply with JSON.", content, Schema);

    private static HttpResponseMessage Response(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static string Reply(string text, long prompt = 10, long candidates = 5, long thoughts = 2) =>
        JsonSerializer.Serialize(new
        {
            candidates = new[] { new { content = new { role = "model", parts = new[] { new { text } } } } },
            usageMetadata = new
            {
                promptTokenCount = prompt,
                candidatesTokenCount = candidates,
                thoughtsTokenCount = thoughts,
            },
        });

    private static GeminiProvider CreateProvider(
        HttpMessageHandler handler,
        IUsageLedger? ledger = null,
        IAiConsentReader? consent = null,
        TimeProvider? clock = null,
        ILogger<GeminiProvider>? logger = null,
        IAiBudgetGuard? guard = null,
        IGeminiCredentialProvider? credentials = null) =>
        new(
            new HttpClient(handler),
            new GeminiOptions
            {
                ApiKey = ApiKey,
                ApiVersion = "v1beta",
                EconomyModelId = "economy-model",
                ReasoningModelId = "reasoning-model",
            },
            ledger ?? new RecordingLedger(),
            consent ?? new FixedConsent(AiConsentState.Current),
            guard ?? new RecordingGuard([]),
            credentials ?? new FixedCredentialProvider(),
            clock ?? TimeProvider.System,
            logger ?? NullLogger<GeminiProvider>.Instance);

    private sealed record Answer(bool Ok);

    private sealed class StubHandler(Func<int, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        public List<string> Uris { get; } = [];

        public List<string?> ApiKeys { get; } = [];

        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Calls++;
            Uris.Add(request.RequestUri!.ToString());
            ApiKeys.Add(request.Headers.TryGetValues("x-goog-api-key", out var values) ? string.Join(",", values) : null);
            Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
            return responder(Calls);
        }
    }

    private sealed class RecordingLedger : IUsageLedger
    {
        public List<UsageRecord> Records { get; } = [];

        public Task RecordAsync(UsageRecord record, CancellationToken cancellationToken)
        {
            Records.Add(record);
            return Task.CompletedTask;
        }

        public Task<Guid> ReserveAsync(ReservationWrite reservation, CancellationToken cancellationToken) =>
            Task.FromResult(reservation.EntryId);

        public Task ReleaseAsync(Guid entryId, decimal actualPhp, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task ReReserveAsync(ReservationWrite reservation, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task ReconcileAsync(Guid entryId, decimal actualPhp, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class ThrowingLedger : IUsageLedger
    {
        public Task RecordAsync(UsageRecord record, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("ledger is down");

        public Task<Guid> ReserveAsync(ReservationWrite reservation, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("ledger is down");

        public Task ReleaseAsync(Guid entryId, decimal actualPhp, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("ledger is down");

        public Task ReReserveAsync(ReservationWrite reservation, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("ledger is down");

        public Task ReconcileAsync(Guid entryId, decimal actualPhp, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("ledger is down");
    }

    private sealed class RecordingGuard(List<string> events) : IAiBudgetGuard
    {
        public Task EnsureCanSpendAsync(Guid? interviewId, CancellationToken cancellationToken)
        {
            events.Add("guard");
            return Task.CompletedTask;
        }
    }

    private sealed class FixedConsent(AiConsentState state) : IAiConsentReader
    {
        public Task<AiConsentState> GetStateAsync(CancellationToken cancellationToken) =>
            Task.FromResult(state);
    }

    // Records the backoff each Task.Delay asks for and completes it immediately.
    private sealed class RecordingTimeProvider : TimeProvider
    {
        public List<TimeSpan> Delays { get; } = [];

        public override ITimer CreateTimer(
            TimerCallback callback,
            object? state,
            TimeSpan dueTime,
            TimeSpan period)
        {
            Delays.Add(dueTime);
            callback(state);
            return NoTimer.Instance;
        }

        private sealed class NoTimer : ITimer
        {
            public static readonly NoTimer Instance = new();

            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private sealed class CapturingLogger : ILogger<GeminiProvider>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }
    [Fact]
    public async Task Uses_resolved_user_key_not_the_app_configured_key()
    {
        var handler = new StubHandler(_ => Response(HttpStatusCode.OK, Reply(Valid)));
        var provider = CreateProvider(handler, credentials: new FixedCredentialProvider("user-owned-key"));

        await provider.GenerateStructuredAsync<Answer>(Request(), Ct);

        Assert.Equal("user-owned-key", Assert.Single(handler.ApiKeys));
        Assert.NotEqual(ApiKey, Assert.Single(handler.ApiKeys));
    }

    [Fact]
    public async Task Missing_user_key_throws_without_any_provider_call()
    {
        var handler = new StubHandler(_ => Response(HttpStatusCode.OK, Reply(Valid)));
        var provider = CreateProvider(handler, credentials: new MissingCredentialProvider());

        await Assert.ThrowsAsync<AiKeyMissingException>(
            () => provider.GenerateStructuredAsync<Answer>(Request(), Ct));

        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Invalid_key_response_marks_credential_invalid_and_throws_key_invalid()
    {
        var handler = new StubHandler(_ => Response(
            HttpStatusCode.Unauthorized,
            """{"error":{"status":"UNAUTHENTICATED","details":[{"reason":"API_KEY_INVALID"}]}}"""));
        var credentials = new FixedCredentialProvider();
        var provider = CreateProvider(handler, credentials: credentials);

        await Assert.ThrowsAsync<AiKeyInvalidException>(
            () => provider.GenerateStructuredAsync<Answer>(Request(), Ct));

        Assert.Equal(1, credentials.MarkedInvalid);
        Assert.Equal(1, handler.Calls);
    }

    private sealed class FixedCredentialProvider(string key = ApiKey) : IGeminiCredentialProvider
    {
        public int MarkedInvalid { get; private set; }

        public Task<AiCredential> ResolveAsync(CancellationToken ct) =>
            Task.FromResult(new AiCredential(Guid.NewGuid(), key, KeySources.Personal, KeyTiers.Unknown));

        public Task MarkInvalidAsync(AiCredential credential, CancellationToken ct)
        {
            MarkedInvalid++;
            return Task.CompletedTask;
        }

        public Task RecordTierAsync(AiCredential credential, string tier, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class MissingCredentialProvider : IGeminiCredentialProvider
    {
        public Task<AiCredential> ResolveAsync(CancellationToken ct) => throw new AiKeyMissingException();

        public Task MarkInvalidAsync(AiCredential credential, CancellationToken ct) => Task.CompletedTask;

        public Task RecordTierAsync(AiCredential credential, string tier, CancellationToken ct) => Task.CompletedTask;
    }
}
