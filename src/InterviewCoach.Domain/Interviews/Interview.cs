using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Interviews;

public sealed class Interview : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public string Status { get; set; } = InterviewStatuses.Ready;

    public string? PausedReason { get; set; }

    public string CareerProfileKey { get; set; } = string.Empty;

    public Guid CareerProfileId { get; set; }

    public Guid CareerProfileVersionId { get; set; }

    public int ProfileVersionNumber { get; set; }

    public string RubricVersion { get; set; } = string.Empty;

    public Guid? JobDescriptionVersionId { get; set; }

    public Guid? ResumeVersionId { get; set; }

    public string Mode { get; set; } = string.Empty;

    public string Format { get; set; } = InterviewFormats.Standard;

    public string Channel { get; set; } = string.Empty;

    public string TargetLevel { get; set; } = string.Empty;

    public string StartingLevel { get; set; } = string.Empty;

    public string TargetRoleTitle { get; set; } = string.Empty;

    public int DurationLimitMinutes { get; set; }

    public string Plan { get; set; } = "{}";

    public int ActiveSeconds { get; set; }

    public decimal ReservationSpendBaselinePhp { get; set; }

    public DateTimeOffset? LastSeenAt { get; set; }

    public DateTimeOffset LastCheckpointAt { get; set; }

    public Guid? ReservationLedgerEntryId { get; set; }

    public DateTimeOffset? StartedAt { get; set; }

    public DateTimeOffset? EndedAt { get; set; }

    public DateTimeOffset? AbandonedAt { get; set; }

    public DateTimeOffset? ExpiredAt { get; set; }

    public string? VoicePromptVersion { get; set; }

    public string? LiveModelId { get; set; }

    public string? VoiceNextCompetency { get; set; }

    public string? VoiceSummary { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

