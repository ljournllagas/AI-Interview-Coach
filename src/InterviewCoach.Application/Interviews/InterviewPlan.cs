namespace InterviewCoach.Application.Interviews;

public sealed record AdaptationRules(int WrapUpMinutes, int FollowUpCapPerCompetency);

public sealed record PlanDifficulty(string MinLevel, string MaxLevel);

public sealed record PlanCompetency(
    string Key,
    string DisplayName,
    decimal Weight,
    int Minutes,
    int TargetTurns,
    string TargetLevel,
    string Objective,
    IReadOnlyList<string> ScenarioSeeds);

public sealed record PlanTurnEvidence(string CompetencyKey, bool IsFollowUp);

public sealed record InterviewPlan(
    string ProfileKey,
    int ProfileVersion,
    string RubricVersion,
    string TargetLevel,
    string StartingLevel,
    int ActiveMinutes,
    int WrapUpMinutes,
    int FollowUpCapPerCompetency,
    string PromptVersion,
    string ModelId,
    IReadOnlyDictionary<string, decimal> QuestionTypeMix,
    PlanDifficulty Difficulty,
    AdaptationRules AdaptationRules,
    IReadOnlyList<PlanCompetency> Competencies)
{
    // Not positional, so a plan stored before the behavioral round reads as empty.
    public IReadOnlyList<string> BehavioralThemes { get; init; } = [];
}
