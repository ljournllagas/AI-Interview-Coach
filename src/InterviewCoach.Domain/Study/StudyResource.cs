using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Study;

public sealed class StudyResource : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public Guid StudyWorkspaceId { get; set; }

    public string Kind { get; set; } = StudyResourceKinds.Knowledge;

    public string Title { get; set; } = string.Empty;

    public string? Url { get; set; }

    public string Notes { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

