using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.AnswerCoach;

public sealed class AnswerCoachEvaluation : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public string Source { get; set; } = string.Empty;

    public string ProfileKey { get; set; } = string.Empty;

    public int ProfileVersion { get; set; }

    public string SourceItemId { get; set; } = string.Empty;

    public string CompetencyKey { get; set; } = string.Empty;

    public string CompetencyDisplayName { get; set; } = string.Empty;

    public string Question { get; set; } = string.Empty;

    public string TargetLevel { get; set; } = string.Empty;

    public string JudgedLevel { get; set; } = string.Empty;

    public string Answer { get; set; } = string.Empty;

    public Guid AnswerId { get; set; }

    public string Evaluation { get; set; } = string.Empty;

    public string ModelId { get; set; } = string.Empty;

    public string PromptVersion { get; set; } = string.Empty;

    public DateTimeOffset EvaluatedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
