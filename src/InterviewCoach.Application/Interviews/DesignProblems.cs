namespace InterviewCoach.Application.Interviews;

public sealed record DesignChecklistItem(
    string Id, string Text, string Stage, IReadOnlyList<string> Levels, string CompetencyKey);

public sealed record DesignSource(string Title, string Publisher, string Url);

// One reviewed problem of a content file. The checklist, constraints and review status never leave the server (R25).
public sealed record DesignProblem(
    string Id,
    string Title,
    IReadOnlyList<string> Levels,
    string Goal,
    string Context,
    IReadOnlyList<string> Constraints,
    string LeadCompetencyKey,
    IReadOnlyList<string> SupportCompetencyKeys,
    IReadOnlyList<DesignChecklistItem> Checklist,
    IReadOnlyList<DesignSource> Sources,
    string ReviewStatus);

public static class DesignStages
{
    public const string Requirements = "requirements";
    public const string HighLevel = "high_level";
    public const string DeepDive = "deep_dive";
    public const string Failure = "failure";
    public const string Summary = "summary";

    public static IReadOnlyList<string> All { get; } = [Requirements, HighLevel, DeepDive, Failure, Summary];
}
