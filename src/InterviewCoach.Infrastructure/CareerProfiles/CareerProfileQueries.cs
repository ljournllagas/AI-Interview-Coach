using System.Text.Json;
using InterviewCoach.Application.CareerProfiles;
using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.CareerProfiles;

public sealed class CareerProfileQueries(AppDbContext db)
{
    private static readonly string[] RubricAnchorBands = ["1-2", "3-4", "5-6", "7-8", "9-10"];

    public async Task<IReadOnlyList<CareerProfileSummary>> ListAsync(CancellationToken cancellationToken)
    {
        var profiles = await db.CareerProfiles
            .AsNoTracking()
            .Where(profile => profile.LifecycleStatus == "active" && profile.CurrentVersionNumber != null)
            .Select(profile => new
            {
                profile.ProfileKey,
                profile.DisplayName,
                profile.Description,
                profile.CurrentVersionNumber,
            })
            .ToListAsync(cancellationToken);

        return profiles
            .OrderBy(profile => profile.DisplayName, StringComparer.Ordinal)
            .Select(profile => new CareerProfileSummary(
                profile.ProfileKey,
                profile.DisplayName,
                profile.Description,
                profile.CurrentVersionNumber!.Value))
            .ToList();
    }

    public async Task<CareerProfileDetail?> GetAsync(string key, CancellationToken cancellationToken)
    {
        var version = await CurrentVersionAsync(key, cancellationToken);

        return version is null
            ? null
            : new CareerProfileDetail(
                version.CareerProfile.ProfileKey,
                version.DisplayName,
                version.Description,
                version.VersionNumber,
                version.PublishedAt,
                ParseElement(version.CodingCapabilities),
                version.RubricVersion);
    }

    public async Task<CareerProfileCompetencies?> GetCompetenciesAsync(
        string key,
        int? versionNumber,
        CancellationToken cancellationToken)
    {
        var version = await ResolvePublishedVersionAsync(key, versionNumber, cancellationToken);
        if (version is null)
        {
            return null;
        }

        var competencies = await db.ProfileCompetencies
            .AsNoTracking()
            .Where(profileCompetency => profileCompetency.CareerProfileVersionId == version.Id)
            .Include(profileCompetency => profileCompetency.Competency)
            .Include(profileCompetency => profileCompetency.Skills)
            .ThenInclude(skill => skill.Skill)
            .OrderBy(profileCompetency => profileCompetency.SortOrder)
            .ToListAsync(cancellationToken);

        return new CareerProfileCompetencies(
            version.CareerProfile.ProfileKey,
            version.VersionNumber,
            version.RubricVersion,
            competencies
                .Select(profileCompetency => new CompetencyView(
                    profileCompetency.Competency.CompetencyKey,
                    profileCompetency.Competency.Category,
                    profileCompetency.Competency.DisplayName,
                    profileCompetency.Competency.Description,
                    profileCompetency.CoverageWeight,
                    JsonSerializer.Deserialize<Dictionary<string, string>>(profileCompetency.LevelExpectations) ?? [],
                    profileCompetency.Skills
                        .OrderByDescending(skill => skill.RelevanceWeight)
                        .ThenBy(skill => skill.Skill.SkillKey, StringComparer.Ordinal)
                        .Select(skill => new CompetencySkillView(
                            skill.Skill.SkillKey,
                            skill.Skill.DisplayName,
                            skill.Skill.Category))
                        .ToList()))
                .ToList(),
            RubricDimensions(version.RubricDefinition));
    }

    public async Task<CareerProfileRubricStudy?> GetRubricAsync(
        string key,
        int? versionNumber,
        CancellationToken cancellationToken)
    {
        var version = await ResolvePublishedVersionAsync(key, versionNumber, cancellationToken);
        if (version is null)
        {
            return null;
        }

        var dimensions = new List<RubricStudyDimensionView>();
        try
        {
            using var document = JsonDocument.Parse(version.RubricDefinition);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("dimensions", out var dimensionsElement)
                && dimensionsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var element in dimensionsElement.EnumerateArray())
                {
                    if (element.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    var dimensionKey = element.TryGetProperty("key", out var keyElement)
                        && keyElement.ValueKind == JsonValueKind.String
                        ? keyElement.GetString()?.Trim()
                        : null;
                    if (string.IsNullOrEmpty(dimensionKey))
                    {
                        continue;
                    }

                    var displayName = element.TryGetProperty("displayName", out var displayNameElement)
                        && displayNameElement.ValueKind == JsonValueKind.String
                        && !string.IsNullOrWhiteSpace(displayNameElement.GetString())
                        ? displayNameElement.GetString()!.Trim()
                        : dimensionKey;
                    var weight = element.TryGetProperty("weight", out var weightElement)
                        && weightElement.ValueKind == JsonValueKind.Number
                        && weightElement.TryGetDecimal(out var parsedWeight)
                        ? parsedWeight
                        : 0m;
                    var evidenceRequirement = element.TryGetProperty("evidenceRequirement", out var evidenceElement)
                        && evidenceElement.ValueKind == JsonValueKind.String
                        ? evidenceElement.GetString()?.Trim() ?? string.Empty
                        : string.Empty;
                    var anchors = new List<RubricAnchorView>();
                    if (element.TryGetProperty("anchors", out var anchorsElement)
                        && anchorsElement.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var band in RubricAnchorBands)
                        {
                            if (anchorsElement.TryGetProperty(band, out var anchorElement)
                                && anchorElement.ValueKind == JsonValueKind.String)
                            {
                                var description = anchorElement.GetString()?.Trim();
                                if (!string.IsNullOrEmpty(description))
                                {
                                    anchors.Add(new RubricAnchorView(band, description));
                                }
                            }
                        }
                    }

                    dimensions.Add(new RubricStudyDimensionView(
                        dimensionKey,
                        displayName,
                        weight,
                        evidenceRequirement,
                        anchors));
                }
            }
        }
        catch (JsonException)
        {
            dimensions = [];
        }

        return new CareerProfileRubricStudy(
            version.CareerProfile.ProfileKey,
            version.VersionNumber,
            version.RubricVersion,
            dimensions);
    }

    public Task<bool> IsActiveAsync(string key, CancellationToken cancellationToken) =>
        db.CareerProfiles.AnyAsync(
            profile => profile.ProfileKey == key && profile.LifecycleStatus == "active",
            cancellationToken);

    private async Task<CareerProfileVersion?> ResolvePublishedVersionAsync(
        string key,
        int? versionNumber,
        CancellationToken cancellationToken) =>
        versionNumber is null
            ? await CurrentVersionAsync(key, cancellationToken)
            : await db.CareerProfileVersions
                .AsNoTracking()
                .Include(row => row.CareerProfile)
                .FirstOrDefaultAsync(
                    row => row.CareerProfile.ProfileKey == key
                        && row.CareerProfile.LifecycleStatus == "active"
                        && row.VersionNumber == versionNumber.Value
                        && row.Status == "published",
                    cancellationToken);

    private Task<CareerProfileVersion?> CurrentVersionAsync(string key, CancellationToken cancellationToken) =>
        db.CareerProfileVersions
            .AsNoTracking()
            .Include(version => version.CareerProfile)
            .SingleOrDefaultAsync(
                version => version.CareerProfile.ProfileKey == key
                    && version.CareerProfile.LifecycleStatus == "active"
                    && version.CareerProfile.CurrentVersionNumber == version.VersionNumber
                    && version.Status == "published",
                cancellationToken);

    private static IReadOnlyList<RubricDimensionView> RubricDimensions(string rubricDefinition)
    {
        using var document = JsonDocument.Parse(rubricDefinition);
        if (!document.RootElement.TryGetProperty("dimensions", out var dimensions))
        {
            return [];
        }

        return dimensions
            .EnumerateArray()
            .Select(dimension => new RubricDimensionView(
                dimension.GetProperty("key").GetString()!,
                dimension.GetProperty("displayName").GetString()!,
                dimension.GetProperty("weight").GetDecimal()))
            .ToList();
    }

    private static JsonElement ParseElement(string json) =>
        JsonDocument.Parse(json).RootElement.Clone();
}
