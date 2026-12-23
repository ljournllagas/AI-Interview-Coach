using InterviewCoach.Domain.Settings;

namespace InterviewCoach.Application.Settings;

// Task 10's Gemini provider resolves this to enforce R24 without touching the database itself.
public interface IAiConsentReader
{
    Task<AiConsentState> GetStateAsync(CancellationToken cancellationToken);
}

public sealed record AiConsentView(
    AiConsentState State,
    string? AcceptedVersion,
    DateTimeOffset? AcceptedAt,
    DateTimeOffset? WithdrawnAt,
    string CurrentVersion);

public sealed record VoiceConsentView(
    AiConsentState State,
    string? AcceptedVersion,
    DateTimeOffset? AcceptedAt,
    DateTimeOffset? WithdrawnAt,
    string CurrentVersion);

public sealed record SettingsView(
    string Theme,
    decimal MonthlyBudgetPhp,
    int DefaultDurationMinutes,
    AiConsentView AiConsent,
    VoiceConsentView VoiceConsent);

public sealed record SeenState(bool TourSeen, string? WhatsNewSeenId, DateTimeOffset AccountCreatedAt);

public sealed record ConsentAcceptance(string? Version);
