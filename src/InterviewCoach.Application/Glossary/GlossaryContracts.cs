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

// Rated: the learner rated just now, so an unchanged rating restarts its review date. Bookmark saves omit it.
public sealed record GlossaryProgressInput(string? Rating, bool? Saved, bool? Rated = null);

public sealed record GlossaryProgressView(
    string TermId,
    string? Rating,
    DateTimeOffset? RatedAt,
    bool Saved,
    DateTimeOffset UpdatedAt,
    // Set on save responses only; list responses leave it null.
    DateTimeOffset? NextReviewAt = null);

public static class GlossaryProgressErrors
{
    public static readonly (int Status, string Code, string Detail) TermNotFound =
        (404, "GLOSSARY_TERM_NOT_FOUND", "Glossary term not found.");
}
