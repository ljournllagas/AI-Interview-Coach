using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Progress;

public sealed class ReviewCompletion : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public string Source { get; set; } = string.Empty;

    public string ItemKey { get; set; } = string.Empty;

    public DateTimeOffset CompletedAt { get; set; }

    public DateTimeOffset NextReviewAt { get; set; }

    /// <summary>Spaced-review ladder step (index into <c>ReviewQueueRules.LadderDays</c>); 0 for rows written before the ladder.</summary>
    public int Step { get; set; }
}
