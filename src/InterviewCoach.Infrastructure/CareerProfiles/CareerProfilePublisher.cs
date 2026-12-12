using System.Text.Json;
using System.Text.Json.Nodes;
using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.CareerProfiles;

public sealed record PublishResult(bool Succeeded, IReadOnlyList<string> Errors, IReadOnlyList<string> Published);

public sealed class CareerProfilePublisher(AppDbContext db, TimeProvider clock)
{
    public async Task<PublishResult> PublishAsync(string contentDirectory, CancellationToken cancellationToken)
    {
        var content = CareerProfileContentLoader.Load(contentDirectory);
        if (content.Violations.Count > 0)
        {
            return new PublishResult(false, content.Violations.Select(violation => $"{violation.File} {violation.Path}: {violation.Message}").ToList(), []);
        }

        var skillDefinitions = content.Skills.ToDictionary(skill => skill.Key, StringComparer.Ordinal);
        var profiles = new Dictionary<string, CareerProfile>(StringComparer.Ordinal);
        var profilesWithNewVersions = new HashSet<string>(StringComparer.Ordinal);
        var errors = new List<string>();
        var published = new List<string>();
        var now = clock.GetUtcNow();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var skillCatalog = await db.SkillCatalog.ToDictionaryAsync(skill => skill.SkillKey, StringComparer.Ordinal, cancellationToken);
        var competencies = await db.CareerCompetencies.ToDictionaryAsync(competency => competency.CompetencyKey, StringComparer.Ordinal, cancellationToken);

        foreach (var file in content.Files)
        {
            if (!await ApplyFileAsync(file, skillDefinitions, skillCatalog, competencies, profiles, profilesWithNewVersions, published, errors, now, cancellationToken))
            {
                return new PublishResult(false, errors, []);
            }
        }

        foreach (var profileKey in profilesWithNewVersions)
        {
            var profile = await db.CareerProfiles.SingleAsync(item => item.ProfileKey == profileKey, cancellationToken);
            var currentVersion = await db.CareerProfileVersions
                .Where(version => version.CareerProfileId == profile.Id && version.Status == "published")
                .OrderByDescending(version => version.VersionNumber)
                .FirstAsync(cancellationToken);

            profile.CurrentVersionNumber = currentVersion.VersionNumber;
            profile.DisplayName = currentVersion.DisplayName;
            profile.Description = currentVersion.Description;
            profile.LifecycleStatus = "active";
            profile.UpdatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new PublishResult(true, [], published);
    }

    private async Task<bool> ApplyFileAsync(
        LoadedVersionFile file,
        IReadOnlyDictionary<string, SkillDefinition> skillDefinitions,
        Dictionary<string, SkillCatalogEntry> skillCatalog,
        Dictionary<string, CareerCompetency> competencies,
        Dictionary<string, CareerProfile> profiles,
        HashSet<string> profilesWithNewVersions,
        List<string> published,
        List<string> errors,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var versionFile = file.Content;

        foreach (var reference in versionFile.Competencies.SelectMany(competency => competency.Skills).DistinctBy(skill => skill.Key))
        {
            if (!skillCatalog.TryGetValue(reference.Key, out var skill))
            {
                var definition = skillDefinitions[reference.Key];
                skill = new SkillCatalogEntry
                {
                    SkillKey = definition.Key,
                    DisplayName = definition.DisplayName,
                    Category = definition.Category,
                    Origin = "predefined",
                    Status = "active",
                    CreatedAt = now,
                };
                db.SkillCatalog.Add(skill);
                skillCatalog[definition.Key] = skill;
            }
            else if (skill.DisplayName != skillDefinitions[reference.Key].DisplayName
                || skill.Category != skillDefinitions[reference.Key].Category)
            {
                errors.Add($"skill '{reference.Key}' already exists with different text. Use a new key instead of changing its meaning.");
                return false;
            }
        }

        foreach (var competency in versionFile.Competencies)
        {
            if (!competencies.TryGetValue(competency.Key, out var entry))
            {
                entry = new CareerCompetency
                {
                    CompetencyKey = competency.Key,
                    DisplayName = competency.DisplayName,
                    Category = competency.Category,
                    Description = competency.Description,
                    CreatedAt = now,
                };
                db.CareerCompetencies.Add(entry);
                competencies[competency.Key] = entry;
            }
            else if (entry.DisplayName != competency.DisplayName
                || entry.Category != competency.Category
                || entry.Description != competency.Description)
            {
                errors.Add($"competency '{competency.Key}' already exists with different text. Use a new key instead of changing its meaning.");
                return false;
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        if (!profiles.TryGetValue(versionFile.ProfileKey, out var profile))
        {
            profile = await db.CareerProfiles.SingleOrDefaultAsync(item => item.ProfileKey == versionFile.ProfileKey, cancellationToken);
            if (profile is null)
            {
                profile = new CareerProfile
                {
                    ProfileKey = versionFile.ProfileKey,
                    DisplayName = versionFile.DisplayName,
                    Description = versionFile.Description,
                    LifecycleStatus = "active",
                    CreatedAt = now,
                    UpdatedAt = now,
                };
                db.CareerProfiles.Add(profile);
                await db.SaveChangesAsync(cancellationToken);
            }

            profiles[versionFile.ProfileKey] = profile;
        }

        var existing = await db.CareerProfileVersions.SingleOrDefaultAsync(
            version => version.CareerProfileId == profile.Id && version.VersionNumber == versionFile.Version,
            cancellationToken);
        if (existing is not null)
        {
            if (existing.ContentHash != file.ContentHash)
            {
                errors.Add($"{file.RelativePath}: version {versionFile.Version} of {versionFile.ProfileKey} is already published with different content. Add v{versionFile.Version + 1}.json instead of editing a published file.");
                return false;
            }

            return true;
        }

        var earlierVersions = await db.CareerProfileVersions
            .Where(version => version.CareerProfileId == profile.Id && version.VersionNumber < versionFile.Version)
            .OrderBy(version => version.VersionNumber)
            .ToListAsync(cancellationToken);
        var dimensions = file.Json["rubric"]?["dimensions"];

        if (versionFile.Version > 1)
        {
            var previous = earlierVersions.SingleOrDefault(version => version.VersionNumber == versionFile.Version - 1);
            if (previous is null)
            {
                errors.Add($"{file.RelativePath}: v{versionFile.Version - 1} of {versionFile.ProfileKey} is not published; publish versions in order.");
                return false;
            }

            var sameDimensions = JsonEquals(Dimensions(previous.RubricDefinition), dimensions);
            var sameRubricVersion = previous.RubricVersion == versionFile.Rubric.RubricVersion;
            if (sameDimensions != sameRubricVersion)
            {
                errors.Add(sameDimensions
                    ? $"{file.RelativePath}: rubric dimensions are unchanged but rubricVersion changed; the Rubric version changes exactly when the dimensions change."
                    : $"{file.RelativePath}: rubric dimensions changed but rubricVersion is unchanged; the Rubric version changes exactly when the dimensions change.");
                return false;
            }
        }

        foreach (var earlier in earlierVersions.Where(version => version.RubricVersion == versionFile.Rubric.RubricVersion))
        {
            if (!JsonEquals(Dimensions(earlier.RubricDefinition), dimensions))
            {
                errors.Add($"{file.RelativePath}: rubricVersion '{versionFile.Rubric.RubricVersion}' was used by version {earlier.VersionNumber} with different dimensions; a Rubric version cannot name two different Rubrics.");
                return false;
            }
        }

        var version = new CareerProfileVersion
        {
            CareerProfileId = profile.Id,
            VersionNumber = versionFile.Version,
            Status = "published",
            DisplayName = versionFile.DisplayName,
            Description = versionFile.Description,
            QuestionBlueprint = file.Json["questionTypeMix"]?.ToJsonString() ?? "{}",
            RubricDefinition = file.Json["rubric"]?.ToJsonString() ?? "{}",
            RubricVersion = versionFile.Rubric.RubricVersion,
            CodingCapabilities = file.Json["codingCapabilities"]?.ToJsonString() ?? "[]",
            ChangeNotes = versionFile.ChangeNotes,
            ContentHash = file.ContentHash,
            PublishedAt = now,
            CreatedAt = now,
        };

        for (var index = 0; index < versionFile.Competencies.Count; index++)
        {
            var competency = versionFile.Competencies[index];
            version.Competencies.Add(new ProfileCompetency
            {
                CompetencyId = competencies[competency.Key].Id,
                SortOrder = index,
                CoverageWeight = competency.CoverageWeight,
                LevelExpectations = JsonSerializer.Serialize(competency.LevelExpectations),
                ScenarioSeeds = JsonSerializer.Serialize(competency.ScenarioSeeds),
                Skills = competency.Skills
                    .Select(skill => new ProfileCompetencySkill
                    {
                        SkillId = skillCatalog[skill.Key].Id,
                        RelevanceWeight = skill.Relevance,
                    })
                    .ToList(),
            });
        }

        db.CareerProfileVersions.Add(version);
        await db.SaveChangesAsync(cancellationToken);
        profilesWithNewVersions.Add(versionFile.ProfileKey);
        published.Add($"{versionFile.ProfileKey} v{versionFile.Version}");
        return true;
    }

    private static JsonNode? Dimensions(string rubricDefinition) => JsonNode.Parse(rubricDefinition)?["dimensions"];

    private static bool JsonEquals(JsonNode? left, JsonNode? right)
    {
        if (left is null || right is null)
        {
            return left is null && right is null;
        }

        if (left is JsonObject leftObject && right is JsonObject rightObject)
        {
            if (leftObject.Count != rightObject.Count)
            {
                return false;
            }

            foreach (var (key, value) in leftObject)
            {
                if (!rightObject.TryGetPropertyValue(key, out var other) || !JsonEquals(value, other))
                {
                    return false;
                }
            }

            return true;
        }

        if (left is JsonArray leftArray && right is JsonArray rightArray)
        {
            return leftArray.Count == rightArray.Count
                && leftArray.Zip(rightArray).All(pair => JsonEquals(pair.First, pair.Second));
        }

        if (left is JsonValue leftValue && right is JsonValue rightValue)
        {
            if (leftValue.TryGetValue<decimal>(out var leftNumber) && rightValue.TryGetValue<decimal>(out var rightNumber))
            {
                return leftNumber == rightNumber;
            }

            return left.ToJsonString() == right.ToJsonString();
        }

        return false;
    }
}
