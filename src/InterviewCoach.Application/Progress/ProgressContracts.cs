using InterviewCoach.Application.Interviews;

namespace InterviewCoach.Application.Progress;

public sealed record ProgressOverviewView(
    string CareerProfileKey,
    string DisplayName,
    int ProfileVersionNumber,
    string RubricVersion,
    int CompletedReportCount,
    IReadOnlyList<RecentReportView> RecentReports,
    IReadOnlyList<ComparableReportView> Comparable,
    ComparableReportView? Latest,
    ComparableReportView? Previous,
    decimal? Delta,
    IReadOnlyList<ProgressDimensionView> Dimensions,
    IReadOnlyList<RecurringGapView> RecurringGaps);

public sealed record RecentReportView(
    Guid InterviewId,
    DateTimeOffset EndedAt,
    string TargetLevel,
    string RubricVersion,
    string Mode,
    decimal Overall,
    bool Comparable);

public sealed record ComparableReportView(
    Guid InterviewId,
    DateTimeOffset EndedAt,
    string TargetLevel,
    string RubricVersion,
    decimal Overall,
    IReadOnlyList<ReportDimensionView> Dimensions);

public sealed record ProgressDimensionView(
    string Key,
    string DisplayName,
    decimal Score,
    int AssessedCount,
    Guid LatestInterviewId);

public sealed record RecurringGapView(string Label, int Count, Guid LatestInterviewId);

public sealed record SkillsProgressView(
    string CareerProfileKey,
    string DisplayName,
    int ProfileVersionNumber,
    string RubricVersion,
    IReadOnlyList<SkillProgressView> Skills);

public sealed record SkillProgressView(
    Guid Id,
    string SkillKey,
    string DisplayName,
    string Category,
    IReadOnlyList<SkillCompetencyView> Competencies,
    string? Proficiency,
    string? Source,
    string? Confidence,
    int EvidenceCount,
    int QualifyingCount,
    DateTimeOffset? LastAssessedAt,
    string? ManualExplanation,
    IReadOnlyList<SkillHistoryView> History);

public sealed record SkillCompetencyView(string Key, string DisplayName);

public sealed record SkillHistoryView(
    Guid Id,
    string Source,
    string Proficiency,
    string? Confidence,
    string? Evidence,
    string? Explanation,
    DateTimeOffset AssessedAt,
    Guid? InterviewId,
    Guid? TurnId,
    string? CompetencyKey);

public sealed record ManualSkillLevelInput(
    string? CareerProfileKey,
    string? Proficiency,
    string? Explanation);

public sealed record LearningRecommendationView(
    Guid Id,
    string CareerProfileKey,
    string CompetencyKey,
    string CompetencyDisplayName,
    Guid? SkillId,
    string? SkillKey,
    string? SkillDisplayName,
    string Title,
    string Activity,
    string Rationale,
    int RecurrenceCount,
    string Status,
    Guid? SourceInterviewId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? CompletedAt);

public static class ProgressErrors
{
    public const string CareerProfileRequired = "Choose a career profile.";

    public const string ProficiencyRequired = "Choose a proficiency level.";

    public const string ExplanationInvalid = "Explain this change in 1 to 500 characters.";

    public static readonly (int Status, string Code, string Detail) CareerProfileNotFound =
        (404, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.");

    public static readonly (int Status, string Code, string Detail) SkillNotFound =
        (404, "SKILL_NOT_FOUND", "Skill not found.");

    public static readonly (int Status, string Code, string Detail) LearningRecommendationNotFound =
        (404, "LEARNING_RECOMMENDATION_NOT_FOUND", "Learning recommendation not found.");
}
