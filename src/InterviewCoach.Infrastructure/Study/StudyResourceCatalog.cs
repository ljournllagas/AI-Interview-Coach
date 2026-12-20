using System.Text.Json;

namespace InterviewCoach.Infrastructure.Study;

internal sealed record StudyResourceSeed(string Kind, string Title, string? Url, string Notes);

internal sealed record StudyResourceSeedFile(
    string ProfileKey,
    int ProfileVersion,
    IReadOnlyDictionary<string, IReadOnlyList<StudyResourceSeed>> Competencies);

internal static class StudyResourceCatalog
{
    private const string ResourcePrefix = "InterviewCoach.Infrastructure.Study.StudyResourceSeeds.";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly Lazy<IReadOnlyList<StudyResourceSeedFile>> Loaded = new(Load);

    internal static IReadOnlyList<StudyResourceSeedFile> All => Loaded.Value;

    public static IReadOnlyList<StudyResourceSeed> ForCompetency(string profileKey, string competencyKey)
    {
        var file = Loaded.Value.FirstOrDefault(
            item => string.Equals(item.ProfileKey, profileKey, StringComparison.Ordinal));
        if (file?.Competencies is null)
        {
            return [];
        }

        return file.Competencies.TryGetValue(competencyKey, out var resources) && resources is not null
            ? resources
            : [];
    }

    private static IReadOnlyList<StudyResourceSeedFile> Load()
    {
        var assembly = typeof(StudyResourceCatalog).Assembly;
        var files = new List<StudyResourceSeedFile>();
        foreach (var name in assembly.GetManifestResourceNames().Order(StringComparer.Ordinal))
        {
            if (!name.StartsWith(ResourcePrefix, StringComparison.Ordinal)
                || !name.EndsWith(".json", StringComparison.Ordinal))
            {
                continue;
            }

            using var stream = assembly.GetManifestResourceStream(name)
                ?? throw new InvalidOperationException($"Embedded study resource '{name}' was not found.");
            var file = JsonSerializer.Deserialize<StudyResourceSeedFile>(stream, JsonOptions)
                ?? throw new InvalidOperationException($"Embedded study resource '{name}' could not be read.");
            files.Add(file);
        }

        return files;
    }
}
