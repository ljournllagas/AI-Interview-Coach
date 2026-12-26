using InterviewCoach.Application.Interviews;

namespace InterviewCoach.Infrastructure.Interviews;

// Server-side normalization of one model evaluation (R2): the model never decides a score without evidence.
public static class EvaluationValidation
{
    private const int MaxEvidenceLength = 2000;

    private const int MaxStarEvidenceLength = 300;

    private static readonly string[] StarRatings = ["missing", "weak", "clear"];

    private static readonly string[] OwnershipLabels = ["own", "mixed", "team"];

    private static readonly string[] ProficiencyLabels = ["beginner", "basic", "intermediate", "advanced", "expert"];

    private static readonly string[] ConfidenceLabels = ["low", "medium", "high"];

    public static EvaluationView? Normalize(
        EvaluationModel model,
        RubricSnapshot rubric,
        Guid turnId,
        string competencyKey,
        string judgedLevel,
        bool askStar = false)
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
            // A behavioral answer says nothing about which technical topic or difficulty comes next.
            BehavioralThemes.IsBehavioralKey(competencyKey)
                ? EvaluationDirective.None
                : NormalizeDirective(model.Directive, rubric),
            askStar ? NormalizeStar(model.Star) : null);
    }

    // One bad part drops the whole STAR view; the rest of the evaluation is unaffected.
    private static StarView? NormalizeStar(StarModel? star)
    {
        var situation = NormalizeStarPart(star?.Situation);
        var task = NormalizeStarPart(star?.Task);
        var action = NormalizeStarPart(star?.Action);
        var result = NormalizeStarPart(star?.Result);
        if (situation is null || task is null || action is null || result is null)
        {
            return null;
        }

        var ownership = star!.Ownership?.Trim().ToLowerInvariant();
        var completeness = new[] { situation, task, action, result }
            .Sum(part => part.Rating == "clear" ? 1m : part.Rating == "weak" ? 0.5m : 0m);

        return new StarView(
            situation,
            task,
            action,
            result,
            OwnershipLabels.Contains(ownership) ? ownership : null,
            star.MeasurableResult,
            completeness);
    }

    private static StarPartView? NormalizeStarPart(StarPartModel? part)
    {
        var rating = part?.Rating?.Trim().ToLowerInvariant();
        if (!StarRatings.Contains(rating))
        {
            return null;
        }

        var evidence = part!.Evidence?.Trim() ?? string.Empty;
        return new StarPartView(
            rating!,
            evidence.Length <= MaxStarEvidenceLength ? evidence : evidence[..MaxStarEvidenceLength]);
    }

    public static IReadOnlyList<NormalizedSkillAssessment> NormalizeSkillAssessments(
        EvaluationModel model,
        IReadOnlyList<MappedSkill> mappedSkills)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(mappedSkills);

        var mappedKeys = mappedSkills.Select(skill => skill.Key).ToHashSet(StringComparer.Ordinal);
        var accepted = new List<NormalizedSkillAssessment>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var assessment in model.SkillAssessments ?? [])
        {
            var skillKey = assessment.SkillKey?.Trim();
            if (string.IsNullOrEmpty(skillKey) || !mappedKeys.Contains(skillKey) || seen.Contains(skillKey))
            {
                continue;
            }

            var proficiency = assessment.Proficiency?.Trim().ToLowerInvariant();
            if (proficiency is null || !ProficiencyLabels.Contains(proficiency, StringComparer.Ordinal))
            {
                continue;
            }

            var confidence = assessment.Confidence?.Trim().ToLowerInvariant();
            if (confidence is null || !ConfidenceLabels.Contains(confidence, StringComparer.Ordinal))
            {
                continue;
            }

            var evidence = assessment.Evidence?.Trim();
            if (string.IsNullOrEmpty(evidence) || evidence.Length > MaxEvidenceLength)
            {
                continue;
            }

            seen.Add(skillKey);
            accepted.Add(new NormalizedSkillAssessment(skillKey, proficiency, confidence, evidence));
        }

        return accepted;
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
