using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Interviews;

public sealed class PracticeDrill : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public Guid? SourceInterviewId { get; set; }

    public Guid? SourceTurnId { get; set; }

    public Guid? SourcePrepBriefId { get; set; }

    public int? SourceQuestionIndex { get; set; }

    public Guid? SourceJobInterviewQuestionId { get; set; }

    public Guid CareerProfileId { get; set; }

    public Guid CareerProfileVersionId { get; set; }

    public string Question { get; set; } = string.Empty;

    public string CompetencyKey { get; set; } = string.Empty;

    public string QuestionType { get; set; } = string.Empty;

    public string TargetLevel { get; set; } = string.Empty;

    public string JudgedLevel { get; set; } = string.Empty;

    public string Status { get; set; } = PracticeDrillStatuses.Ready;

    public Guid? AnswerId { get; set; }

    public string? Answer { get; set; }

    public DateTimeOffset? AnsweredAt { get; set; }

    public string? Evaluation { get; set; }

    public string? ModelId { get; set; }

    public string? PromptVersion { get; set; }

    public DateTimeOffset? EvaluatedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

