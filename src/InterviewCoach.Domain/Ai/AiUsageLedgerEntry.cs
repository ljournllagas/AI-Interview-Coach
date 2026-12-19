using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Ai;

public sealed class AiUsageLedgerEntry : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public string OperationId { get; set; } = string.Empty;

    public string TaskAlias { get; set; } = string.Empty;

    public string Provider { get; set; } = "google_gemini";

    public string ModelId { get; set; } = string.Empty;

    public long InputTokens { get; set; }

    public long OutputTokens { get; set; }

    public decimal InputAudioSeconds { get; set; }

    public decimal OutputAudioSeconds { get; set; }

    public long ThinkingTokens { get; set; }

    public decimal EstimatedCostUsd { get; set; }

    public decimal? ActualCostUsd { get; set; }

    public decimal FxPhpPerUsd { get; set; }

    public decimal EstimatedCostPhp { get; set; }

    public decimal? ActualCostPhp { get; set; }

    public string ReservationStatus { get; set; } = string.Empty;

    public string RateCardVersion { get; set; } = string.Empty;

    public string UsageMetadata { get; set; } = "{}";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? ReconciledAt { get; set; }
}

