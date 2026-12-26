using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Interviews;

public sealed class InterviewTurn : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public Guid InterviewId { get; set; }

    public int Sequence { get; set; }

    public string Question { get; set; } = string.Empty;

    public string? Answer { get; set; }

    public string CompetencyKey { get; set; } = string.Empty;

    public bool IsFollowUp { get; set; }

    public string QuestionType { get; set; } = string.Empty;

    public Guid? AnswerId { get; set; }

    /// <summary>Design round stage of this question; null in a standard Interview.</summary>
    public string? DesignStage { get; set; }

    /// <summary>Design board sent with the answer, as JSON.</summary>
    public string? AnswerBoard { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? AnsweredAt { get; set; }
}

