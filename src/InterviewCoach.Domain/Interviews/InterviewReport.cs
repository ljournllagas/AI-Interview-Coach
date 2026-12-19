using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Interviews;

public sealed class InterviewReport : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public Guid InterviewId { get; set; }

    public int Version { get; set; }

    public string Status { get; set; } = ReportStatuses.Pending;

    public string? Report { get; set; }

    public bool CoveragePartial { get; set; }

    public string? AssessedLevel { get; set; }

    public string ModelId { get; set; } = string.Empty;

    public string PromptVersion { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

