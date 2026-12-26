using System.Text.Json.Serialization;

namespace InterviewCoach.Application.Interviews;

public sealed record EvaluationDimension(
    string Key,
    string DisplayName,
    int? Score,
    bool Assessed,
    string Evidence);

// The directive column is the single authoritative copy; the model's raw directive is never kept in scores (R2).
public sealed record EvaluationDirective(string Type, string? CompetencyKey, string? Note)
{
    public static readonly EvaluationDirective None = new(EvaluationDirectiveTypes.None, null, null);
}

public static class EvaluationDirectiveTypes
{
    public const string Topic = "topic";

    public const string Difficulty = "difficulty";

    public const string None = "none";
}

// STAR belongs to the answer's structure, never to its scores. Rating is "missing", "weak" or "clear".
public sealed record StarPartView(string Rating, string Evidence);

public sealed record StarView(
    StarPartView Situation,
    StarPartView Task,
    StarPartView Action,
    StarPartView Result,
    string? Ownership,
    bool? MeasurableResult,
    decimal Completeness);

public sealed record StarPartModel(string? Rating, string? Evidence);

public sealed record StarModel(
    StarPartModel? Situation,
    StarPartModel? Task,
    StarPartModel? Action,
    StarPartModel? Result,
    string? Ownership,
    bool? MeasurableResult);

public sealed record EvaluationView(
    Guid TurnId,
    string JudgedLevel,
    string CompetencyKey,
    IReadOnlyList<EvaluationDimension> Dimensions,
    string[] Strengths,
    string[] Weaknesses,
    string ImprovedAnswer,
    EvaluationDirective Directive,
    StarView? Star = null);

// Hidden while the Interview is open: Evaluation is omitted from JSON rather than serialized as null (R4/R8).
public sealed record TurnEvaluationResponse(
    string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] EvaluationView? Evaluation = null)
{
    public const string Recorded = "recorded";
}

public sealed record EvaluationModel(
    IReadOnlyList<EvaluationDimensionModel>? Dimensions,
    string[]? Strengths,
    string[]? Weaknesses,
    string? ImprovedAnswer,
    EvaluationDirectiveModel? Directive,
    IReadOnlyList<SkillAssessmentModel>? SkillAssessments = null,
    StarModel? Star = null);

public sealed record SkillAssessmentModel(
    string? SkillKey,
    string? Proficiency,
    string? Confidence,
    string? Evidence);

public sealed record MappedSkill(string Key, string DisplayName);

public sealed record NormalizedSkillAssessment(
    string SkillKey,
    string Proficiency,
    string Confidence,
    string Evidence);

// Score and evidence stay loose so the server normalization is reachable (R2).
public sealed record EvaluationDimensionModel(
    string? Key,
    string? DisplayName,
    decimal? Score,
    bool? Assessed,
    string? Evidence);

public sealed record EvaluationDirectiveModel(string? Type, string? CompetencyKey, string? Note);

// Fixed status, code and detail per error; nothing answer-derived reaches a Problem Details response (R12).
public static class EvaluationErrors
{
    public static readonly (int Status, string Code, string Detail) TurnNotFound =
        (404, "TURN_NOT_FOUND", "Turn not found.");

    public static readonly (int Status, string Code, string Detail) TurnNotAnswered =
        (409, "TURN_NOT_ANSWERED", "Answer the turn first.");

    public static readonly (int Status, string Code, string Detail) AiOutputInvalid =
        (502, "AI_OUTPUT_INVALID", "The AI provider returned output that could not be used.");
}
