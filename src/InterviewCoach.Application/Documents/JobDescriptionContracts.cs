using System.Text.Json;

namespace InterviewCoach.Application.Documents;

public sealed record JobDescriptionSummary(
    Guid Id,
    string? Title,
    string? Company,
    string Status,
    int LatestVersionNumber,
    string AnalysisStatus,
    DateTimeOffset UpdatedAt);

public sealed record JobDescriptionVersionView(
    Guid Id,
    int VersionNumber,
    string Text,
    JsonElement? Analysis,
    string AnalysisStatus,
    bool AnalysisEdited,
    bool Used,
    DateTimeOffset UpdatedAt);

public sealed record JobDescriptionDetail(
    Guid Id,
    string? Title,
    string? Company,
    string Status,
    JobDescriptionVersionView LatestVersion);

public sealed record CreateJobDescriptionInput(string? Text);

public sealed record UpdateJobDescriptionInput(string? Title, string? Company, string? Text);

public sealed record AnalyzeInput(bool Force);
