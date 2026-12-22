using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Study;

public sealed class StudyLesson : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public Guid StudyWorkspaceId { get; set; }

    public int LessonNumber { get; set; }

    public string Title { get; set; } = string.Empty;

    public string MissionTie { get; set; } = string.Empty;

    public string OneWin { get; set; } = string.Empty;

    public string BodyMarkdown { get; set; } = string.Empty;

    public Guid? PrimaryResourceId { get; set; }

    public string Citations { get; set; } = "[]";

    public string FollowUpReminder { get; set; } = string.Empty;

    public string Quiz { get; set; } = "[]";

    public string ExplainBack { get; set; } = "[]";

    public DateTimeOffset? CompletedAt { get; set; }

    public string PromptVersion { get; set; } = string.Empty;

    public string ModelId { get; set; } = string.Empty;

    public string InputHash { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

