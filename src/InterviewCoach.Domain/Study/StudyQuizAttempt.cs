using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Study;

public sealed class StudyQuizAttempt : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public Guid StudyLessonId { get; set; }

    public string Answers { get; set; } = "[]";

    public int CorrectCount { get; set; }

    public int TotalCount { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

