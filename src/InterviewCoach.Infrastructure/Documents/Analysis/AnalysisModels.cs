namespace InterviewCoach.Infrastructure.Documents.Analysis;

public sealed record Skill(string Name, string? SkillKey);

public sealed record JobDescriptionAnalysis(
    string Title,
    string? Company,
    string Summary,
    string Seniority,
    IReadOnlyList<Skill> RequiredSkills,
    IReadOnlyList<Skill> NiceToHaveSkills,
    IReadOnlyList<string> Responsibilities);

public sealed record ResumeRole(
    string Title,
    string Company,
    string? StartDate,
    string? EndDate,
    IReadOnlyList<string> Highlights);

public sealed record ResumeAnalysis(
    string Summary,
    string SenioritySignal,
    decimal? YearsOfExperience,
    IReadOnlyList<Skill> Skills,
    IReadOnlyList<ResumeRole> Roles);

public sealed record CatalogueSkill(string Key, string DisplayName);
