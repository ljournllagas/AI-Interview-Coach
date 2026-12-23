namespace InterviewCoach.Application.PrepBriefs;

public sealed record PrepBriefContent(
    string Summary,
    IReadOnlyList<PrepRequirementView> Requirements,
    IReadOnlyList<PrepGapView> Gaps,
    IReadOnlyList<PrepQuestionView> LikelyQuestions,
    IReadOnlyList<string> StudyActions);

public sealed record PrepRequirementView(
    string Requirement,
    string Importance,
    string Status,
    string ResumeEvidence,
    string InterviewEvidence,
    string Action);

public sealed record PrepGapView(
    string Title,
    string Priority,
    string Why,
    string Action);

public sealed record PrepQuestionView(
    string Question,
    string Kind,
    string Focus);

public sealed record PrepBriefCodingAttemptView(
    Guid Id,
    string Status,
    int PassedTests,
    int TotalTests,
    DateTimeOffset CreatedAt);

public sealed record PrepBriefCodingRecommendationView(
    string ChallengeKey,
    string ChallengeTitle,
    string Language,
    string Difficulty,
    string? GapTitle,
    string Reason,
    PrepBriefCodingAttemptView? LatestAttempt);

public sealed record PrepBriefStudyLinkView(
    string Section,
    int Index,
    string CompetencyKey,
    string CompetencyDisplayName);

public sealed record PrepBriefView(
    Guid Id,
    Guid JobDescriptionId,
    Guid JobDescriptionVersionId,
    string JobDescriptionTitle,
    int JobDescriptionVersionNumber,
    Guid? ResumeId,
    Guid? ResumeVersionId,
    string? ResumeName,
    int? ResumeVersionNumber,
    string CareerProfileKey,
    string CareerProfileDisplayName,
    PrepBriefContent Content,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? RecommendedCodingChallengeKey,
    IReadOnlyList<PrepBriefCodingRecommendationView> RecommendedCodingChallenges,
    IReadOnlyList<PrepBriefStudyLinkView> StudyLinks);

public sealed record PrepBriefInput(string? CareerProfileKey, Guid? ResumeVersionId);

public sealed record PrepBriefModel(
    string? Summary,
    IReadOnlyList<PrepRequirementModel>? Requirements,
    IReadOnlyList<PrepGapModel>? Gaps,
    IReadOnlyList<PrepQuestionModel>? LikelyQuestions,
    IReadOnlyList<string>? StudyActions);

public sealed record PrepRequirementModel(
    string? Requirement,
    string? Importance,
    string? Status,
    string? ResumeEvidence,
    string? InterviewEvidence,
    string? Action);

public sealed record PrepGapModel(
    string? Title,
    string? Priority,
    string? Why,
    string? Action);

public sealed record PrepQuestionModel(
    string? Question,
    string? Kind,
    string? Focus);

public static class PrepBriefErrors
{
    public static readonly (int Status, string Code, string Detail) NotFound =
        (404, "PREP_BRIEF_NOT_FOUND", "Prep brief not found.");

    public static readonly (int Status, string Code, string Detail) InputNotReady =
        (409, "PREP_BRIEF_INPUT_NOT_READY", "Analyse the job description and resume before generating a prep brief.");
}
