namespace InterviewCoach.Application.Progress;

// Profile order.
public sealed record ReadinessCompetency(string Key, string Name, decimal Weight);

public sealed record ReadinessDimension(string Key, string Name, int? Score);

public sealed record ReadinessReport(
    Guid InterviewId,
    DateTimeOffset EndedAt,
    decimal Overall,
    IReadOnlyList<ReadinessDimension> Dimensions);

// ClearParts is null unless the evaluation is a theme answer (theme key and STAR).
public sealed record ReadinessEvaluation(
    string CompetencyKey,
    IReadOnlyList<int> Scores,
    int? ClearParts,
    DateTimeOffset Time,
    int Sequence);

public sealed record ReadinessEvidence(
    string Level,
    bool BehavioralApplies,
    IReadOnlyList<ReadinessCompetency> Competencies,
    IReadOnlyList<string> DimensionOrder,
    IReadOnlyList<ReadinessReport> Reports,
    IReadOnlyList<ReadinessEvaluation> Evaluations);

public sealed record ReadinessAction(
    string Type,
    string? CompetencyKey = null,
    string? CompetencyName = null,
    string? DimensionKey = null,
    string? DimensionName = null,
    Guid? InterviewId = null);

public sealed record ReadinessRequirement(
    string Key,
    string State,
    decimal? Current,
    decimal Target,
    int? ClearParts,
    ReadinessAction? Action);

public sealed record ReadinessResult(
    string State,
    int Met,
    int Total,
    IReadOnlyList<ReadinessRequirement> Requirements);

public sealed record ReadinessView(
    string CareerProfileKey,
    string TargetLevel,
    string RubricVersion,
    string State,
    int Met,
    int Total,
    IReadOnlyList<ReadinessRequirement> Requirements,
    int WindowDays,
    DateTimeOffset ComputedAt,
    bool RubricChanged);
