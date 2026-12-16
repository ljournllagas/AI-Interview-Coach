namespace InterviewCoach.Domain.Progress;

public sealed class LearningRecommendationSource
{
    public Guid RecommendationId { get; set; }

    public Guid InterviewId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
