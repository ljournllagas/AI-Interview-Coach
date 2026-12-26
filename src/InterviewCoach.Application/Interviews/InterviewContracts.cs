namespace InterviewCoach.Application.Interviews;

public sealed record CreateInterviewInput(
    string? CareerProfileKey,
    string? TargetLevel,
    Guid? JobDescriptionVersionId,
    Guid? ResumeVersionId,
    string? TargetRoleTitle,
    string? Mode,
    string? Channel,
    int? DurationLimitMinutes,
    string? TargetCompetencyKey = null,
    string? Format = null);

public sealed record InterviewCoverage(
    string CompetencyKey,
    string DisplayName,
    decimal Weight,
    int Minutes);

public sealed record InterviewDetail(
    Guid Id,
    string Status,
    string? PausedReason,
    string CareerProfileKey,
    int ProfileVersionNumber,
    string RubricVersion,
    string TargetLevel,
    string StartingLevel,
    string TargetRoleTitle,
    string Mode,
    string Channel,
    int DurationLimitMinutes,
    int ActiveSeconds,
    IReadOnlyList<InterviewCoverage> Coverage,
    decimal ReservationPhp,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? EndedAt,
    DateTimeOffset? AbandonedAt,
    DateTimeOffset? ExpiredAt,
    DateTimeOffset? LastSeenAt,
    Guid? JobDescriptionVersionId,
    Guid? JobDescriptionId,
    string? JobDescriptionName,
    int? JobDescriptionVersionNumber,
    Guid? ResumeVersionId,
    Guid? ResumeId,
    string? ResumeName,
    int? ResumeVersionNumber,
    DateTimeOffset? ResumeExpiresAt,
    string Format,
    DesignRoundView? DesignRound);

// EndsAtSecond is null for the summary stage.
public sealed record DesignStageView(string Key, int? EndsAtSecond);

public sealed record DesignRoundView(string Title, string Goal, string Context, IReadOnlyList<DesignStageView> Stages);

public sealed record DesignAvailability(string CareerProfileKey, IReadOnlyList<string> Levels);

public sealed record InterviewDocumentProvenance(
    Guid DocumentId,
    string Name,
    int VersionNumber);

public sealed record InterviewHistoryItem(
    Guid Id,
    string Status,
    string CareerProfileKey,
    string CareerProfileDisplayName,
    string TargetLevel,
    string Mode,
    string Channel,
    int DurationLimitMinutes,
    int ActiveSeconds,
    DateTimeOffset? ClosedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? ReportStatus,
    Guid? JobDescriptionVersionId,
    string? JobDescriptionName,
    int? JobDescriptionVersionNumber,
    Guid? ResumeVersionId,
    string? ResumeName,
    int? ResumeVersionNumber,
    DateTimeOffset? ResumeExpiresAt,
    string Format);

public sealed record TurnView(
    Guid Id,
    int Sequence,
    string Question,
    string? Answer,
    Guid? AnswerId,
    string CompetencyKey,
    bool IsFollowUp,
    string QuestionType,
    DateTimeOffset CreatedAt,
    DateTimeOffset? AnsweredAt,
    IReadOnlyList<TurnHintView> Hints,
    bool IsHinted,
    string? Stage = null,
    DesignBoard? Board = null);

public sealed record InterviewEnvelope(InterviewDetail Interview, TurnView? LatestTurn, bool Ended);

public sealed record HeartbeatResult(bool Ended, InterviewEnvelope? Envelope);

// Fixed status, code and detail per error, from the plan's Global Constraints.
public static class InterviewErrors
{
    public static readonly (int Status, string Code, string Detail) CareerProfileNotFound =
        (404, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.");

    public static readonly (int Status, string Code, string Detail) NotFound =
        (404, "INTERVIEW_NOT_FOUND", "Interview not found.");

    public static readonly (int Status, string Code, string Detail) AlreadyActive =
        (409, "INTERVIEW_ALREADY_ACTIVE", "Finish or abandon your open interview first.");

    public static readonly (int Status, string Code, string Detail) ResumeExpired =
        (409, "INTERVIEW_RESUME_EXPIRED", "This interview can no longer be resumed.");

    public static readonly (int Status, string Code, string Detail) BudgetLimitReached =
        (409, "AI_BUDGET_LIMIT_REACHED", "The monthly AI budget doesn't have room for this interview.");

    public static readonly (int Status, string Code, string Detail) ConsentRequired =
        (403, "CONSENT_REQUIRED", "AI consent is required.");

    public static readonly (int Status, string Code, string Detail) VoiceConsentRequired =
        (403, "VOICE_CONSENT_REQUIRED", "Accept the voice notice to start a voice session.");

    public static readonly (int Status, string Code, string Detail) ReportNotFound =
        (404, "REPORT_NOT_FOUND", "Report not found.");

    public static readonly (int Status, string Code, string Detail) ReportNotFailed =
        (409, "REPORT_NOT_FAILED", "This report can't be retried yet.");

    public static (int Status, string Code, string Detail) InvalidState(string detail) =>
        (409, "INTERVIEW_INVALID_STATE", detail);
}
