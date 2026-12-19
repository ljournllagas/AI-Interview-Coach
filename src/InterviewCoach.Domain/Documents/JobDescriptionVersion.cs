using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Documents;

public sealed class JobDescriptionVersion : IAnalysedVersion, IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public Guid JobDescriptionId { get; set; }

    public int VersionNumber { get; set; }

    public string RawText { get; set; } = string.Empty;

    public string? Analysis { get; set; }

    public string AnalysisStatus { get; set; } = AnalysisStatuses.Pending;

    public bool AnalysisEdited { get; set; }

    public string? TextHash { get; set; }

    public string? ParserVersion { get; set; }

    public string? PromptVersion { get; set; }

    public string? ModelId { get; set; }

    public DateTimeOffset? UsedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}


