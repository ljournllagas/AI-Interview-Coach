namespace InterviewCoach.Application.Projects;

public sealed record ProjectCheck(string Id, string Text);

public sealed record ProjectLink(string Title, string Url);

public sealed record ProjectReading(string CompetencyKey, string QuestionId);

public sealed record ProjectStep(
    string Id,
    string Title,
    string Build,
    string? Safety,
    IReadOnlyList<ProjectCheck> Checks,
    string Hint,
    IReadOnlyList<ProjectLink>? Links,
    IReadOnlyList<ProjectReading> ReadFirst,
    ProjectReading? ReadAfter);

public sealed record ProjectQuestion(string Id, string? StepId, string Text, IReadOnlyList<string> Points);

public sealed record ProjectContent(
    string ProfileKey,
    string ProjectKey,
    int Version,
    string ReviewStatus,
    string Title,
    string CvLine,
    string Story,
    IReadOnlyList<string> Rules,
    string Tools,
    string AiNote,
    IReadOnlyList<ProjectStep> Steps,
    string QuestionsOpenAfter,
    IReadOnlyList<ProjectQuestion> Questions);

public sealed record ProjectSummary(string ProfileKey, string ProjectKey);

public sealed record ProjectProgressView(
    ProjectContent Project,
    IReadOnlyList<string> DoneIds,
    IReadOnlyDictionary<string, string> Answers);

public sealed record ProjectCheckInput(bool? Done);

public sealed record ProjectCheckView(string ItemId, bool Done);

public sealed record ProjectAnswerInput(string? Answer);

public sealed record ProjectAnswerView(string ItemId, string? Answer);

public static class ProjectErrors
{
    public static readonly (int Status, string Code, string Detail) NotFound =
        (404, "PROJECT_NOT_FOUND", "Project not found.");
}
