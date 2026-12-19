using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Progress;

public sealed class SkillAssessment : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public Guid? InterviewId { get; set; }

    public Guid? TurnId { get; set; }

    public Guid CareerProfileId { get; set; }

    public Guid SkillId { get; set; }

    public string? CompetencyKey { get; set; }

    public string Source { get; set; } = string.Empty;

    public string Proficiency { get; set; } = string.Empty;

    public string? Confidence { get; set; }

    public string? Evidence { get; set; }

    public string? Explanation { get; set; }

    public DateTimeOffset AssessedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

