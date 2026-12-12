using System.Text.Json;

namespace InterviewCoach.Application.Documents;

public sealed record UploadIntentInput(
    string? FileName,
    string? ContentType,
    long SizeBytes,
    string? Sha256,
    Guid? ResumeId);

public sealed record UploadIntentResponse(
    string UploadId,
    string UploadUrl,
    IReadOnlyDictionary<string, string> RequiredHeaders,
    DateTimeOffset ExpiresAt);

public sealed record CompleteUploadInput(string? UploadId);

public sealed record ResumeSummary(
    Guid Id,
    string DisplayName,
    string Status,
    int LatestVersionNumber,
    string ExtractionStatus,
    string AnalysisStatus,
    DateTimeOffset UpdatedAt);

public sealed record ResumeVersionView(
    Guid Id,
    int VersionNumber,
    string OriginalFileName,
    string ContentType,
    long FileSizeBytes,
    string ExtractionStatus,
    string? ExtractionError,
    string? ExtractedText,
    JsonElement? Analysis,
    string AnalysisStatus,
    bool AnalysisEdited,
    bool Used,
    DateTimeOffset UpdatedAt);

public sealed record ResumeDetail(
    Guid Id,
    string DisplayName,
    string Status,
    ResumeVersionView LatestVersion);

public sealed record CompletedUpload(ResumeDetail Detail, bool Created);

public sealed record RenameResumeInput(string? DisplayName);

public sealed record UpdateTextInput(string? Text);
