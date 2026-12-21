namespace InterviewCoach.Application.Glossary;

public sealed record GlossaryRelatedCompetencyView(
    string ProfileKey,
    string ProfileDisplayName,
    string CompetencyKey,
    string CompetencyDisplayName,
    string DeepLink);

public sealed record GlossaryRelatedQuestionView(
    string Id,
    string Question,
    string Level,
    string ProfileKey,
    string ProfileDisplayName,
    string CompetencyKey,
    string CompetencyDisplayName,
    string DeepLink);

public sealed record GlossaryEntryView(
    string Id,
    string Term,
    IReadOnlyList<string> Aliases,
    string Definition,
    string? Example,
    IReadOnlyList<string> RelatedTermIds,
    IReadOnlyList<GlossaryRelatedCompetencyView> RelatedCompetencies,
    IReadOnlyList<GlossaryRelatedQuestionView> RelatedQuestions);
