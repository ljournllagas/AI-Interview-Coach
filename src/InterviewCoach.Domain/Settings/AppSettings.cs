using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Settings;

public sealed class AppSettings : IUserOwned
{
    public Guid UserId { get; set; }

    public string ThemePreference { get; set; } = "system";

    public DateTimeOffset? AiConsentAt { get; set; }

    public string? AiConsentVersion { get; set; }

    public DateTimeOffset? AiConsentWithdrawnAt { get; set; }

    public DateTimeOffset? VoiceConsentAt { get; set; }

    public string? VoiceConsentVersion { get; set; }

    public DateTimeOffset? VoiceConsentWithdrawnAt { get; set; }

    public decimal MonthlyBudgetPhp { get; set; } = 1000m;

    public int DefaultDurationMinutes { get; set; } = 30;

    public DateTimeOffset? TourSeenAt { get; set; }

    public string? WhatsNewSeenId { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
