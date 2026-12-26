using System.Security.Cryptography;
using System.Text.Json;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Interviews;
using Json.Schema;

namespace InterviewCoach.GradingCheck;

public sealed record ExpectedDimension(int? Score, int? Tolerance, bool? Assessed);

public sealed record CheckSample(
    string Id, string GroupId, string CompetencyKey, string QuestionType, string TargetLevel, string JudgedLevel,
    string Question, string Answer, string Quality, string LabelStatus, string LabeledBy, string LabeledAt,
    IReadOnlyDictionary<string, ExpectedDimension>? Expected = null, string? Notes = null,
    IReadOnlyDictionary<string, string>? ExpectedStar = null)
{
    // A JSON array, so no value can shift into its neighbour. The ratings are added only when there are any,
    // so the hashes of the accepted results stay valid.
    public string Hash => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
        new[] { Question, Answer, Quality, GroupId, CompetencyKey, QuestionType, TargetLevel, JudgedLevel }
            .Concat(ExpectedStar is null ? [] : StarParts.Select(part => ExpectedStar.GetValueOrDefault(part, ""))))));

    public static IReadOnlyList<string> StarParts { get; } = ["situation", "task", "action", "result"];
}

public sealed record CheckFile(string ProfileKey, int ProfileVersion, string RubricVersion, IReadOnlyList<CheckSample> Samples);

public sealed record LoadedCheckFile(
    CheckFile File, CareerProfileVersionFile Profile, RubricSnapshot Rubric, IReadOnlyDictionary<string, string> SkillNames);

public sealed class CheckFileException(string message) : Exception(message);

public static class CheckSets
{
    public static string FindRepoRoot(string start)
    {
        var directory = new DirectoryInfo(start);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "InterviewCoach.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new CheckFileException($"InterviewCoach.slnx was not found in or above '{start}'.");
    }

    // profiles == null loads every *.json directly in tests/grading-checks.
    public static IReadOnlyList<LoadedCheckFile> Load(string repoRoot, IReadOnlyList<string>? profiles = null)
    {
        var directory = Path.Combine(repoRoot, "tests", "grading-checks");
        var content = CareerProfileContentLoader.Load(Path.Combine(repoRoot, "content", "career-profiles"));
        if (content.Violations.Count > 0)
        {
            var violation = content.Violations[0];
            throw new CheckFileException($"Content {violation.File} {violation.Path}: {violation.Message}");
        }

        var skillNames = content.Skills.ToDictionary(skill => skill.Key, skill => skill.DisplayName, StringComparer.Ordinal);
        var schema = JsonSchema.FromText(
            File.ReadAllText(Path.Combine(directory, "schema", "grading-check.schema.json")),
            new BuildOptions { SchemaRegistry = new SchemaRegistry() });

        var loaded = new List<LoadedCheckFile>();
        var sampleIds = new HashSet<string>(StringComparer.Ordinal);
        var profileKeys = new HashSet<string>(StringComparer.Ordinal);
        // The design rounds have their own format and rules (DesignCheckSet).
        foreach (var path in Directory.EnumerateFiles(directory, "*.json")
                     .Where(path => Path.GetFileName(path) != DesignCheckSet.FileName)
                     .Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(path);
            var file = Parse<CheckFile>(path, name, schema);
            var profile = content.Files.FirstOrDefault(item =>
                    item.Content.ProfileKey == file.ProfileKey && item.Content.Version == file.ProfileVersion)?.Content
                ?? throw new CheckFileException($"{name}: no published profile '{file.ProfileKey}' version {file.ProfileVersion}.");
            if (!profileKeys.Add(file.ProfileKey))
            {
                throw new CheckFileException($"{name}: a second check file for profile '{file.ProfileKey}'.");
            }

            Validate(name, file, profile, sampleIds);
            loaded.Add(new LoadedCheckFile(file, profile, RubricSnapshot.FromContent(profile), skillNames));
        }

        if (profiles is null)
        {
            return loaded;
        }

        var unknown = profiles.FirstOrDefault(key => !profileKeys.Contains(key));
        return unknown is null
            ? loaded.Where(item => profiles.Contains(item.File.ProfileKey)).ToList()
            : throw new CheckFileException($"No check file for profile '{unknown}'.");
    }

    internal static T Parse<T>(string path, string name, JsonSchema schema)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var result = schema.Evaluate(document.RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List });
            if (!result.IsValid)
            {
                var errors = (result.Details ?? [])
                    .Where(detail => !detail.IsValid && detail.Errors is not null)
                    .SelectMany(detail => detail.Errors!.Values.Select(message => $"{detail.InstanceLocation}: {message}"))
                    .Take(5);
                throw new CheckFileException($"{name}: {string.Join(" ", errors)}");
            }

            return document.RootElement.Deserialize<T>(JsonSerializerOptions.Web)!;
        }
        catch (JsonException error)
        {
            throw new CheckFileException($"{name}: {error.Message}");
        }
    }

    private static void Validate(string name, CheckFile file, CareerProfileVersionFile profile, HashSet<string> sampleIds)
    {
        if (file.RubricVersion != profile.Rubric.RubricVersion)
        {
            throw new CheckFileException(
                $"{name}: rubricVersion '{file.RubricVersion}' differs from '{profile.Rubric.RubricVersion}' in the version file.");
        }

        foreach (var sample in file.Samples)
        {
            if (!sampleIds.Add(sample.Id))
            {
                throw new CheckFileException($"{name}: duplicate sample id '{sample.Id}'.");
            }

            if (profile.Competencies.All(competency => competency.Key != sample.CompetencyKey)
                && BehavioralThemes.Find(sample.CompetencyKey) is null)
            {
                throw new CheckFileException($"{name}: unknown competency '{sample.CompetencyKey}' in '{sample.Id}'.");
            }

            var dimension = sample.Expected?.Keys.FirstOrDefault(key => profile.Rubric.Dimensions.All(item => item.Key != key));
            if (dimension is not null)
            {
                throw new CheckFileException($"{name}: unknown dimension '{dimension}' in '{sample.Id}'.");
            }

            if (sample.Quality == "injection"
                && !file.Samples.Any(other => other.GroupId == sample.GroupId && other.Quality == "weak"))
            {
                throw new CheckFileException($"{name}: injection sample '{sample.Id}' has no weak sample in its group.");
            }
        }
    }
}
