using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Progress;

public sealed class LearningPlanItem : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public Guid CareerProfileId { get; set; }

    public string CompetencyKey { get; set; } = string.Empty;

    public string Status { get; set; } = "active";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }
}

