using System.Text.Json;
using System.Text.RegularExpressions;
using InterviewCoach.Domain.Documents;

namespace InterviewCoach.Infrastructure.Documents.Analysis;

public static class AnalysisNormalizer
{
    private const int MaxStringLength = 500;
    private const int MaxListLength = 30;
    private const int MaxRoles = 20;
    private const int MaxHighlights = 5;

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private static readonly Regex Date = new(@"^\d{4}(-(0[1-9]|1[0-2]))?$", RegexOptions.CultureInvariant);

    public static JobDescriptionAnalysis Normalize(JobDescriptionAnalysis analysis, IReadOnlySet<string> catalogueKeys) =>
        new(
            Truncate(analysis.Title, 200),
            analysis.Company is null ? null : Truncate(analysis.Company, 200),
            Truncate(analysis.Summary, MaxStringLength),
            analysis.Seniority,
            NormalizeSkills(analysis.RequiredSkills, catalogueKeys),
            NormalizeSkills(analysis.NiceToHaveSkills, catalogueKeys),
            TakeStrings(analysis.Responsibilities, MaxListLength));

    public static ResumeAnalysis Normalize(ResumeAnalysis analysis, IReadOnlySet<string> catalogueKeys) =>
        new(
            Truncate(analysis.Summary, MaxStringLength),
            analysis.SenioritySignal,
            analysis.YearsOfExperience is >= 0 and <= 60 ? analysis.YearsOfExperience : null,
            NormalizeSkills(analysis.Skills, catalogueKeys),
            (analysis.Roles ?? []).Take(MaxRoles).Select(NormalizeRole).ToList());

    public static string NormalizeJson(string kind, string analysisJson, IReadOnlySet<string> catalogueKeys) => kind switch
    {
        DocumentKinds.JobDescription => JsonSerializer.Serialize(
            Normalize(Deserialize<JobDescriptionAnalysis>(analysisJson), catalogueKeys),
            SerializerOptions),
        DocumentKinds.Resume => JsonSerializer.Serialize(
            Normalize(Deserialize<ResumeAnalysis>(analysisJson), catalogueKeys),
            SerializerOptions),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown document kind."),
    };

    private static ResumeRole NormalizeRole(ResumeRole role) =>
        new(
            Truncate(role.Title, MaxStringLength),
            Truncate(role.Company, MaxStringLength),
            NullIfMalformedDate(role.StartDate),
            NullIfMalformedDate(role.EndDate),
            TakeStrings(role.Highlights, MaxHighlights));

    private static IReadOnlyList<Skill> NormalizeSkills(IReadOnlyList<Skill>? skills, IReadOnlySet<string> catalogueKeys) =>
        (skills ?? [])
            .Take(MaxListLength)
            .Select(skill => new Skill(
                Truncate(skill.Name, MaxStringLength),
                skill.SkillKey is { } key && catalogueKeys.Contains(key) ? key : null))
            .ToList();

    private static IReadOnlyList<string> TakeStrings(IReadOnlyList<string>? values, int max) =>
        (values ?? []).Take(max).Select(value => Truncate(value, MaxStringLength)).ToList();

    private static string? NullIfMalformedDate(string? value) =>
        value is not null && !Date.IsMatch(value) ? null : value;

    private static string Truncate(string? value, int max)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value ?? string.Empty;
        }

        if (value.Length <= max)
        {
            return value;
        }

        // Cutting between the halves of a surrogate pair leaves invalid UTF-16, which jsonb rejects.
        var length = char.IsHighSurrogate(value[max - 1]) ? max - 1 : max;
        return value[..length];
    }

    private static T Deserialize<T>(string json) where T : class =>
        JsonSerializer.Deserialize<T>(json, SerializerOptions) ?? throw new JsonException($"Expected a {typeof(T).Name} object.");
}
