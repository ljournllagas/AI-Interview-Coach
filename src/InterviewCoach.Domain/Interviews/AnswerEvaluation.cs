using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Interviews;

public sealed class AnswerEvaluation : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public Guid InterviewId { get; set; }

    public Guid TurnId { get; set; }

    public string JudgedLevel { get; set; } = string.Empty;

    public string RubricVersion { get; set; } = string.Empty;

    public string Scores { get; set; } = "{}";

    public string? Directive { get; set; }

    public string ModelId { get; set; } = string.Empty;

    public string PromptVersion { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

