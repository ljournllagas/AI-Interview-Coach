namespace InterviewCoach.Application.CareerProfiles;

public sealed record CompetencyHubView(
    string ProfileKey,
    string ProfileDisplayName,
    int ProfileVersionNumber,
    string RubricVersion,
    CompetencyView Competency,
    CompetencyHubMasteryView Mastery,
    IReadOnlyList<CompetencyHubResourceView> StudyResources,
    IReadOnlyList<CompetencyHubStudyWorkspaceView> StudyWorkspaces,
    IReadOnlyList<CompetencyHubPrepQuestionView> PrepQuestions,
    IReadOnlyList<CompetencyHubDrillView> Drills,
    IReadOnlyList<CompetencyHubChallengeView> CodingChallenges);

public sealed record CompetencyHubMasteryView(
    string Mastery,
    int? MasteryScore,
    int EvidenceCount,
    int InterviewEvidenceCount,
    int DrillEvidenceCount,
    int CodingEvidenceCount,
    DateTimeOffset? LastPracticedAt,
    DateTimeOffset? NextReviewAt,
    bool ReviewDue);

public sealed record CompetencyHubResourceView(string Kind, string Title, string? Url, string Notes);

public sealed record CompetencyHubStudyWorkspaceView(Guid Id, string Topic, DateTimeOffset UpdatedAt);

public sealed record CompetencyHubPrepQuestionView(string Id, string Level, string Question);

public sealed record CompetencyHubDrillView(string Id, string Title);

public sealed record CompetencyHubChallengeView(string Key, string Title, string Language, string Difficulty);

public static class CompetencyHubErrors
{
    public static readonly (int Status, string Code, string Detail) CompetencyNotFound =
        (404, "COMPETENCY_NOT_FOUND", "Competency not found.");
}
