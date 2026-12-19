namespace InterviewCoach.Application.Settings;

public enum GeminiKeyVerificationKind
{
    Valid,
    InvalidKey,
    BillingRequired,
    QuotaLimited,
    Failed,
    Unavailable,
}
