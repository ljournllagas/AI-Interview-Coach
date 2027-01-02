namespace InterviewCoach.Application.Interviews;

// An earlier Interview with a Turn on the problem.
public sealed record DesignAttempt(string ProblemId, string TargetLevel, DateTimeOffset StartedAt);

public static class DesignRoundRules
{
    private const string Reviewed = "reviewed";
    // On by the owner's decision before a person reviewed it.
    private const string Released = "released";
    private const string Draft = "draft";
    private const int MaxTurnsPerStage = 4;

    public static IReadOnlyList<DesignProblem> Available(
        IReadOnlyList<DesignProblem> profileProblems,
        string level,
        IReadOnlySet<string> publishedKeys,
        bool allowDraft) =>
        profileProblems
            .Where(problem => problem.Levels.Contains(level)
                && publishedKeys.Contains(problem.LeadCompetencyKey)
                && problem.SupportCompetencyKeys.All(publishedKeys.Contains)
                && (problem.ReviewStatus is Reviewed or Released || (allowDraft && problem.ReviewStatus == Draft)))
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

    // turnStages is the stage of each Turn so far, in order. A stage moves one step at most.
    public static string NextStage(
        int durationMinutes,
        IReadOnlyList<PlanStage> stages,
        IReadOnlyList<string> turnStages,
        int activeSeconds)
    {
        var current = turnStages[^1];
        var views = StageViews(durationMinutes, stages).ToList();
        var index = views.FindIndex(view => view.Key == current);
        // Summary has no end time, so it never moves on.
        var done = views[index].EndsAtSecond is { } end
            && (activeSeconds >= end || turnStages.Count(stage => stage == current) >= MaxTurnsPerStage);
        return done ? views[index + 1].Key : current;
    }

    public static bool RoundComplete(IReadOnlyList<string> turnStages, bool lastAnswered) =>
        lastAnswered && turnStages.Count(stage => stage == DesignStages.Summary) >= MaxTurnsPerStage;

    // Deep dive and failure Turns take the support competencies in turn; the other stages use the lead.
    public static string CompetencyFor(InterviewPlan plan, string stage, IReadOnlyList<string> turnStages)
    {
        if (!IsSupportStage(stage))
        {
            return plan.Competencies[0].Key;
        }

        return plan.Competencies[1 + turnStages.Count(IsSupportStage) % (plan.Competencies.Count - 1)].Key;
    }

    private static bool IsSupportStage(string stage) =>
        stage is DesignStages.DeepDive or DesignStages.Failure;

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
