using System.Text.Json;
using InterviewCoach.Application.Interviews;

namespace InterviewCoach.Infrastructure.DesignProblems;

internal sealed record DesignProblemFile(string ProfileKey, IReadOnlyList<DesignProblem> Problems);

public static class DesignProblemCatalog
{
    private const string ResourcePrefix = "InterviewCoach.Infrastructure.DesignProblems.DesignProblemSeeds.";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly Lazy<IReadOnlyDictionary<string, DesignProblemFile>> Loaded = new(Load);

    public static IReadOnlyList<string> ProfileKeys => Loaded.Value.Keys.Order(StringComparer.Ordinal).ToList();

    public static IReadOnlyList<DesignProblem> For(string profileKey) =>
        Loaded.Value.TryGetValue(profileKey, out var file) ? file.Problems : [];

    // Any review status, so an open Interview keeps its problem after a retirement.
    public static DesignProblem? Find(string? problemId) =>
        Loaded.Value.Values.SelectMany(file => file.Problems).FirstOrDefault(problem => problem.Id == problemId);

    private static IReadOnlyDictionary<string, DesignProblemFile> Load()
    {
        var assembly = typeof(DesignProblemCatalog).Assembly;
        var files = new Dictionary<string, DesignProblemFile>(StringComparer.Ordinal);
        foreach (var name in assembly.GetManifestResourceNames().Order(StringComparer.Ordinal))
        {
            if (!name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            {
                continue;
            }

            using var stream = assembly.GetManifestResourceStream(name)!;
            var file = JsonSerializer.Deserialize<DesignProblemFile>(stream, JsonOptions)
                ?? throw new InvalidOperationException($"Embedded design problems '{name}' could not be read.");
            files[file.ProfileKey] = file;
        }

        return files;
    }
}
