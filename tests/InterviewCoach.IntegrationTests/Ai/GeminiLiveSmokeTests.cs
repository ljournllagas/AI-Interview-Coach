using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Settings;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Infrastructure.Ai;
using Microsoft.Extensions.Logging.Abstractions;

namespace InterviewCoach.IntegrationTests.Ai;

public sealed class GeminiLiveSmokeTests
{
    private const string Schema = """{"type":"object","properties":{"ok":{"type":"boolean"}},"required":["ok"]}""";

    [Fact]
    public async Task Economy_call_through_the_real_provider_succeeds()
    {
        Assert.SkipUnless(
            Environment.GetEnvironmentVariable("GEMINI_LIVE") == "1",
            "Live Gemini smoke test. Set GEMINI_LIVE=1 and the Gemini__ApiKey and Gemini__EconomyModelId environment variables.");

        var options = new GeminiOptions
        {
            ApiKey = RequireEnvironment("Gemini__ApiKey"),
            ApiVersion = Environment.GetEnvironmentVariable("Gemini__ApiVersion") is { Length: > 0 } version
                ? version
                : "v1beta",
            EconomyModelId = RequireEnvironment("Gemini__EconomyModelId"),
        };

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        var provider = new GeminiProvider(
            http,
            options,
            new NullLedger(),
            new AlwaysCurrentConsent(),
            new AllowAllGuard(),
            new FixedCredentialProvider(options.ApiKey),
            TimeProvider.System,
            NullLogger<GeminiProvider>.Instance);

        var result = await provider.GenerateStructuredAsync<Answer>(
            new StructuredRequest(
                $"smoke-{Guid.NewGuid():N}",
                TaskAliases.TextEconomy,
                "You reply with JSON.",
                "Reply with ok true.",
                Schema),
            TestContext.Current.CancellationToken);

        Assert.True(result.Value.Ok);
        Assert.True(result.Attempts >= 1);
    }

    private static string RequireEnvironment(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Environment variable {name} is required for the live Gemini smoke test.");

    private sealed record Answer(bool Ok);

    private sealed class FixedCredentialProvider(string apiKey) : IGeminiCredentialProvider
    {
        public Task<AiCredential> ResolveAsync(CancellationToken ct) =>
            Task.FromResult(new AiCredential(Guid.NewGuid(), apiKey, InterviewCoach.Domain.Users.KeySources.Personal, InterviewCoach.Domain.Users.KeyTiers.Unknown));

        public Task MarkInvalidAsync(AiCredential credential, CancellationToken ct) => Task.CompletedTask;

        public Task RecordTierAsync(AiCredential credential, string tier, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class AlwaysCurrentConsent : IAiConsentReader
    {
        public Task<AiConsentState> GetStateAsync(CancellationToken cancellationToken) =>
            Task.FromResult(AiConsentState.Current);
    }

    private sealed class NullLedger : IUsageLedger
    {
        public Task RecordAsync(UsageRecord record, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<Guid> ReserveAsync(ReservationWrite reservation, CancellationToken cancellationToken) =>
            Task.FromResult(reservation.EntryId);

        public Task ReleaseAsync(Guid entryId, decimal actualPhp, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task ReReserveAsync(ReservationWrite reservation, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task ReconcileAsync(Guid entryId, decimal actualPhp, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class AllowAllGuard : IAiBudgetGuard
    {
        public Task EnsureCanSpendAsync(Guid? interviewId, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}

