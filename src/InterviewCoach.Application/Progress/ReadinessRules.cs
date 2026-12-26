using InterviewCoach.Domain.Interviews;

namespace InterviewCoach.Application.Progress;

// The caller filters the evidence; these rules only judge it.
public static class ReadinessRules
{
    public const int WindowDays = 120;

    public const string NotEnoughEvidence = "not_enough_evidence";

    private const int CountedReports = 3;
    private const int ReportsForSummary = 2;
    private const int CoverageTarget = 60;
    private const decimal WeakWeight = 0.05m;
    private const decimal WeakBelow = 5m;
    private const int ThemeAnswers = 2;
    private const int ClearPartsNeeded = 3;

    private const string Met = "met";
    private const string NotMet = "not_met";
    private const string NoData = "no_data";

    public static decimal TargetScore(string level) => level switch
    {
        InterviewTargetLevels.Junior => 5m,
        InterviewTargetLevels.Mid => 6m,
        InterviewTargetLevels.Senior => 7.5m,
        InterviewTargetLevels.Architect => 8.5m,
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "Unknown target level."),
    };

    public static ReadinessResult Evaluate(ReadinessEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);

        var scores = evidence.Evaluations
            .Where(evaluation => evaluation.Scores.Count > 0)
            .GroupBy(evaluation => evaluation.CompetencyKey)
            .ToDictionary(
                group => group.Key,
                group => Round(group.Average(evaluation => (decimal)evaluation.Scores.Average())));

        var requirements = new List<ReadinessRequirement>
        {
            Interviews(evidence),
            Score(evidence),
            Coverage(evidence, scores),
            WeakSkills(evidence, scores),
        };
        if (evidence.BehavioralApplies && evidence.Level != InterviewTargetLevels.Junior)
        {
            requirements.Add(Behavioral(evidence));
        }

        var met = requirements.Count(requirement => requirement.State == Met);
        var state = evidence.Reports.Count < ReportsForSummary
            ? NotEnoughEvidence
            : met == requirements.Count ? "all_met" : "some_open";
        return new ReadinessResult(state, met, requirements.Count, requirements);
    }

    private static ReadinessRequirement Interviews(ReadinessEvidence evidence)
    {
        var count = evidence.Reports.Count;
        var state = count >= CountedReports ? Met : count > 0 ? NotMet : NoData;
        return Requirement("interviews", state, count, CountedReports, new ReadinessAction("interview"));
    }

    private static ReadinessRequirement Score(ReadinessEvidence evidence)
    {
        var target = TargetScore(evidence.Level);
        var newest = evidence.Reports
            .OrderByDescending(report => report.EndedAt)
            .Take(CountedReports)
            .ToList();
        if (newest.Count < CountedReports)
        {
            return Requirement("score", NoData, null, target, new ReadinessAction("interview"));
        }

        var current = Round(newest.Average(report => report.Overall));
        var lowest = newest
            .SelectMany(report => report.Dimensions)
            .Where(dimension => dimension.Score is not null)
            .GroupBy(dimension => dimension.Key)
            .OrderBy(group => group.Average(dimension => (decimal)dimension.Score!.Value))
            .ThenBy(group => Position(evidence.DimensionOrder, group.Key))
            .Select(group => group.First())
            .FirstOrDefault();
        var action = lowest is null
            ? new ReadinessAction("interview")
            : new ReadinessAction(
                "practice_dimension",
                DimensionKey: lowest.Key,
                DimensionName: lowest.Name,
                InterviewId: newest[0].InterviewId);
        return Requirement("score", current >= target ? Met : NotMet, current, target, action);
    }

    private static ReadinessRequirement Coverage(
        ReadinessEvidence evidence, IReadOnlyDictionary<string, decimal> scores)
    {
        var held = evidence.Competencies.Where(competency => scores.ContainsKey(competency.Key)).ToList();
        var total = evidence.Competencies.Sum(competency => competency.Weight);
        decimal? share = held.Count == 0 || total <= 0
            ? null
            : Math.Floor(held.Sum(competency => competency.Weight) * 100 / total);
        var state = share is null ? NoData : share >= CoverageTarget ? Met : NotMet;

        // OrderByDescending is stable, so equal weights keep the profile order.
        var missing = evidence.Competencies
            .Where(competency => !scores.ContainsKey(competency.Key))
            .OrderByDescending(competency => competency.Weight)
            .FirstOrDefault();
        return Requirement(
            "coverage", state, share, CoverageTarget, CompetencyAction("competency_evidence", missing));
    }

    private static ReadinessRequirement WeakSkills(
        ReadinessEvidence evidence, IReadOnlyDictionary<string, decimal> scores)
    {
        var inScope = evidence.Competencies
            .Where(competency => competency.Weight >= WeakWeight && scores.ContainsKey(competency.Key))
            .ToList();
        var weak = inScope
            .Where(competency => scores[competency.Key] < WeakBelow)
            .OrderBy(competency => scores[competency.Key])
            .ThenByDescending(competency => competency.Weight)
            .ToList();
        var state = inScope.Count == 0 ? NoData : weak.Count == 0 ? Met : NotMet;
        var practice = weak.FirstOrDefault()
            ?? evidence.Competencies.OrderByDescending(competency => competency.Weight).FirstOrDefault();
        return Requirement(
            "weak_skills",
            state,
            inScope.Count == 0 ? null : weak.Count,
            0,
            CompetencyAction("competency_practice", practice));
    }

    private static ReadinessRequirement Behavioral(ReadinessEvidence evidence)
    {
        var answers = evidence.Evaluations
            .Where(evaluation => evaluation.ClearParts is not null)
            .OrderByDescending(evaluation => evaluation.Time)
            .ThenByDescending(evaluation => evaluation.Sequence)
            .ToList();
        var clearParts = answers.Count == 0 ? null : answers[0].ClearParts;
        var state = answers.Count == 0
            ? NoData
            : answers.Count >= ThemeAnswers && clearParts >= ClearPartsNeeded ? Met : NotMet;
        return Requirement(
            "behavioral", state, answers.Count, ThemeAnswers, new ReadinessAction("behavioral_interview"), clearParts);
    }

    // A met requirement has no next step.
    private static ReadinessRequirement Requirement(
        string key,
        string state,
        decimal? current,
        decimal target,
        ReadinessAction? action,
        int? clearParts = null) =>
        new(key, state, current, target, clearParts, state == Met ? null : action);

    private static ReadinessAction? CompetencyAction(string type, ReadinessCompetency? competency) =>
        competency is null ? null : new ReadinessAction(type, competency.Key, competency.Name);

    private static decimal Round(decimal value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);

    private static int Position(IReadOnlyList<string> order, string key)
    {
        for (var index = 0; index < order.Count; index++)
        {
            if (order[index] == key)
            {
                return index;
            }
        }

        return order.Count;
    }
}
