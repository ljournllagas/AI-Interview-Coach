using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace InterviewCoach.Infrastructure.CareerProfiles;

public static partial class CareerProfileContentLoader
{
    public static ContentSet Load(string contentDirectory)
    {
        var violations = new List<ContentViolation>();
        var skills = new List<SkillDefinition>();
        var files = new List<LoadedVersionFile>();

        if (!Directory.Exists(contentDirectory))
        {
            violations.Add(new ContentViolation(".", "$", $"Content directory '{contentDirectory}' does not exist."));
            return new ContentSet([], [], violations);
        }

        var skillsPath = Path.Combine(contentDirectory, "skills.json");
        if (File.Exists(skillsPath))
        {
            violations.AddRange(CareerProfileValidator.ValidateSkills(File.ReadAllText(skillsPath), out var parsedSkills));
            skills.AddRange(parsedSkills);
        }
        else
        {
            violations.Add(new ContentViolation("skills.json", "$", "skills.json is missing."));
        }

        var skillKeys = skills.Select(skill => skill.Key).ToHashSet(StringComparer.Ordinal);

        foreach (var directory in Directory.EnumerateDirectories(contentDirectory).Order(StringComparer.Ordinal))
        {
            foreach (var path in Directory.EnumerateFiles(directory).Order(StringComparer.Ordinal))
            {
                var fileName = Path.GetFileName(path);
                var relativePath = $"{Path.GetFileName(directory)}/{fileName}";

                if (!VersionFileName().IsMatch(fileName))
                {
                    violations.Add(new ContentViolation(relativePath, "$", $"File name '{fileName}' must be v<N>.json where N is a positive integer with no leading zeros."));
                    continue;
                }

                var json = File.ReadAllText(path);
                var fileViolations = CareerProfileValidator.ValidateVersion(json, relativePath, skillKeys, out var content);
                violations.AddRange(fileViolations);

                if (fileViolations.Count == 0 && content is not null && JsonNode.Parse(json) is { } node)
                {
                    files.Add(new LoadedVersionFile(relativePath, content, ContentHash.Compute(json), node));
                }
            }
        }

        files.Sort((left, right) =>
        {
            var byProfileKey = string.CompareOrdinal(left.Content.ProfileKey, right.Content.ProfileKey);
            return byProfileKey != 0 ? byProfileKey : left.Content.Version.CompareTo(right.Content.Version);
        });

        return new ContentSet(skills, files, violations);
    }

    [GeneratedRegex("^v[1-9][0-9]*\\.json$", RegexOptions.CultureInvariant)]
    private static partial Regex VersionFileName();
}
