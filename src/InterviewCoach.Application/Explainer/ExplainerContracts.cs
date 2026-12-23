namespace InterviewCoach.Application.Explainer;

public static class ExplainerSources
{
    public const string Lesson = "lesson";

    public const string Reference = "reference";

    public const string PrepBank = "prep_bank";

    public const string Report = "report";

    public static readonly string[] All = [Lesson, Reference, PrepBank, Report];
}

public static class ReportExplainerItemKinds
{
    public const string ReportDimension = "report_dimension";

    public const string PriorityImprovement = "priority_improvement";

    public const string TurnImprovement = "turn_improvement";

    public const string StrongerAnswer = "stronger_answer";

    public static readonly string[] All =
        [ReportDimension, PriorityImprovement, TurnImprovement, StrongerAnswer];
}

public static class ExplainerModes
{
    public const string Simpler = "simpler";

    public const string Example = "example";

    public const string Why = "why";

    public static readonly string[] All = [Simpler, Example, Why];
}

public sealed record ExplainerRequestInput(string? Mode, int? SectionIndex);

public sealed record ReportExplainerRequestInput(
    string? Mode,
    string? ItemKind,
    string? DimensionKey,
    Guid? TurnId,
    int? ItemIndex);

public sealed record ExplainerCitation(string Kind, string SourceId, string Label);

public sealed record ExplainerView(string Mode, string Explanation, IReadOnlyList<ExplainerCitation> Citations);

public sealed record ExplainerSection(int Index, string Label, string Text);

public sealed record ExplainerCitationModel(string? SourceId);

public sealed record ExplainerModel(string? Explanation, IReadOnlyList<ExplainerCitationModel>? Citations);

public sealed record NormalizedExplainer(string Explanation, IReadOnlyList<ExplainerCitation> Citations);

public static class ExplainerErrors
{
    public static readonly (int Status, string Code, string Detail) CareerProfileNotFound =
        (404, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.");
}
