using System.Text.Json;
using InterviewCoach.Application.CareerProfiles;
using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.CareerProfiles;

public sealed class CareerProfileQueries(AppDbContext db)
{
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
        CancellationToken cancellationToken)
    {
        var version = await CurrentVersionAsync(key, cancellationToken);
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

    public Task<bool> IsActiveAsync(string key, CancellationToken cancellationToken) =>
        db.CareerProfiles.AnyAsync(
            profile => profile.ProfileKey == key && profile.LifecycleStatus == "active",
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
