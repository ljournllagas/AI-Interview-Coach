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

    private static readonly HashSet<string> Seniorities = new(StringComparer.Ordinal)
    {
        "junior",
        "mid",
        "senior",
        "architect",
        "unknown",
    };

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

    /// <summary>Normalizes a stored analysis read back from persistence, including the legacy job-description shape.</summary>
    public static string NormalizeStoredJson(string kind, string analysisJson, IReadOnlySet<string> catalogueKeys)
    {
        if (kind == DocumentKinds.JobDescription)
        {
            using var document = JsonDocument.Parse(analysisJson);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object
                && !root.TryGetProperty("requiredSkills", out _)
                && root.TryGetProperty("skills", out _))
            {
                return JsonSerializer.Serialize(Normalize(LegacyJobDescription(root), catalogueKeys), SerializerOptions);
            }
        }

        return NormalizeJson(kind, analysisJson, catalogueKeys);
    }

    private static JobDescriptionAnalysis LegacyJobDescription(JsonElement root)
    {
        var seniority = ReadString(root, "seniority")?.Trim().ToLowerInvariant();
        return new JobDescriptionAnalysis(
            ReadString(root, "title") ?? string.Empty,
            ReadString(root, "company"),
            ReadString(root, "summary") ?? string.Empty,
            seniority is not null && Seniorities.Contains(seniority) ? seniority : "unknown",
            ReadSkills(root, "skills"),
            ReadSkills(root, "niceToHaveSkills"),
            ReadStrings(root, "responsibilities"));
    }

    private static string? ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static IReadOnlyList<Skill> ReadSkills(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var values) || values.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var skills = new List<Skill>();
        foreach (var value in values.EnumerateArray())
        {
            if (value.ValueKind == JsonValueKind.String)
            {
                var text = value.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    skills.Add(new Skill(text.Trim(), null));
                }
            }
            else if (value.ValueKind == JsonValueKind.Object)
            {
                var skillName = ReadString(value, "name");
                if (!string.IsNullOrWhiteSpace(skillName))
                {
                    skills.Add(new Skill(skillName, ReadString(value, "skillKey")));
                }
            }
        }

        return skills;
    }

    private static IReadOnlyList<string> ReadStrings(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var values) || values.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return values.EnumerateArray()
            .Where(value => value.ValueKind == JsonValueKind.String)
            .Select(value => value.GetString()!)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .ToList();
    }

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
