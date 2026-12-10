namespace InterviewCoach.Domain.Settings;

public sealed class AppSettings
{
    public short Id { get; set; } = 1;

    public string ThemePreference { get; set; } = "system";

    public DateTimeOffset? AiConsentAt { get; set; }

    public string? AiConsentVersion { get; set; }

    public DateTimeOffset? AiConsentWithdrawnAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
