using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Study;

public sealed class StudyWorkspace : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public string Topic { get; set; } = string.Empty;

    public string MissionMarkdown { get; set; } = string.Empty;

    public string NotesMarkdown { get; set; } = string.Empty;

    public Guid? CareerProfileId { get; set; }

    public string? CompetencyKey { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

