using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Drills;

/// <summary>
/// A learner's written answer draft for one Interview Drill, kept apart from the rating row so
/// that saving a draft never moves the rating time that drives spaced review and activity.
/// </summary>
public sealed class InterviewDrillDraft : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public string ProfileKey { get; set; } = string.Empty;

    public string DrillId { get; set; } = string.Empty;

    public string AnswerDraft { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
