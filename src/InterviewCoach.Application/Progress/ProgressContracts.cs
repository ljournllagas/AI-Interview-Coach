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
    bool Comparable,
    string Format);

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

public sealed record LearningPlanView(
    string CareerProfileKey,
    string DisplayName,
    int ProfileVersionNumber,
    int CompletedCount,
    IReadOnlyList<LearningPlanItemView> Items,
    IReadOnlyList<LearningPlanSuggestionView> Suggested);

public sealed record LearningPlanItemView(
    Guid Id,
    string CompetencyKey,
    string CompetencyDisplayName,
    string Category,
    decimal CoverageWeight,
    string Mastery,
    int? MasteryScore,
    int EvidenceCount,
    int InterviewEvidenceCount,
    int DrillEvidenceCount,
    int CodingEvidenceCount,
    DateTimeOffset? LastPracticedAt,
    DateTimeOffset? NextReviewAt,
    bool ReviewDue,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record LearningPlanSuggestionView(
    string CompetencyKey,
    string CompetencyDisplayName,
    string Category,
    decimal CoverageWeight,
    decimal Priority,
    int AssessedSkillCount,
    int SkillCount);

public sealed record ProgressActivityCountsView(
    int Reviews,
    int Lessons,
    int QuizAttempts,
    int QuizMisses,
    int DrillRatings,
    int PrepBankRatings,
    int GlossaryRatings,
    int PracticeDrills,
    int CodingAttempts,
    int Interviews,
    int Total);

public sealed record ProgressActivityEventView(
    string Id,
    string Type,
    DateTimeOffset OccurredAt,
    string Href);

public sealed record ProgressActivityView(
    DateTimeOffset WeekStart,
    DateTimeOffset WeekEnd,
    ProgressActivityCountsView Counts,
    IReadOnlyList<ProgressActivityEventView> Timeline);

public static class ProgressErrors
{
    public const string CareerProfileRequired = "Choose a career profile.";

    public const string LearningPlanCompetencyInvalid = "Choose a competency from this career profile.";

    public const string ProficiencyRequired = "Choose a proficiency level.";

    public const string ExplanationInvalid = "Explain this change in 1 to 500 characters.";

    public static readonly (int Status, string Code, string Detail) CareerProfileNotFound =
        (404, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.");

    public static readonly (int Status, string Code, string Detail) SkillNotFound =
        (404, "SKILL_NOT_FOUND", "Skill not found.");

    public static readonly (int Status, string Code, string Detail) LearningRecommendationNotFound =
        (404, "LEARNING_RECOMMENDATION_NOT_FOUND", "Learning recommendation not found.");

    public static readonly (int Status, string Code, string Detail) LearningPlanItemNotFound =
        (404, "LEARNING_PLAN_ITEM_NOT_FOUND", "Learning plan item not found.");
}
