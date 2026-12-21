using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.PrepBank;

public sealed class PrepBankProgress : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public string ProfileKey { get; set; } = string.Empty;

    public int ProfileVersion { get; set; }

    public string QuestionId { get; set; } = string.Empty;

    public string CompetencyKey { get; set; } = string.Empty;

    public string? Rating { get; set; }

    public string? AnswerDraft { get; set; }

    public bool Saved { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public DateTimeOffset? RatedAt { get; set; }
}
