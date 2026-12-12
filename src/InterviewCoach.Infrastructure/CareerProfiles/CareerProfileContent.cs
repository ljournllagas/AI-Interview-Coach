using System.Text.Json.Nodes;

namespace InterviewCoach.Infrastructure.CareerProfiles;

public sealed record SkillDefinition(string Key, string DisplayName, string Category);

public sealed record CodingCapability(string Language, string EditorMode, bool StaticReview, bool Execution);

public sealed record SkillRef(string Key, decimal Relevance);

public sealed record CompetencyContent(
    string Key,
    string Category,
    string DisplayName,
    string Description,
    decimal CoverageWeight,
    IReadOnlyDictionary<string, string> LevelExpectations,
    IReadOnlyList<SkillRef> Skills,
    IReadOnlyList<string> ScenarioSeeds);

public sealed record RubricDimension(
    string Key,
    string DisplayName,
    decimal Weight,
    string EvidenceRequirement,
    IReadOnlyDictionary<string, string> Anchors);

public sealed record RubricContent(string RubricVersion, IReadOnlyList<RubricDimension> Dimensions);

public sealed record CareerProfileVersionFile(
    string ProfileKey,
    string DisplayName,
    string Description,
    int Version,
    string? ChangeNotes,
    IReadOnlyList<CodingCapability> CodingCapabilities,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>> QuestionTypeMix,
    IReadOnlyList<CompetencyContent> Competencies,
    RubricContent Rubric);

public sealed record ContentViolation(string File, string Path, string Message);

public sealed record LoadedVersionFile(string RelativePath, CareerProfileVersionFile Content, string ContentHash, JsonNode Json);

public sealed record ContentSet(
    IReadOnlyList<SkillDefinition> Skills,
    IReadOnlyList<LoadedVersionFile> Files,
    IReadOnlyList<ContentViolation> Violations);
