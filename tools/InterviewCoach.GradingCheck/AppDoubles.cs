using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Settings;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Domain.Users;
using InterviewCoach.Infrastructure.Ai;
using Microsoft.Extensions.Logging.Abstractions;

namespace InterviewCoach.GradingCheck;

// The tool's stand-ins for the app's per-user services: no database, budget guard or consent record.
public static class GradingCheckProviders
{
    public static IGenerativeAIProvider Create(GeminiOptions options, TokenMeter meter) => new GeminiProvider(
        new HttpClient { Timeout = TimeSpan.FromSeconds(60) },
        options,
        meter,
        new AlwaysCurrentConsent(),
        new NoBudgetGuard(),
        new EnvironmentKey(options.ApiKey),
        TimeProvider.System,
        NullLogger<GeminiProvider>.Instance);

    private sealed class AlwaysCurrentConsent : IAiConsentReader
    {
        public Task<AiConsentState> GetStateAsync(CancellationToken cancellationToken) =>
            Task.FromResult(AiConsentState.Current);
    }

    private sealed class NoBudgetGuard : IAiBudgetGuard
    {
        public Task EnsureCanSpendAsync(Guid? interviewId, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class EnvironmentKey(string apiKey) : IGeminiCredentialProvider
    {
        public Task<AiCredential> ResolveAsync(CancellationToken ct) =>
            Task.FromResult(new AiCredential(Guid.Empty, apiKey, KeySources.Personal, KeyTiers.Unknown));

        public Task MarkInvalidAsync(AiCredential credential, CancellationToken ct) => Task.CompletedTask;

        public Task RecordTierAsync(AiCredential credential, string tier, CancellationToken ct) => Task.CompletedTask;
    }
}
