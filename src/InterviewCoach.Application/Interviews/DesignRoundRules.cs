namespace InterviewCoach.Application.Interviews;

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
}
