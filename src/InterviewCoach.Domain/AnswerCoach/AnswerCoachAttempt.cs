using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.AnswerCoach;

// One successful AI answer-coach check. The latest-row table keeps only the newest of these.
public sealed class AnswerCoachAttempt : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public string Source { get; set; } = string.Empty;

    public string ProfileKey { get; set; } = string.Empty;

    public string SourceItemId { get; set; } = string.Empty;

    public int ProfileVersion { get; set; }

    public string TargetLevel { get; set; } = string.Empty;

    public string JudgedLevel { get; set; } = string.Empty;

    public string Answer { get; set; } = string.Empty;

    public string Evaluation { get; set; } = string.Empty;

    public decimal? WeightedScore { get; set; }

    public string ModelId { get; set; } = string.Empty;

    public string PromptVersion { get; set; } = string.Empty;

    public DateTimeOffset EvaluatedAt { get; set; }
}
