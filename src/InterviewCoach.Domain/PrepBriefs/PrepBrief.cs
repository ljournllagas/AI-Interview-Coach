using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.PrepBriefs;

public sealed class PrepBrief : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public Guid JobDescriptionVersionId { get; set; }

    public Guid? ResumeVersionId { get; set; }

    public Guid CareerProfileId { get; set; }

    public string InputHash { get; set; } = string.Empty;

    public string PromptVersion { get; set; } = string.Empty;

    public string ModelId { get; set; } = string.Empty;

    public string Content { get; set; } = "{}";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

