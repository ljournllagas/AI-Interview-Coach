using System.Text.Json;
using System.Text.Json.Serialization;
using InterviewCoach.Application.Leaderboards;

namespace InterviewCoach.Application.Interviews;

public sealed record ReportSnapshot(ReportDocument Document, IReadOnlyList<ReportEvaluationView> Evaluations);

public sealed record ReportEvaluationView(
    Guid TurnId,
    int Sequence,
    string Question,
    string JudgedLevel,
    string CompetencyKey,
    IReadOnlyList<EvaluationDimension> Dimensions,
    string[] Strengths,
    string[] Weaknesses,
    string ImprovedAnswer,
    EvaluationDirective Directive,
    bool IsHinted,
    StarView? Star = null,
    ScoreCheckView? ScoreCheck = null,
    bool FirstCheckOutdated = false,
    string? Stage = null,
    DesignBoard? Board = null);

public sealed record ReportView(
    Guid Id,
    Guid InterviewId,
    int Version,
    string Status,
    string? AssessedLevel,
    bool CoveragePartial,
    JsonElement? Report,
    IReadOnlyList<ReportEvaluationView> Evaluations,
    IReadOnlyList<ComparableInterview> Comparable,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    ReportSignalPointsView? SignalPoints,
    string Format);

// Only complete returns this shape; the other lifecycle routes keep InterviewEnvelope without a report status (R5).
public sealed record CompleteInterviewResponse(
    InterviewDetail Interview,
    TurnView? LatestTurn,
    bool Ended,
    string? ReportStatus);

// The model's report output; overall is re-computed server-side from assessed weights (R5).
public sealed record ReportModel(
    decimal? Overall,
    string? AssessedLevel,
    IReadOnlyList<ReportDimensionModel>? Dimensions,
    string[]? Strengths,
    string[]? Weaknesses,
    string? RecommendedPractice,
    ReportCoverageModel? Coverage,
    IReadOnlyList<ReportRecommendationModel>? Recommendations = null);

public sealed record ReportRecommendationModel(
    string? CompetencyKey,
    string? SkillKey,
    string? Title,
    string? Activity,
    string? Rationale);

public sealed record ReportRecommendationView(
    string CompetencyKey,
    string? SkillKey,
    string Title,
    string Activity,
    string Rationale);

public sealed record ReportDimensionModel(
    string? Key,
    string? DisplayName,
    decimal? Score,
    bool? Assessed,
    decimal? Weight,
    string? Evidence);

public sealed record ReportCoverageModel(
    string[]? CoveredCompetencies,
    string[]? MissedCompetencies);

public sealed record ReportDimensionView(
    string Key,
    string DisplayName,
    int? Score,
    bool Assessed,
    decimal Weight,
    string Evidence);

public sealed record ReportCoverageView(
    string[] CoveredCompetencies,
    string[] MissedCompetencies);

public sealed record ReportImprovedAnswer(Guid TurnId, string Example);

// The stored report JSON (R5): coverage and improved answers are derived by the server.
public sealed record ReportDocument(
    decimal Overall,
    string AssessedLevel,
    IReadOnlyList<ReportDimensionView> Dimensions,
    string[] Strengths,
    string[] Weaknesses,
    IReadOnlyList<ReportImprovedAnswer> ImprovedAnswers,
    string RecommendedPractice,
    ReportCoverageView Coverage,
    IReadOnlyList<ReportRecommendationView> Recommendations,
    // Only a design round has one; a standard report has no such field (R23).
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DesignCheckView? DesignCheck = null);

// One Turn as coverage evidence: only an answered Turn counts as covered.
public sealed record ReportTurnEvidence(int Sequence, string CompetencyKey, bool Answered);
