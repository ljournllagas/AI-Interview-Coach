namespace InterviewCoach.Application.Interviews;

// An earlier Interview with a Turn on the problem.
public sealed record DesignAttempt(string ProblemId, string TargetLevel, DateTimeOffset StartedAt);

public static class DesignRoundRules
{
    private const string Reviewed = "reviewed";
    private const string Draft = "draft";

    public static IReadOnlyList<DesignProblem> Available(
        IReadOnlyList<DesignProblem> profileProblems,
        string level,
        IReadOnlySet<string> publishedKeys,
        bool allowDraft) =>
        profileProblems
            .Where(problem => problem.Levels.Contains(level)
                && publishedKeys.Contains(problem.LeadCompetencyKey)
                && problem.SupportCompetencyKeys.All(publishedKeys.Contains)
                && (problem.ReviewStatus == Reviewed || (allowDraft && problem.ReviewStatus == Draft)))
            .ToList();

    // competencySkillKeys maps a competency key to its skill keys.
    public static DesignProblem Select(
        IReadOnlyList<DesignProblem> available,
        string level,
        IReadOnlyList<DesignAttempt> attempts,
        IReadOnlySet<string> jobSkillKeys,
        IReadOnlyDictionary<string, IReadOnlyList<string>> competencySkillKeys)
    {
        var undone = available
            .Where(problem => !attempts.Any(attempt =>
                attempt.ProblemId == problem.Id && attempt.TargetLevel == level))
            .ToList();

        // Both sorts are stable, so problems that tie keep the file order.
        return (undone.Count > 0 ? undone : available)
            .OrderByDescending(problem => problem.SupportCompetencyKeys
                .Prepend(problem.LeadCompetencyKey)
                .SelectMany(key => competencySkillKeys.GetValueOrDefault(key) ?? [])
                .Distinct()
                .Count(jobSkillKeys.Contains))
            .ThenBy(problem => attempts
                .Where(attempt => attempt.ProblemId == problem.Id)
                .Select(attempt => attempt.StartedAt)
                .DefaultIfEmpty(DateTimeOffset.MinValue)
                .Max())
            .First();
    }

    // Each stage ends at its cumulative share of the active time; summary has no end.
    public static IReadOnlyList<DesignStageView> StageViews(int durationMinutes, IReadOnlyList<PlanStage> stages)
    {
        var activeSeconds = (durationMinutes - InterviewPlanner.WrapUpMinutes) * 60;
        var percent = 0;
        return stages
            .Select(stage => new DesignStageView(
                stage.Key,
                stage.Key == DesignStages.Summary ? null : activeSeconds * (percent += stage.Percent) / 100))
            .ToList();
    }
}
