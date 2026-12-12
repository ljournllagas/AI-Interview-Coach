namespace InterviewCoach.Domain.Documents;

public interface IAnalysedVersion
{
    Guid Id { get; set; }

    int VersionNumber { get; set; }

    string? Analysis { get; set; }

    string AnalysisStatus { get; set; }

    bool AnalysisEdited { get; set; }

    string? TextHash { get; set; }

    string? ParserVersion { get; set; }

    string? PromptVersion { get; set; }

    string? ModelId { get; set; }

    DateTimeOffset? UsedAt { get; set; }

    DateTimeOffset UpdatedAt { get; set; }
}
