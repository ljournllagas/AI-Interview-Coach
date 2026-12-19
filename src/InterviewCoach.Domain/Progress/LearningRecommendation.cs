using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Progress;

public sealed class LearningRecommendation : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public Guid CareerProfileId { get; set; }

    public string CompetencyKey { get; set; } = string.Empty;

    public Guid? SkillId { get; set; }

    public string DedupeKey { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Activity { get; set; } = string.Empty;

    public string Rationale { get; set; } = string.Empty;

    public int RecurrenceCount { get; set; } = 1;

    public string Status { get; set; } = "active";

    public Guid? SourceInterviewId { get; set; }

    public Guid? LastSourceInterviewId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }
}

