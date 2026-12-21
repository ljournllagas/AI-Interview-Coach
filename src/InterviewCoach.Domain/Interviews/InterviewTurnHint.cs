using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Interviews;

public sealed class InterviewTurnHint : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public Guid InterviewId { get; set; }

    public Guid TurnId { get; set; }

    public Guid HintId { get; set; }

    public int Level { get; set; }

    public string Text { get; set; } = string.Empty;

    public string PromptVersion { get; set; } = string.Empty;

    public string ModelId { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}
