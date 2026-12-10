namespace InterviewCoach.Domain.Settings;

public enum AiConsentState
{
    Never,
    Current,
    Outdated,
    Withdrawn,
}

public static class AiConsent
{
    public static AiConsentState Derive(
        DateTimeOffset? consentAt,
        string? consentVersion,
        DateTimeOffset? withdrawnAt,
        string currentVersion)
    {
        if (withdrawnAt is not null)
        {
            return AiConsentState.Withdrawn;
        }

        if (consentAt is null)
        {
            return AiConsentState.Never;
        }

        return string.Equals(consentVersion, currentVersion, StringComparison.Ordinal)
            ? AiConsentState.Current
            : AiConsentState.Outdated;
    }
}
