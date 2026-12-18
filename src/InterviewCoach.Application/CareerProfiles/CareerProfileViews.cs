using System.Text.Json;

namespace InterviewCoach.Application.CareerProfiles;

public sealed record CareerProfileSummary(string Key, string DisplayName, string Description, int CurrentVersion);

public sealed record CareerProfileDetail(
    string Key,
    string DisplayName,
    string Description,
    int CurrentVersion,
    DateTimeOffset PublishedAt,
    JsonElement CodingCapabilities,
    string RubricVersion);

public sealed record CompetencySkillView(string Key, string DisplayName, string Category);

public sealed record CompetencyView(
    string Key,
    string Category,
    string DisplayName,
    string Description,
    decimal CoverageWeight,
    IReadOnlyDictionary<string, string> LevelExpectations,
    IReadOnlyList<CompetencySkillView> Skills);

public sealed record RubricDimensionView(string Key, string DisplayName, decimal Weight);

public sealed record CareerProfileCompetencies(
    string Key,
    int Version,
    string RubricVersion,
    IReadOnlyList<CompetencyView> Competencies,
    IReadOnlyList<RubricDimensionView> RubricDimensions);

public sealed record RubricAnchorView(string Band, string Description);

public sealed record RubricStudyDimensionView(
    string Key,
    string DisplayName,
    decimal Weight,
    string EvidenceRequirement,
    IReadOnlyList<RubricAnchorView> Anchors);

public sealed record CareerProfileRubricStudy(
    string Key,
    int Version,
    string RubricVersion,
    IReadOnlyList<RubricStudyDimensionView> Dimensions);
