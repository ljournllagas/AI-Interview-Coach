using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Study;

public sealed class StudyExplainBackAttempt : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public Guid StudyLessonId { get; set; }

    public string PromptId { get; set; } = string.Empty;

    public string Explanation { get; set; } = string.Empty;

    public string CheckedKeyPoints { get; set; } = "[]";

    public int CheckedCount { get; set; }

    public int KeyPointCount { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
