namespace InterviewCoach.Application.Interviews;

public sealed record PlanCompetencySource(
    string Key,
    string DisplayName,
    decimal CoverageWeight,
    IReadOnlyDictionary<string, string> LevelExpectations,
    IReadOnlyList<string> ScenarioSeeds,
    IReadOnlyList<string> SkillKeys,
    int SortOrder);

public sealed record PriorTurnEvidence(string CompetencyKey, DateTimeOffset AnsweredAt);

public sealed record JobDescriptionSignals(
    string? Title,
    IReadOnlyList<string> RequiredSkillKeys,
    IReadOnlyList<string> NiceToHaveSkillKeys);

public sealed record PlanInput(
    string ProfileKey,
    int ProfileVersion,
    string RubricVersion,
    string TargetLevel,
    IReadOnlyList<PlanCompetencySource> Competencies,
    JobDescriptionSignals? JobSignals,
    IReadOnlyList<PriorTurnEvidence> PriorTurns,
    int DurationLimitMinutes,
    string ReasoningModelId,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>> QuestionBlueprint,
    string Channel,
    string? PreferredCompetencyKey = null);
