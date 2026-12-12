using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;

namespace InterviewCoach.Infrastructure.Interviews;

// Server-side report normalization (R5): the model never decides coverage, improved answers or the overall.
public static class ReportValidation
{
    private static readonly string[] Levels =
    [
        InterviewTargetLevels.Junior,
        InterviewTargetLevels.Mid,
        InterviewTargetLevels.Senior,
        InterviewTargetLevels.Architect,
    ];

    public static ReportDocument? Normalize(
        ReportModel model,
        RubricSnapshot rubric,
        InterviewPlan plan,
        IReadOnlyList<ReportTurnEvidence> turns,
        IReadOnlyList<EvaluationView> evaluations,
        string targetLevel,
        string startingLevel)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(rubric);
        ArgumentNullException.ThrowIfNull(plan);

        var dimensions = new List<ReportDimensionView>();
        foreach (var rubricDimension in rubric.Dimensions)
        {
            var candidate = model.Dimensions?
                .FirstOrDefault(dimension => dimension.Key?.Trim() == rubricDimension.Key);
            var evidence = candidate?.Evidence?.Trim() ?? string.Empty;
            var assessed = candidate?.Score is { } score && evidence.Length > 0;
            dimensions.Add(new ReportDimensionView(
                rubricDimension.Key,
                rubricDimension.DisplayName,
                assessed ? Clamp(candidate!.Score!.Value) : null,
                assessed,
                rubricDimension.Weight,
                evidence));
        }

        var assessedDimensions = dimensions.Where(dimension => dimension.Assessed).ToList();
        if (assessedDimensions.Count == 0)
        {
            return null;
        }

        var totalWeight = assessedDimensions.Sum(dimension => dimension.Weight);
        var overall = totalWeight <= 0m
            ? 0m
            : Math.Round(
                assessedDimensions.Sum(dimension => dimension.Weight * dimension.Score!.Value) / totalWeight,
                1,
                MidpointRounding.AwayFromZero);

        var answered = turns
            .Where(turn => turn.Answered)
            .Select(turn => turn.CompetencyKey)
            .ToHashSet(StringComparer.Ordinal);
        var covered = plan.Competencies
            .Where(competency => answered.Contains(competency.Key))
            .Select(competency => competency.Key)
            .ToArray();
        var missed = plan.Competencies
            .Where(competency => !answered.Contains(competency.Key))
            .Select(competency => competency.Key)
            .ToArray();

        return new ReportDocument(
            overall,
            AssessedLevel(model.AssessedLevel, targetLevel, startingLevel),
            dimensions,
            model.Strengths ?? [],
            model.Weaknesses ?? [],
            evaluations
                .Select(evaluation => new ReportImprovedAnswer(evaluation.TurnId, evaluation.ImprovedAnswer))
                .ToList(),
            model.RecommendedPractice ?? string.Empty,
            new ReportCoverageView(covered, missed));
    }

    // A completed report is partial when a planned competency was never answered or a dimension is unassessed.
    public static bool IsPartial(ReportDocument report) =>
        report.Coverage.MissedCompetencies.Length > 0
        || report.Dimensions.Any(dimension => !dimension.Assessed);

    private static string AssessedLevel(string? modelLevel, string targetLevel, string startingLevel)
    {
        var normalized = modelLevel?.Trim().ToLowerInvariant();
        return targetLevel == InterviewTargetLevels.AiAssessed && normalized is not null && Levels.Contains(normalized)
            ? normalized
            : startingLevel;
    }

    private static int Clamp(decimal score)
    {
        var rounded = Math.Round(score, MidpointRounding.AwayFromZero);
        var clamped = Math.Clamp(rounded, 1m, 10m);
        return (int)clamped;
    }
}
