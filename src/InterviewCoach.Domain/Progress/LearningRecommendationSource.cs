using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Progress;

public sealed class LearningRecommendationSource : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid RecommendationId { get; set; }

    public Guid InterviewId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

