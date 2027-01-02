using System.Text.Json;
using InterviewCoach.Application.Projects;
using Microsoft.Extensions.Configuration;

namespace InterviewCoach.Infrastructure.Projects;

public static class ProjectCatalog
{
    private const string ResourcePrefix = "InterviewCoach.Infrastructure.Projects.ProjectSeeds.";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly Lazy<IReadOnlyList<ProjectContent>> Loaded = new(Load);

    public static IReadOnlyList<ProjectContent> All => Loaded.Value;

    public static ProjectContent? ForProfile(string profileKey) =>
        All.FirstOrDefault(project => project.ProfileKey == profileKey);

    public static ProjectContent? Find(string projectKey) =>
        All.FirstOrDefault(project => project.ProjectKey == projectKey);

    // "released" is on by the owner's decision before a person reviewed it. The settings are read on each call.
    public static bool IsOffered(IConfiguration configuration, ProjectContent project) =>
        IsOn(configuration, "Features:GuidedProject")
        && (project.ReviewStatus is "reviewed" or "released" || IsOn(configuration, "Features:DraftProjects"));

    private static bool IsOn(IConfiguration configuration, string key) =>
        bool.TryParse(configuration[key], out var on) && on;

    private static IReadOnlyList<ProjectContent> Load()
    {
        var assembly = typeof(ProjectCatalog).Assembly;
        return assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(name =>
            {
                using var stream = assembly.GetManifestResourceStream(name)!;
                return JsonSerializer.Deserialize<ProjectContent>(stream, JsonOptions)
                    ?? throw new InvalidOperationException($"Embedded project '{name}' could not be read.");
            })
            .ToList();
    }
}
