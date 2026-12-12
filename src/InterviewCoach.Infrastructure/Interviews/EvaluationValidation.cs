using InterviewCoach.Application.Interviews;

namespace InterviewCoach.Infrastructure.Interviews;

// Server-side normalization of one model evaluation (R2): the model never decides a score without evidence.
public static class EvaluationValidation
{
    public static EvaluationView? Normalize(
        EvaluationModel model,
        RubricSnapshot rubric,
        Guid turnId,
        string competencyKey,
        string judgedLevel)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(rubric);

        var dimensions = new List<EvaluationDimension>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var dimension in model.Dimensions ?? [])
        {
            var key = dimension.Key?.Trim();
            if (string.IsNullOrEmpty(key) || !seen.Add(key))
            {
                continue;
            }

            var rubricDimension = rubric.Dimensions.FirstOrDefault(item => item.Key == key);
            if (rubricDimension is null)
            {
                continue;
            }

            var evidence = dimension.Evidence?.Trim() ?? string.Empty;
            var assessed = dimension.Score is { } score && evidence.Length > 0;
            dimensions.Add(new EvaluationDimension(
                key,
                rubricDimension.DisplayName,
                assessed ? Clamp(dimension.Score!.Value) : null,
                assessed,
                evidence));
        }

        if (dimensions.Count == 0)
        {
            return null;
        }

        return new EvaluationView(
            turnId,
            judgedLevel,
            competencyKey,
            dimensions,
            model.Strengths ?? [],
            model.Weaknesses ?? [],
            model.ImprovedAnswer ?? string.Empty,
            NormalizeDirective(model.Directive, rubric));
    }

    private static int Clamp(decimal score)
    {
        var rounded = Math.Round(score, MidpointRounding.AwayFromZero);
        var clamped = Math.Clamp(rounded, 1m, 10m);
        return (int)clamped;
    }

    private static EvaluationDirective NormalizeDirective(
        EvaluationDirectiveModel? directive,
        RubricSnapshot rubric)
    {
        var type = directive?.Type?.Trim().ToLowerInvariant();
        if (type is not (EvaluationDirectiveTypes.Topic or EvaluationDirectiveTypes.Difficulty))
        {
            return EvaluationDirective.None;
        }

        var competencyKey = directive!.CompetencyKey?.Trim();
        if (string.IsNullOrEmpty(competencyKey) || !rubric.CompetencyKeys.Contains(competencyKey))
        {
            competencyKey = null;
        }

        return new EvaluationDirective(
            type,
            competencyKey,
            string.IsNullOrWhiteSpace(directive.Note) ? null : directive.Note!.Trim());
    }
}
