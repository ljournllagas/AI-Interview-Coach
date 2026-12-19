namespace InterviewCoach.Domain.Study;

public sealed class StudyLearningRecord
{
    public Guid Id { get; set; }

    public Guid StudyWorkspaceId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string BodyMarkdown { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
