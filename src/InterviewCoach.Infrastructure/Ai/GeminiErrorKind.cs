namespace InterviewCoach.Infrastructure.Ai;

public enum GeminiErrorKind
{
    BillingRequired,
    KeyInvalid,
    FreeTierQuota,
    RateLimited,
    QuotaExceeded,
    ProviderError,
    Transient,
}
