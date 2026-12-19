using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Documents;

public sealed class ResumeVersion : IAnalysedVersion, IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public Guid ResumeId { get; set; }

    public int VersionNumber { get; set; }

    public string R2ObjectKey { get; set; } = string.Empty;

    public string OriginalFileName { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    public long FileSizeBytes { get; set; }

    public string FileHash { get; set; } = string.Empty;

    public string? ExtractedText { get; set; }

    public string ExtractionStatus { get; set; } = string.Empty;

    public string? ExtractionError { get; set; }

    public Guid? UploadId { get; set; }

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


