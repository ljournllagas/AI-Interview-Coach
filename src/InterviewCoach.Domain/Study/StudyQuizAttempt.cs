namespace InterviewCoach.Domain.Study;

public sealed class StudyQuizAttempt
{
    public Guid Id { get; set; }

    public Guid StudyLessonId { get; set; }

    public string Answers { get; set; } = "[]";

    public int CorrectCount { get; set; }

    public int TotalCount { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
